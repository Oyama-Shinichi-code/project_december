using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// プロフィール（スキルシート）1件に対して複数登録できる「学歴」1件分を表すモデル。
// 「2010-04 XX高等学校 入学」のように、年月・学校名・区分（入学/卒業/中退）の組で
// 1件とする。1人のユーザーが複数の学校歴（小中高大学院等）を持つため別テーブルにしている。
/// <summary>
/// プロフィールに紐づく1件の学歴（年月・学校名・区分）。
/// </summary>
public class ProfileEducation
{
    public int Id { get; set; }

    // 所有者プロフィールへの外部キー。
    public int ProfileId { get; set; }
    public Profile Profile { get; set; } = null!;

    // 入学・卒業等の年月。日付までは不要なことが多いため年月の粒度で保存する
    // （DateOnly型を流用し、保存時は常に1日を補って扱う。詳細はProfileControllerの変換処理参照）。
    public DateOnly? OccurredOn { get; set; }

    [Required]
    [MaxLength(100)]
    public string SchoolName { get; set; } = string.Empty;

    // 学部・学科（例: "情報工学部 情報工学科"）。高校以下では空欄のままでよいため任意項目にしている。
    [MaxLength(100)]
    public string? Department { get; set; }

    // 区分（"入学", "卒業", "中退" のいずれか。フロントエンド側で固定の選択肢として入力させる）。
    [Required]
    [MaxLength(20)]
    public string EventType { get; set; } = string.Empty;
}
