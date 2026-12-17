using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

/// <summary>
/// タスク統計画面（Pages/Stats.cshtml, URL "/stats"）向けの集計結果を返すAPIコントローラー。
/// ログイン中ユーザー自身のタスクのみを集計対象にする（他ユーザーのタスクは混在させない）。
/// </summary>
[ApiController]
[Route("api/stats")]
public class StatsController : ControllerBase
{
    // 週ごとの完了数を何週間分表示するか（当該週を含めて8週間。2026-12-17、ユーザー指示により決定）。
    private const int WeeklyCompletionWeekCount = 8;

    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public StatsController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    /// <summary>
    /// タスク統計のサマリーを取得する。
    /// - 合計タスク数／完了数／未完了数
    /// - 優先度（高/中/低）ごとの内訳（完了・未完了を問わず全タスクが対象）
    /// - 直近8週間（当該週を含む）の「週ごとの完了数」。週は日曜始まり
    ///   （本アプリのカレンダー表示の曜日並びに合わせている。Models/Task.cs の CompletedAt 参照。
    ///   CompletedAtはタスクを完了にした瞬間の日時で、タイトル編集等では変化しないため、
    ///   「完了にした日」の集計に使える。UTCの日付を基準に週を区切っている点に注意）。
    /// - 未完了タスクを締め切りの近さで5段階に分類した件数・一覧（DeadlineBreakdownResponse参照。
    ///   2026-12-17、ユーザー指示により追加）。
    /// </summary>
    [HttpGet("summary")]
    public async System.Threading.Tasks.Task<IActionResult> GetSummary()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        // ログイン中ユーザー自身の全タスクを取得する。1人あたりのタスク数は多くても
        // 数百件程度を想定しており、集計のたびに全件メモリに読み込んでも問題にならない規模のため、
        // DB側での集計関数（GROUP BY等）は使わず、取得後にLINQでまとめて集計する。
        var allTasks = await _db.Tasks
            .Where(t => t.UserId == currentUser.Id)
            .ToListAsync();

        var totalTasks = allTasks.Count;
        var completedTasks = allTasks.Count(t => t.IsDone);
        var incompleteTasks = totalTasks - completedTasks;

        var priorityBreakdown = new PriorityBreakdownResponse
        {
            High = allTasks.Count(t => t.Priority == TaskPriority.High),
            Medium = allTasks.Count(t => t.Priority == TaskPriority.Medium),
            Low = allTasks.Count(t => t.Priority == TaskPriority.Low),
        };

        var weeklyCompletions = BuildWeeklyCompletions(allTasks);
        var deadlineBreakdown = BuildDeadlineBreakdown(allTasks);

        return Ok(new StatsSummaryResponse
        {
            TotalTasks = totalTasks,
            CompletedTasks = completedTasks,
            IncompleteTasks = incompleteTasks,
            PriorityBreakdown = priorityBreakdown,
            WeeklyCompletions = weeklyCompletions,
            DeadlineBreakdown = deadlineBreakdown,
        });
    }

    /// <summary>
    /// 未完了タスクを締め切りの近さで5段階（超過/本日/3日以内/1週間以内/それ以降）に分類する
    /// （2026-12-17、ユーザー指示により追加）。完了済みタスクは対象外。
    /// 「超過」「本日」の2区分だけは、件数に加えて具体的なタスク名も一覧として返す
    /// （緊急度が高い区分なので、グラフの件数だけでなく「何のタスクか」が一目で分かるようにするため）。
    /// </summary>
    private static DeadlineBreakdownResponse BuildDeadlineBreakdown(List<Models.Task> tasks)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var breakdown = new DeadlineBreakdownResponse();

        // 一覧表示用に、期限日が近い順（古い順）に並べ替えておく。
        var incompleteTasksWithDueDate = tasks
            .Where(t => !t.IsDone && t.DueDate is not null)
            .OrderBy(t => t.DueDate)
            .ToList();

        foreach (var task in incompleteTasksWithDueDate)
        {
            // DayNumberは「西暦1年1月1日からの通算日数」。2つのDateOnlyの差を日数で求めるために使う
            // （DateOnly自体はTimeSpanへの減算をサポートしていないため）。
            var daysUntilDue = task.DueDate!.Value.DayNumber - today.DayNumber;

            if (daysUntilDue < 0)
            {
                breakdown.Overdue++;
                breakdown.OverdueTasks.Add(ToDeadlineTaskItem(task));
            }
            else if (daysUntilDue == 0)
            {
                breakdown.Today++;
                breakdown.TodayTasks.Add(ToDeadlineTaskItem(task));
            }
            else if (daysUntilDue <= 3)
            {
                breakdown.Within3Days++;
            }
            else if (daysUntilDue <= 7)
            {
                breakdown.WithinWeek++;
            }
            else
            {
                breakdown.Later++;
            }
        }

        // 期限未設定の未完了タスクは、緊急度を判断できないため「それ以降」の件数に含める
        // （一覧表示の対象にはしない）。
        breakdown.Later += tasks.Count(t => !t.IsDone && t.DueDate is null);

        return breakdown;
    }

    private static DeadlineTaskItem ToDeadlineTaskItem(Models.Task task) => new()
    {
        Id = task.Id,
        Title = task.Title,
        DueDate = task.DueDate,
    };

    /// <summary>
    /// 完了済みタスクのCompletedAtを「週ごとの完了数」に集計する。
    /// 直近8週間（当該週を含む）を対象に、データが無い週も0件として必ず表示する
    /// （グラフとして並べたときに週が歯抜けにならないようにするため）。
    /// </summary>
    private static List<WeeklyCompletionItem> BuildWeeklyCompletions(List<Models.Task> tasks)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        // DayOfWeekはSunday=0, Saturday=6。todayからその分だけ引けば、その週の日曜日になる
        // （本アプリのカレンダー表示（tasks.jsのweekdayNames）も日曜始まりのため合わせている）。
        var currentWeekStart = today.AddDays(-(int)today.DayOfWeek);
        var earliestWeekStart = currentWeekStart.AddDays(-7 * (WeeklyCompletionWeekCount - 1));

        // 0件の週も表示するため、先に対象の全週を0件で用意しておく。
        var weeklyCounts = new SortedDictionary<DateOnly, int>();
        for (var i = 0; i < WeeklyCompletionWeekCount; i++)
        {
            weeklyCounts[earliestWeekStart.AddDays(7 * i)] = 0;
        }

        foreach (var task in tasks)
        {
            if (!task.IsDone || task.CompletedAt is null)
            {
                continue;
            }

            var completedDate = DateOnly.FromDateTime(task.CompletedAt.Value);
            if (completedDate < earliestWeekStart)
            {
                // 集計対象の8週間より前に完了したタスクは対象外。
                continue;
            }

            var weekStart = completedDate.AddDays(-(int)completedDate.DayOfWeek);
            if (weeklyCounts.ContainsKey(weekStart))
            {
                weeklyCounts[weekStart]++;
            }
        }

        return weeklyCounts
            .Select(kv => new WeeklyCompletionItem { WeekStart = kv.Key, Count = kv.Value })
            .ToList();
    }
}
