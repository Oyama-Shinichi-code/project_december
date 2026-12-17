using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.Services;

// === このファイルについて ===
// 繰り返しタスクの設定（RecurrenceType + 開始日・終了日 + 曜日/日付指定）から、
// 実際にタスクを作るべき日付の一覧を計算するヘルパー。2026-12-17、ユーザー指示により
// 繰り返しタスク機能を追加した際に新設。Controllers/RecurringTasksController.cs側で
// この計算結果の日付1件ごとにTaskレコードを1件生成する。
/// <summary>
/// 繰り返しタスクの設定から、開始日〜終了日の範囲内で該当する日付の一覧を計算する。
/// </summary>
public static class RecurrenceDateCalculator
{
    /// <summary>
    /// 繰り返し設定（種類・開始日・終了日・曜日/日付指定）から該当する日付を昇順で列挙する。
    /// daysOfWeek・dayOfMonthは、recurrenceTypeに対応しないほうは無視してよい
    /// （WeeklyならdaysOfWeekのみ参照、MonthlyならdayOfMonthのみ参照、Dailyはどちらも参照しない）。
    /// </summary>
    public static List<DateOnly> CalculateDates(
        RecurrenceType recurrenceType,
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyCollection<DayOfWeek>? daysOfWeek,
        int? dayOfMonth)
    {
        var result = new List<DateOnly>();

        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            var matches = recurrenceType switch
            {
                RecurrenceType.Daily => true,
                // 指定された曜日のいずれかに一致するかどうか。
                RecurrenceType.Weekly => daysOfWeek is not null && daysOfWeek.Contains(date.DayOfWeek),
                // 該当月にその日付が存在しない場合（例: 31日指定で2月・4月等）は一致しない扱いにする
                // （無理に月末に繰り下げる等はせず、単にその月はスキップする）。
                RecurrenceType.Monthly => dayOfMonth is not null && date.Day == dayOfMonth.Value,
                _ => false,
            };

            if (matches)
            {
                result.Add(date);
            }
        }

        return result;
    }
}
