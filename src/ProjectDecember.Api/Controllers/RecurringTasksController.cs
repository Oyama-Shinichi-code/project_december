using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

// === このファイルについて ===
// 「繰り返しタスク」（毎日・毎週・毎月の間隔で、ある期間だけ自動的にタスクを作り続ける機能）の
// APIエンドポイントを定義するコントローラー。2026-12-17、ユーザー指示により追加。
// 通常のタスク(/api/tasks, TasksController)とは別のテーブル(RecurringTask)・別の
// エンドポイント(/api/recurring-tasks)として扱う。作成時に、指定された間隔・期間に
// 該当する日付をRecurrenceDateCalculatorで計算し、その日付の数だけ通常のTaskを
// 一括生成する（生成後は、各Taskは通常のタスクと全く同じ操作（完了切替・編集・削除）が
// TasksController側で個別に行える。繰り返し設定自体を削除すると、生成済みのTaskも
// まとめてカスケード削除される。Data/AppDbContext.cs参照）。
/// <summary>
/// 繰り返しタスク（設定の作成・一覧・削除）のAPIエンドポイントを定義するコントローラー。
/// </summary>
[ApiController]
[Route("api/recurring-tasks")]
public class RecurringTasksController : ControllerBase
{
    // タイトルの表示幅上限は通常のタスクと同じ（TasksController.TitleMaxDisplayWidth参照）。
    private const int TitleMaxDisplayWidth = 30;

    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public RecurringTasksController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    private static RecurringTaskResponse ToResponse(RecurringTask recurringTask, int generatedTaskCount) => new()
    {
        Id = recurringTask.Id,
        Title = recurringTask.Title,
        Description = recurringTask.Description,
        CategoryId = recurringTask.CategoryId,
        CategoryName = recurringTask.Category?.Name,
        Priority = recurringTask.Priority,
        RecurrenceType = recurringTask.RecurrenceType,
        DaysOfWeek = ParseDaysOfWeek(recurringTask.DaysOfWeek),
        DayOfMonth = recurringTask.DayOfMonth,
        StartDate = recurringTask.StartDate,
        EndDate = recurringTask.EndDate,
        GeneratedTaskCount = generatedTaskCount,
    };

    /// <summary>DaysOfWeekのCSV文字列（例: "1,3,5"）を DayOfWeek のリストに変換する。</summary>
    private static List<DayOfWeek>? ParseDaysOfWeek(string? csv)
    {
        if (string.IsNullOrEmpty(csv))
        {
            return null;
        }
        return csv.Split(',')
            .Select(part => (DayOfWeek)int.Parse(part))
            .ToList();
    }

    /// <summary>
    /// 新しい繰り返しタスクを作成する。
    /// 間隔（毎日/毎週/毎月）・開始日・終了日から該当する日付を計算し、その日付の数だけ
    /// 通常のTaskを一括生成する。生成件数が0件（例: 曜日指定が期間内に一度も来ない）の
    /// 場合でも、設定自体はエラーにせず保存する（期間を後から見直せるようにするため）。
    /// </summary>
    [HttpPost]
    public async System.Threading.Tasks.Task<IActionResult> CreateRecurringTask([FromBody] RecurringTaskCreateRequest request)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        if (TextWidthHelper.GetDisplayWidth(request.Title) > TitleMaxDisplayWidth)
        {
            return UnprocessableEntity(new { detail = "title is too long" });
        }

        if (request.StartDate is null || request.EndDate is null)
        {
            return UnprocessableEntity(new { detail = "start_date and end_date are required" });
        }
        if (request.EndDate.Value < request.StartDate.Value)
        {
            return UnprocessableEntity(new { detail = "end_date must not be before start_date" });
        }

