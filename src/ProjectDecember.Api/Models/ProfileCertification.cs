using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// プロフィール（スキルシート）1件に対して複数登録できる「資格」1件分を表すモデル。
// 元のExcelシートの「取得日／資格」の行に相当する。件数は可変のため別テーブルにしている。
/// <summary>
/// プロフィールに紐づく1件の資格情報（取得日・資格名）。
/// </summary>
public class ProfileCertification
{
    public int Id { get; set; }

    // 所有者プロフィールへの外部キー。
    public int ProfileId { get; set; }
    public Profile Profile { get; set; } = null!;

    // 取得日。日付の一部（年のみ等）しか分からない場合も考慮し、必須にはしない。
    public DateOnly? AcquiredDate { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty; // 資格名
}
