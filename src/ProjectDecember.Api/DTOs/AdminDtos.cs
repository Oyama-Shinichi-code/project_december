namespace ProjectDecember.Api.DTOs;

// === このファイルについて ===
// 管理者向けAPI（AdminController）が使うDTOをまとめたファイル。
// 一般のUserResponse(DTOs/AuthDtos.cs)と分けているのは、将来的に管理者専用の
// レスポンス（プロフィール情報を含める等）に拡張しやすくするため。

/// <summary>管理者向けのユーザー一覧に含める1件分の情報。</summary>
public class AdminUserListItem
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public Models.UserRole Role { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// 管理者が他ユーザーのプロフィールを閲覧するAPI（AdminController.GetUserProfile）のレスポンス。
/// 対象ユーザーのユーザー名も一緒に返す（画面側で「〇〇さんのプロフィール」のように表示するため）。
/// </summary>
public class AdminUserProfileResponse
{
    public string Username { get; set; } = string.Empty;
    public ProfileResponse Profile { get; set; } = new();
}
