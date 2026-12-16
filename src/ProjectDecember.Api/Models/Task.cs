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

    // 作成日時。UTCで統一して記録する（タイムゾーンのずれを防ぐため）。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 最終更新日時。タスクの内容を編集するたびにコントローラー側で更新する。
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
