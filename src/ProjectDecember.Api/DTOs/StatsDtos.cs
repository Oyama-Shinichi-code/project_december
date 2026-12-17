using System.Text.Json.Serialization;

namespace ProjectDecember.Api.DTOs;

/// <summary>
/// 優先度（高/中/低）ごとのタスク件数。完了・未完了を問わず、ログイン中ユーザーが持つ
/// 全タスクを対象に集計する（StatsController.GetSummary参照）。
/// </summary>
public class PriorityBreakdownResponse
{
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
}

/// <summary>
/// 1週間分の完了タスク数。WeekStartはその週の日曜日の日付
/// （本アプリのカレンダー表示が日曜始まりのため、集計もそれに合わせている）。
/// </summary>
public class WeeklyCompletionItem
{
    // DateOnlyJsonConverterはDateOnly?専用のため、ここもDateOnly?にしている
    // （値自体は必ず入るが、nullになることはない。TaskResponse.DueDateと同じ理由）。
    [JsonConverter(typeof(DateOnlyJsonConverter))]
    public DateOnly? WeekStart { get; set; }

    public int Count { get; set; }
}

/// <summary>
/// 締め切りの近さ別の件数一覧に載せる、個別タスクの最小限の情報。
/// 一覧表示だけが目的のため、タスク一覧（TaskResponse）のような全項目は持たない。
/// </summary>
public class DeadlineTaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;

    [JsonConverter(typeof(DateOnlyJsonConverter))]
    public DateOnly? DueDate { get; set; }
}

/// <summary>
/// 未完了タスクを締め切りの近さで5段階に分類した件数・一覧（StatsController.GetSummary参照）。
/// 完了済みタスクは対象外（完了していれば締め切りを気にする必要がないため）。
/// </summary>
public class DeadlineBreakdownResponse
{
    // 期限が今日より前（過ぎている）。
    public int Overdue { get; set; }
    // 期限が今日。
    public int Today { get; set; }
    // 期限が明日から3日後まで。
    public int Within3Days { get; set; }
    // 期限が4日後から7日後まで。
    public int WithinWeek { get; set; }
    // 期限が8日後より先、または期限未設定。
    public int Later { get; set; }

    // 緊急度が特に高い「超過」「本日期限」の2区分だけは、件数だけでなくタスク名も一覧表示する
    // （2026-12-17、ユーザー指示により追加。一目で「何をすべきか」が分かるようにするため）。
    public List<DeadlineTaskItem> OverdueTasks { get; set; } = new();
    public List<DeadlineTaskItem> TodayTasks { get; set; } = new();
}

/// <summary>タスク統計画面（/stats）に表示する集計結果をまとめたレスポンス。</summary>
public class StatsSummaryResponse
{
    public int TotalTasks { get; set; }
    public int CompletedTasks { get; set; }
    public int IncompleteTasks { get; set; }
    public PriorityBreakdownResponse PriorityBreakdown { get; set; } = new();

    // 直近8週間分（当該週を含む）。古い週から新しい週の順に並べる。
    public List<WeeklyCompletionItem> WeeklyCompletions { get; set; } = new();

    // 締め切りが近い/超過しているタスクの分布（2026-12-17、ユーザー指示により追加）。
    public DeadlineBreakdownResponse DeadlineBreakdown { get; set; } = new();
}
