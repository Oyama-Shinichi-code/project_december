using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

/// <summary>
/// タスク管理（作成・一覧・更新・削除）のAPIエンドポイントを定義するコントローラー。
/// すべてのエンドポイントで CurrentUserAccessor を使い、ログイン済みユーザーのみが
/// 自分自身のタスクにアクセスできるようにしている。
/// "/api" プレフィックスにより、画面用の /tasks（Razor Page）と衝突しないようにしている。
/// </summary>
[ApiController]
[Route("api/tasks")]
public class TasksController : ControllerBase
{
    // タイトルの上限は「表示幅」で判定する（全角=2, 半角=1。TextWidthHelper参照）。
    // 30は全角15文字分に相当し、2026-12-16に単純な文字数制限（15文字固定）から変更した
    // （全角だけなら従来通り15文字、半角を混ぜればもっと多く入力できるようにするため）。
    private const int TitleMaxDisplayWidth = 30;

    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public TasksController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    /// <summary>
    /// 指定したIDのタスクを取得し、かつそれがログイン中ユーザー自身のものであることを確認する。
    /// 他人のタスクへのアクセスを防ぐための共通チェック処理（更新・削除で共用する）。
    /// 見つからない・他人のタスクの場合は、存在を教えないために同じ404相当（null）を返す。
    /// </summary>
    private async System.Threading.Tasks.Task<Models.Task?> GetOwnedTaskOrNullAsync(int taskId, User currentUser)
    {
        // レスポンスでCategoryNameを返せるよう、Categoryナビゲーションも一緒に読み込んでおく。
        var task = await _db.Tasks
            .Include(t => t.Category)
            .FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null || task.UserId != currentUser.Id)
        {
            return null;
        }
        return task;
    }

    /// <summary>DB用のTaskエンティティを、APIレスポンス用のTaskResponse DTOに変換する。</summary>
    private static TaskResponse ToResponse(Models.Task task) => new()
    {
        Id = task.Id,
        Title = task.Title,
        Description = task.Description,
        DueDate = task.DueDate,
        IsDone = task.IsDone,
        CreatedAt = task.CreatedAt,
        UpdatedAt = task.UpdatedAt,
        CategoryId = task.CategoryId,
        CategoryName = task.Category?.Name,
        Priority = task.Priority,
        RecurringTaskId = task.RecurringTaskId,
    };

    /// <summary>
    /// 指定したIDのカテゴリーが存在し、かつログイン中ユーザー自身のものであることを確認して返す。
    /// タスクの作成・更新で指定されたカテゴリーIDの妥当性チェックに使う共通処理。
    /// 見つからない・他人のカテゴリーの場合はnullを返す（呼び出し元で422等を判断する）。
    /// </summary>
    private async System.Threading.Tasks.Task<Category?> GetOwnedCategoryOrNullAsync(int categoryId, User currentUser)
    {
        var category = await _db.Categories.FindAsync(categoryId);
        if (category is null || category.UserId != currentUser.Id)
        {
            return null;
        }
        return category;
    }

    /// <summary>新しいタスクを作成する。作成者は常にログイン中のユーザー自身になる。</summary>
    [HttpPost]
    public async System.Threading.Tasks.Task<IActionResult> CreateTask([FromBody] TaskCreateRequest request)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        // タイトルの表示幅チェック（全角=2, 半角=1換算で30、つまり全角15文字相当まで）。
        // DataAnnotationsのMaxLengthでは表示幅での判定ができないため、ここで手動チェックする。
        if (TextWidthHelper.GetDisplayWidth(request.Title) > TitleMaxDisplayWidth)
        {
            return UnprocessableEntity(new { detail = "title is too long" });
        }

        // カテゴリーが指定された場合は、存在し、かつ自分自身のカテゴリーであることを確認する
        // （他人のカテゴリーIDを指定してタスクを紐付けられてしまうことを防ぐ）。
        Category? category = null;
        if (request.CategoryId is not null)
        {
            category = await GetOwnedCategoryOrNullAsync(request.CategoryId.Value, currentUser);
            if (category is null)
            {
                return UnprocessableEntity(new { detail = "Category not found" });
            }
        }

        var newTask = new Models.Task
        {
            UserId = currentUser.Id,
            Title = request.Title,
            Description = request.Description,
            DueDate = request.DueDate,
            CategoryId = category?.Id,
            Category = category,
            Priority = request.Priority,
        };
        _db.Tasks.Add(newTask);
        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(newTask));
    }

    /// <summary>
    /// ログイン中ユーザー自身のタスクのみを一覧取得する（他ユーザーのタスクは絶対に含めない）。
    /// 並び順は「未完了を上・完了済みを下」にグループ分けした上で、各グループ内はさらに
    /// 優先度（高いものが先）→期限日の昇順（期限未設定のタスクは常に最後）で固定する
    /// （2026-12-17、ユーザー指示により優先度機能を追加した際に、完了状態の次のソートキーとして
    /// 優先度を追加。これにより優先度「高」のタスクが各完了状態グループの先頭に集まる）。
    /// 完了済みタスクを未完了に戻すと、保存してある優先度・期限日に基づいて元の位置に自然に戻る
    /// （並び順を手動で記憶しているわけではなく、常にこの多段階ソートで計算し直しているため）。
    /// categoryIdを指定すると、そのカテゴリーのタスクだけに絞り込める
    /// （クエリ文字列 ?category_id=... で指定する。例: GET /api/tasks?category_id=3）。
    /// priorityを指定すると、その優先度のタスクだけに絞り込める
    /// （クエリ文字列 ?priority=... で指定する。例: GET /api/tasks?priority=High。
    /// 2026-12-17、ユーザー指示により優先度での絞り込み機能を追加）。
    /// searchを指定すると、タイトル・詳細のどちらかに検索語を含むタスクだけに絞り込める
    /// （クエリ文字列 ?search=... で指定する。大文字小文字は区別しない。
    /// category_id・priorityと同時に指定した場合はすべての条件を満たすタスクのみ表示する(AND条件)。
    /// 2026-12-17、ユーザー指示によりキーワード検索機能を追加）。
    /// </summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> ListTasks(
        [FromQuery(Name = "category_id")] int? categoryId,
        [FromQuery(Name = "priority")] Models.TaskPriority? priority,
        [FromQuery(Name = "search")] string? search)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        // カテゴリー名を一覧に含めるため、Categoryナビゲーションを事前に読み込んでおく。
        var query = _db.Tasks
            .Include(t => t.Category)
            .Where(t => t.UserId == currentUser.Id);

        if (categoryId is not null)
        {
            query = query.Where(t => t.CategoryId == categoryId.Value);
        }

        if (priority is not null)
        {
            query = query.Where(t => t.Priority == priority.Value);
        }

        // キーワード検索。大文字小文字を区別しないよう、双方をToLower()してから部分一致させる
        // （SQLiteのデフォルト照合順序はASCII範囲でしか大文字小文字を同一視しないため、
        // 明示的にToLower()している。ToLower()はEF CoreでSQLのLOWER()関数に変換されるため、
        // DB側で実行され、全件をメモリに読み込んでから比較するわけではない）。
        if (!string.IsNullOrWhiteSpace(search))
        {
            var loweredSearch = search.ToLower();
            query = query.Where(t =>
                t.Title.ToLower().Contains(loweredSearch) ||
                (t.Description != null && t.Description.ToLower().Contains(loweredSearch)));
        }

        // 第一ソートキー: 完了状態（false=未完了を先に表示）。
        // 第二ソートキー: 優先度（降順。TaskPriority.High=2が一番大きいため、降順で高いものが先に来る）。
        // 第三・第四ソートキー: 期限未設定（null）のタスクは常に各グループの最後に表示したいので、
        // 「期限が設定されているかどうか（降順で設定済み=trueを先に）」→期限日昇順の順にソートする。
        var tasks = await query
            .OrderBy(t => t.IsDone)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.DueDate != null)
            .ThenBy(t => t.DueDate)
            .ToListAsync();

        return Ok(tasks.Select(ToResponse));
    }

    /// <summary>
    /// タスクを部分更新する（完了/未完了の切り替えもこのエンドポイントで行う）。
    /// リクエストで指定されたフィールドのみを更新し、指定されなかったフィールドは変更しない。
    /// ASP.NET CoreのモデルバインディングだけではJSONに「キー自体が無い」ことを判定できないため、
    /// 生のリクエストボディをJsonDocumentとして読み、キーの有無を直接チェックする。
    /// </summary>
    [HttpPatch("{taskId}")]
    public async System.Threading.Tasks.Task<IActionResult> UpdateTask(int taskId)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var task = await GetOwnedTaskOrNullAsync(taskId, currentUser);
        if (task is null)
        {
            return NotFound(new { detail = "Task not found" });
        }

        // リクエストボディを生のJSONとして読み取り、「送られてきたフィールドだけ」を更新する。
        // 注意: Request.Body はKestrel実行時にはシーク可能な場合があるが、TestServer（結合テスト）
        // 等の環境ではシーク不可（non-seekable）なストリームになっていることがあり、
        // Request.Body.Position = 0 のような代入をすると NotSupportedException で落ちる。
        // このアクションには [FromBody] パラメータが無くボディはまだ誰にも読まれていないため、
        // Position を巻き戻さずそのまま先頭から読めばよい（巻き戻し自体が不要）。
        using var document = await JsonDocument.ParseAsync(Request.Body);
        var root = document.RootElement;

        if (root.TryGetProperty("title", out var titleElement) && titleElement.ValueKind == JsonValueKind.String)
        {
            var title = titleElement.GetString() ?? string.Empty;
            // タイトルの上限は表示幅30（全角15文字相当。TitleMaxDisplayWidth参照）。
            if (string.IsNullOrEmpty(title) || TextWidthHelper.GetDisplayWidth(title) > TitleMaxDisplayWidth)
            {
                return UnprocessableEntity(new { detail = "title is too long" });
            }
            task.Title = title;
        }

        if (root.TryGetProperty("description", out var descriptionElement))
        {
            task.Description = descriptionElement.ValueKind == JsonValueKind.Null
                ? null
                : descriptionElement.GetString();
        }

        if (root.TryGetProperty("due_date", out var dueDateElement))
        {
            var newDueDate = dueDateElement.ValueKind == JsonValueKind.Null
                ? (DateOnly?)null
                : DateOnly.ParseExact(dueDateElement.GetString()!, "yyyy-MM-dd");

            // 期限を変更した場合は、通知済みフラグをリセットして「新しい期限」に対する
            // 通知が改めて送られるようにする（期限を延ばしたのに古い期限のまま送信済み扱い、
            // という不整合を防ぐため。2026-12-25、ユーザー指示によりタスク期限通知メール
            // 機能を追加した際に追加）。
            if (newDueDate != task.DueDate)
            {
                task.DueDateNotificationSent = false;
            }
            task.DueDate = newDueDate;
        }

        if (root.TryGetProperty("is_done", out var isDoneElement) && isDoneElement.ValueKind != JsonValueKind.Null)
        {
            var newIsDone = isDoneElement.GetBoolean();
            // 未完了→完了に変わった瞬間の日時だけをCompletedAtに記録する（タスク統計画面の
            // 「週ごとの完了数」で使う。完了→未完了に戻した場合はnullに戻し、再度完了にしたときに
            // 新しい日時で上書きされるようにする。2026-12-17、ユーザー指示により追加）。
            if (newIsDone && !task.IsDone)
            {
                task.CompletedAt = DateTime.UtcNow;
            }
            else if (!newIsDone)
            {
                task.CompletedAt = null;
            }
            task.IsDone = newIsDone;
        }

        // 優先度（"high"/"medium"/"low"の文字列。2026-12-17、ユーザー指示により追加）。
        // Enum.TryParseはデフォルトでは大文字小文字を区別しないため、ignoreCase: trueで
        // クライアント側の表記ゆれ（大文字小文字）にも耐えられるようにしている。
        if (root.TryGetProperty("priority", out var priorityElement) && priorityElement.ValueKind == JsonValueKind.String)
        {
            if (!Enum.TryParse<Models.TaskPriority>(priorityElement.GetString(), ignoreCase: true, out var parsedPriority))
            {
                return UnprocessableEntity(new { detail = "invalid priority" });
            }
            task.Priority = parsedPriority;
        }

        if (root.TryGetProperty("category_id", out var categoryIdElement))
        {
            if (categoryIdElement.ValueKind == JsonValueKind.Null)
            {
                // category_id: null が明示的に送られてきた場合は「未分類に戻す」という意味になる。
                task.CategoryId = null;
                task.Category = null;
            }
            else
            {
                var category = await GetOwnedCategoryOrNullAsync(categoryIdElement.GetInt32(), currentUser);
                if (category is null)
                {
                    return UnprocessableEntity(new { detail = "Category not found" });
                }
                task.CategoryId = category.Id;
                task.Category = category;
            }
        }

        task.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(ToResponse(task));
    }

    /// <summary>タスクを削除する。</summary>
    [HttpDelete("{taskId}")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteTask(int taskId)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var task = await GetOwnedTaskOrNullAsync(taskId, currentUser);
        if (task is null)
        {
            return NotFound(new { detail = "Task not found" });
        }

        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
