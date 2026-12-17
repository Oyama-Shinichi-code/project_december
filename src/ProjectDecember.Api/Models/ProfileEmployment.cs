using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// プロフィール（スキルシート）1件に対して複数登録できる「職歴（会社単位の入退社履歴）」
// 1件分を表すモデル。「2015-04 XX株式会社 入社」のように、年月・会社名・区分（入社/退社）
// の組で1件とする。案件単位の実績は別モデル(ProfileWorkHistory)で管理しており、
// こちらは「どの会社に所属していたか」という大枠の履歴のみを扱う。
/// <summary>
/// プロフィールに紐づく1件の職歴（年月・会社名・区分）。
/// </summary>
public class ProfileEmployment
{
    public int Id { get; set; }

    // 所有者プロフィールへの外部キー。
    public int ProfileId { get; set; }
    public Profile Profile { get; set; } = null!;

    // 入社・退社等の年月（年月の粒度。詳細はProfileEducation.OccurredOnのコメント参照）。
    public DateOnly? OccurredOn { get; set; }

    [Required]
    [MaxLength(100)]
    public string CompanyName { get; set; } = string.Empty;

    // 区分（"入社", "退社" のいずれか。フロントエンド側で固定の選択肢として入力させる）。
    [Required]
    [MaxLength(20)]
    public string EventType { get; set; } = string.Empty;
}
