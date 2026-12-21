using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// 案件管理・社員マッチング機能の中心となる「案件」1件を表すモデル。2026-12-21、ユーザー指示により
// 新規追加（「案件情報の登録・編集」→「必要スキル設定」→「マッチング率算出」→「アサイン」→
// 「稼働状況管理」という流れのうち、最初の土台にあたる）。
// 案件に必要なスキル（複数件）はProjectRequiredSkillに分けて1対多で持たせている
// （Profile:ProfileSkillと同じ考え方。Models/ProfileSkill.cs参照）。
// 登録・編集・削除は管理者のみ（Controllers/ProjectController.cs側でチェックする。
// EquipmentControllerと同じ権限方針）。
/// <summary>
/// 案件1件を表すテーブル。案件情報の登録・編集・削除は管理者のみ行える。
/// </summary>
public class Project
{
    // 主キー。自動採番される。
    public int Id { get; set; }

    // 案件名（必須）。
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    // クライアント（取引先）名。任意項目（社内案件などクライアントが無い場合もあるため）。
    [MaxLength(100)]
    public string? ClientName { get; set; }

    // 案件概要・業務内容の自由記述。長文になりうるため、プロフィールの自由記述欄と同じ上限(1000文字)にする
    // （Models/Profile.csのSelfPr等と同じ考え方。入力多量による登録失敗を防ぐため）。
    [MaxLength(1000)]
    public string? Description { get; set; }

    // 開始日・終了予定日。どちらも未確定の場合があるため任意項目。
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    // 進行状況（募集中/進行中/終了）。デフォルトは「募集中」（新規登録した案件はまだ人を探している状態のため）。
    public ProjectStatus Status { get; set; } = ProjectStatus.Recruiting;

    // 登録日時・最終更新日時。UTCで統一して記録する（Equipment.CreatedAt、Profile.UpdatedAtと同じ方針）。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // この案件に必要なスキル（複数件）。
    public List<ProjectRequiredSkill> RequiredSkills { get; set; } = new();

    // この案件にアサインされているメンバー（複数件）。2026-12-21、ユーザー指示により
    // 「案件への社員アサイン」機能を追加した際に追加。Models/ProjectAssignment.cs参照。
    public List<ProjectAssignment> Assignments { get; set; } = new();
}
