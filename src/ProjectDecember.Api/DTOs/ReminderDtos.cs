namespace ProjectDecember.Api.DTOs;

// === このファイルについて ===
// 汎用リマインダー機能のAPIで使う、リクエスト/レスポンス専用のデータ構造。
// DBのモデル（Models/Reminder.cs）とAPIでやり取りする形を分離するためのDTO層
// （2026-12-25、ユーザー指示により通知メール機能を追加した際に追加）。

/// <summary>
/// リマインダー一覧取得・作成後の応答で使うレスポンス形式。
/// </summary>
public class ReminderResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Memo { get; set; }
    public DateTime NotifyAt { get; set; }
    public bool IsSent { get; set; }
}

/// <summary>
/// リマインダー新規作成時に受け取るリクエスト形式。
/// </summary>
public class ReminderCreateRequest
{
    public string Title { get; set; } = string.Empty;
    public string? Memo { get; set; }
    public DateTime NotifyAt { get; set; }
}
