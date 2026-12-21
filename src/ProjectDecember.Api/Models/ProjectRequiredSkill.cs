using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// 案件(Project)1件に対して複数登録できる「必要スキル」1件分を表すモデル。2026-12-21、
// ユーザー指示により案件管理・社員マッチング機能を追加した際に新規作成。
// 社員の保有スキル（Models/ProfileSkill.cs）と同じ形（スキル名＋習熟レベルA〜D）で持たせることで、
// マッチング処理（案件の必要スキルと社員の保有スキルを名前で突き合わせ、レベルを比較する）を
// 単純な比較ロジックで実装できるようにしている。
/// <summary>
/// 案件に紐づく1件の必要スキル項目（名前・必要習熟レベル）。
/// </summary>
public class ProjectRequiredSkill
{
    public int Id { get; set; }

    // 所有者案件への外部キー。
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    // スキル名（例: "C#", "SQL Server"）。ProfileSkill.Nameと同じ自由入力形式にし、
    // マッチング時に文字列比較で突き合わせる（表記ゆれがあると一致しなくなる点はフロントエンドの
    // 入力補助＝既存のマスタ候補リストを流用することである程度防ぐ想定）。
    [Required]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    // 必要な習熟レベル（A/B/C/Dのいずれか。Profile.cshtmlのスキルレベル選択肢と同じ）。
    // 未指定（null）の場合は「スキルを持っていればレベルを問わない」ことを表す。
    [MaxLength(20)]
    public string? RequiredLevel { get; set; }
}
