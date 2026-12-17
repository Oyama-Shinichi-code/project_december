namespace ProjectDecember.Api.Models;

/// <summary>
/// 繰り返しタスクの間隔の種類（2026-12-17、ユーザー指示により追加）。
/// Daily=毎日, Weekly=毎週（曜日を指定）, Monthly=毎月（日付を指定）。
/// JSON上は Program.cs の JsonStringEnumConverter 設定により、数値ではなく
/// "Daily" / "Weekly" / "Monthly" の文字列としてやり取りする
/// （他のenum（TaskPriority等）と同じ扱い。DTOs/RecurringTaskDtos.cs参照）。
/// </summary>
public enum RecurrenceType
{
    Daily = 0,
    Weekly = 1,
    Monthly = 2,
}
