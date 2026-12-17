namespace ProjectDecember.Api.Models;

/// <summary>
/// タスクの優先度。高/中/低の3段階（2026-12-17、ユーザー指示により追加）。
/// 数値（0,1,2）はDBに保存する実際の値であり、並び替え時に「高いほうを上に出す」
/// 計算（降順ソート）がそのまま使えるよう、高いほど大きい数値になるようにしている。
/// JSON上は Program.cs の JsonStringEnumConverter 設定により、数値ではなく
/// "low" / "medium" / "high" の文字列としてやり取りする。
/// </summary>
public enum TaskPriority
{
    Low = 0,
    Medium = 1,
    High = 2,
}
