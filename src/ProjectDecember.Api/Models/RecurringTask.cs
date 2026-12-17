using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// 「繰り返しタスク」の設定（テンプレート）を表すテーブル。
// 2026-12-17、ユーザー指示により追加。毎日/毎週/毎月といった間隔と、開始日・終了日
// （ユーザー指示により両方必須。「ある期間だけ」繰り返すタスクを作る想定で、
// 終了日なしの無期限繰り返しは対象外にしている）をここに保存し、
// 作成時にこの範囲内の各該当日について実際のTaskレコードを1件ずつ生成する
// （Controllers/RecurringTasksController.cs参照）。生成された各Taskは
// RecurringTaskId で、どの繰り返し設定から作られたかを辿れるようにしている
// （このテンプレート自体を削除すると、生成済みのTaskも道連れでカスケード削除される。
// Data/AppDbContext.cs参照）。
/// <summary>
/// 繰り返しタスクの設定（毎日/毎週/毎月のいずれかの間隔、開始日〜終了日）を表すテーブル。
/// 必ず1人のユーザー（UserId）に紐づき、他のユーザーからは参照・操作できない。
/// </summary>
public class RecurringTask
{
    // 主キー。自動採番される。
    public int Id { get; set; }

    // この繰り返しタスクの所有者となるユーザーのID。
    public int UserId { get; set; }
    public User? Owner { get; set; }

    // 生成される各タスクに付けるカテゴリーのID。任意項目。
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    // 生成される各タスクのタイトル・詳細・優先度（通常のタスク作成と同じ項目をそのまま複製して使う）。
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    // 繰り返しの間隔の種類（毎日/毎週/毎月）。
    public RecurrenceType RecurrenceType { get; set; }

    // 毎週(Weekly)のときだけ使う。繰り返す曜日をカンマ区切りの数字で保存する
    // （0=日曜〜6=土曜。DayOfWeek enumの数値と合わせている）。
    // 例: 月・水・金なら "1,3,5"。Weekly以外のときはnullのままでよい。
    public string? DaysOfWeek { get; set; }

    // 毎月(Monthly)のときだけ使う。繰り返す日付（1〜31）。
    // 該当月にその日付が存在しない場合（例: 31日指定で2月）はその月はスキップする
    // （Services/RecurrenceDateCalculator.cs参照）。Monthly以外のときはnullのままでよい。
    public int? DayOfMonth { get; set; }

    // 繰り返しの対象期間（両方必須。この範囲内の該当日についてのみTaskを生成する）。
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    // 作成日時。UTCで統一して記録する。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // この繰り返し設定から生成された実際のタスク一覧（1繰り返し設定に対して複数のタスク = 1対多）。
    public List<Task> Tasks { get; set; } = new();
}
