using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ProjectDecember.Api.Models;

/// <summary>
/// ユーザーアカウントを表すテーブル。
/// パスワードは平文では保存せず、BCryptでハッシュ化した文字列（HashedPassword）のみを保存する。
/// </summary>
public class User
{
    // 主キー。自動採番される。
    public int Id { get; set; }

    // ログイン時に使うユーザー名。重複登録を防ぐため DbContext 側で Unique インデックスを設定する。
    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    // BCryptでハッシュ化したパスワード文字列を保存する（平文は一切保存しない）。
    [Required]
    [MaxLength(255)]
    public string HashedPassword { get; set; } = string.Empty;

    // 登録日時。UTCで統一して記録する（タイムゾーンのずれを防ぐため）。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // このユーザーが持つタスク一覧（1人のユーザーに対して複数のタスク = 1対多）。
    // DbContext側でカスケード削除を設定しており、ユーザーを削除すると紐づくタスクも自動的に削除される。
    public List<Task> Tasks { get; set; } = new();
}
