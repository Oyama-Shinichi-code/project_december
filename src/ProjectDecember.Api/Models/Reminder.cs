using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// タスクの期限とは無関係に、ユーザーが自由に「いつ・何を通知するか」を指定できる
// 汎用リマインダー機能のモデル。指定した日時になったら、プロフィールに登録された
// メールアドレスへ通知メールを送信する（2026-12-25、ユーザー指示により追加）。
/// <summary>
/// ユーザーが任意に設定する「指定時刻になったら通知する」リマインダー1件分。
/// </summary>
public class Reminder
{
    // 主キー。自動採番される。
    public int Id { get; set; }

    // このリマインダーの所有者となるユーザーのID。
    public int UserId { get; set; }
    public User? Owner { get; set; }

    // 通知メールの件名・本文に使う、リマインダーのタイトル（必須）。
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    // 補足メモ。任意項目。
    [MaxLength(1000)]
    public string? Memo { get; set; }

    // 通知を送信する日時（UTC）。この日時を過ぎたタイミングで、バックグラウンド処理が
    // 検知して1回だけ送信する。
    public DateTime NotifyAt { get; set; }

    // 送信済みかどうかのフラグ。送信が終わったリマインダーは二重送信を防ぐためtrueにする。
    public bool IsSent { get; set; } = false;

    // 作成日時（UTC）。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
