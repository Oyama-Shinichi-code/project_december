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

    // 権限区分（一般メンバー / 管理者）。デフォルトは一般メンバー。
    // 管理者への昇格は専用APIで行う（新規登録では常にMemberとして作成される）。
    public UserRole Role { get; set; } = UserRole.Member;

    // 固定の初期管理者アカウント（ユーザー名）。AppDbContext側でアプリ起動時に
    // このユーザー名で管理者が必ず1人存在するようにシード（自動作成）する。
    // 乱数等でユーザー名を生成せず固定値にしているのは、チーム全員の環境で
    // 同じ管理者アカウントが確実に存在する状態にするため。
    public const string InitialAdminUsername = "master_admin";

    // このユーザーが持つタスク一覧（1人のユーザーに対して複数のタスク = 1対多）。
    // DbContext側でカスケード削除を設定しており、ユーザーを削除すると紐づくタスクも自動的に削除される。
    public List<Task> Tasks { get; set; } = new();

    // このユーザーが持つカテゴリー一覧（1人のユーザーに対して複数のカテゴリー = 1対多）。
    // DbContext側でカスケード削除を設定しており、ユーザーを削除すると紐づくカテゴリーも自動的に削除される。
    public List<Category> Categories { get; set; } = new();

    // このユーザーのプロフィール（スキルシート）。1人のユーザーに対して1件のみ（1対1）。
    // 新規登録時点では作成されず、ユーザーが初めて保存した時点でレコードが作られる想定。
    public Profile? Profile { get; set; }
}
