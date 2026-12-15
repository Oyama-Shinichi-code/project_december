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
        var task = await _db.Tasks.FindAsync(taskId);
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
    };

    /// <summary>新しいタスクを作成する。作成者は常にログイン中のユーザー自身になる。</summary>
    [HttpPost]
    public async System.Threading.Tasks.Task<IActionResult> CreateTask([FromBody] TaskCreateRequest request)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var newTask = new Models.Task
        {
            UserId = currentUser.Id,
            Title = request.Title,
            Description = request.Description,
            DueDate = request.DueDate,
        };
        _db.Tasks.Add(newTask);
        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(newTask));
    }

    /// <summary>
    /// ログイン中ユーザー自身のタスクのみを一覧取得する（他ユーザーのタスクは絶対に含めない）。
    /// 並び順は期限日の昇順（期限未設定のタスクは常に最後）で固定する。
    /// </summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> ListTasks()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        // 期限未設定（null）のタスクは常に最後に表示したいので、
        // 「期限が設定されているかどうか（降順で設定済み=trueを先に）」を第一ソートキーにする。
        var tasks = await _db.Tasks
            .Where(t => t.UserId == currentUser.Id)
            .OrderByDescending(t => t.DueDate != null)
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
            if (string.IsNullOrEmpty(title) || title.Length > 200)
            {
                return UnprocessableEntity(new { detail = "title must be between 1 and 200 characters" });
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
            task.DueDate = dueDateElement.ValueKind == JsonValueKind.Null
                ? null
                : DateOnly.ParseExact(dueDateElement.GetString()!, "yyyy-MM-dd");
        }

        if (root.TryGetProperty("is_done", out var isDoneElement) && isDoneElement.ValueKind != JsonValueKind.Null)
        {
            task.IsDone = isDoneElement.GetBoolean();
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
