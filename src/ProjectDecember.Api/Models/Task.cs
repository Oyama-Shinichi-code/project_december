using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

/// <summary>
/// 1件のタスク（TODO項目）を表すテーブル。
/// 必ず1人のユーザー（UserId）に紐づき、他のユーザーからは参照・操作できない
/// （アクセス制御はコントローラー側で、ログイン中のユーザーIDと一致するかをチェックして実現する）。
/// </summary>
/// <remarks>
/// クラス名の Task は System.Threading.Tasks.Task と同名のため、非同期処理を書く箇所では
/// 完全修飾名 System.Threading.Tasks.Task を使い、このモデルクラスとの衝突を避ける。
/// </remarks>
public class Task
{
    // 主キー。自動採番される。
    public int Id { get; set; }

    // このタスクの所有者となるユーザーのID。外部キー制約でUsersテーブルと結びつける。
    public int UserId { get; set; }
    public User? Owner { get; set; }

    // このタスクが属するカテゴリーのID。任意項目（未分類のタスクも許可するためnull許容）。
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    // タスクのタイトル。要件定義書より必須項目。
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    // タスクの詳細説明。任意項目。
    public string? Description { get; set; }

    // 期限。任意項目。日付のみを保持する（時刻は持たない）。
    public DateOnly? DueDate { get; set; }

    // 完了フラグ。デフォルトは未完了（false）。
    public bool IsDone { get; set; } = false;

    // 優先度（高/中/低）。デフォルトは「中」（2026-12-17、ユーザー指示により追加。
    // 既存タスク・新規作成時に優先度を指定しなかった場合、極端な値にならないよう中間の「中」を既定値にした）。
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    // 作成日時。UTCで統一して記録する（タイムゾーンのずれを防ぐため）。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 最終更新日時。タスクの内容を編集するたびにコントローラー側で更新する。
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // 完了にした日時。未完了の間はnull。IsDoneがfalse→trueに変わったタイミングで
    // コントローラー側がセットし、true→falseに戻すとnullに戻す（タスク統計画面の
    // 「週ごとの完了数」集計で使う。UpdatedAtはタイトル編集等でも更新されてしまい
    // 「完了にした日」としては不正確なため、専用の列として2026-12-17、ユーザー指示により追加）。
    public DateTime? CompletedAt { get; set; }

    // このタスクが繰り返しタスクから自動生成されたものである場合、元になった
    // RecurringTaskのID。手動で作られた通常のタスクはnullのまま（2026-12-17、
    // ユーザー指示により繰り返しタスク機能を追加した際に追加。Models/RecurringTask.cs参照。
    // 繰り返し設定（RecurringTask）を削除すると、ここが紐づく生成済みタスクも
    // カスケード削除される。各タスクの完了/未完了・編集・削除自体は、通常のタスクと
    // 全く同じ操作（TasksController）で個別に行える想定）。
    public int? RecurringTaskId { get; set; }
    public RecurringTask? RecurringTaskTemplate { get; set; }

    // 期限通知メールを送信済みかどうかのフラグ。期日当日の0時（または登録時点で
    // 既に期日を過ぎている/当日の場合は登録直後）に1回だけ送信するための目印。
    // 一度送ったタスクを編集しても再送はしない（DueDateを変更した場合のみ、
    // コントローラー側でこのフラグをfalseに戻して再送対象にする）。
    // 2026-12-25、ユーザー指示によりタスク期限通知メール機能を追加した際に追加。
    public bool DueDateNotificationSent { get; set; } = false;
}