        // 間隔の種類に応じて、曜日/日付指定が必須項目として送られてきているかを確認する。
        string? daysOfWeekCsv = null;
        if (request.RecurrenceType == RecurrenceType.Weekly)
        {
            if (request.DaysOfWeek is null || request.DaysOfWeek.Count == 0)
            {
                return UnprocessableEntity(new { detail = "days_of_week is required for weekly recurrence" });
            }
            // 重複指定・順序のばらつきを吸収するため、昇順かつ重複なしに整えてから保存する。
            daysOfWeekCsv = string.Join(",", request.DaysOfWeek.Select(d => (int)d).Distinct().OrderBy(d => d));
        }
        else if (request.RecurrenceType == RecurrenceType.Monthly)
        {
            if (request.DayOfMonth is null)
            {
                return UnprocessableEntity(new { detail = "day_of_month is required for monthly recurrence" });
            }
        }

        Category? category = null;
        if (request.CategoryId is not null)
        {
            category = await _db.Categories.FindAsync(request.CategoryId.Value);
            if (category is null || category.UserId != currentUser.Id)
            {
                return UnprocessableEntity(new { detail = "Category not found" });
            }
        }

        var recurringTask = new RecurringTask
        {
            UserId = currentUser.Id,
            Title = request.Title,
            Description = request.Description,
            CategoryId = category?.Id,
            Category = category,
            Priority = request.Priority,
            RecurrenceType = request.RecurrenceType,
            DaysOfWeek = daysOfWeekCsv,
            DayOfMonth = request.RecurrenceType == RecurrenceType.Monthly ? request.DayOfMonth : null,
            StartDate = request.StartDate.Value,
            EndDate = request.EndDate.Value,
        };
        _db.RecurringTasks.Add(recurringTask);

        // 該当する日付を計算し、1日につき1件ずつ通常のTaskを生成する
        // （生成された各Taskは、以後は通常のタスクと同じくTasksController側で個別に操作できる）。
        var dates = RecurrenceDateCalculator.CalculateDates(
            request.RecurrenceType,
            request.StartDate.Value,
            request.EndDate.Value,
            request.DaysOfWeek,
            request.DayOfMonth);

        foreach (var date in dates)
        {
            _db.Tasks.Add(new Models.Task
            {
                UserId = currentUser.Id,
                Title = request.Title,
                Description = request.Description,
                DueDate = date,
                CategoryId = category?.Id,
                Priority = request.Priority,
                RecurringTaskTemplate = recurringTask,
            });
        }

        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(recurringTask, dates.Count));
    }

    /// <summary>ログイン中ユーザー自身の繰り返しタスク設定を一覧取得する。</summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> ListRecurringTasks()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var recurringTasks = await _db.RecurringTasks
            .Include(r => r.Category)
            .Include(r => r.Tasks)
            .Where(r => r.UserId == currentUser.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return Ok(recurringTasks.Select(r => ToResponse(r, r.Tasks.Count)));
    }

    /// <summary>
    /// 繰り返しタスク設定を削除する。生成済みのTaskも（完了済みかどうかに関わらず）
    /// まとめてカスケード削除される（Data/AppDbContext.cs参照）。
    /// </summary>
    [HttpDelete("{recurringTaskId}")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteRecurringTask(int recurringTaskId)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        // 生成済みのTasksも一緒に読み込んでおく。InMemoryプロバイダー（テスト環境）では、
        // カスケード削除は「変更追跡に読み込まれているエンティティ」に対してのみ働くため、
        // Includeせずに削除すると生成済みタスクが削除されずに残ってしまう
        // （本番のSQLiteではDB側のON DELETE CASCADEで自動的に消えるが、挙動を環境間で
        // 一致させるため、ここで明示的にIncludeしておく）。
        var recurringTask = await _db.RecurringTasks
            .Include(r => r.Tasks)
            .FirstOrDefaultAsync(r => r.Id == recurringTaskId);
        if (recurringTask is null || recurringTask.UserId != currentUser.Id)
        {
            return NotFound(new { detail = "Recurring task not found" });
        }

        _db.RecurringTasks.Remove(recurringTask);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
