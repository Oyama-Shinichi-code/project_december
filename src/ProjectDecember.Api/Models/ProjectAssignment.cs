using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// 案件(Project)とユーザー(User)の多対多の関係（「どのメンバーがどの案件にアサインされているか」）を
// 表す中間テーブル。2026-12-21、ユーザー指示により「案件管理・社員マッチングシステム」の
// 「案件への社員アサイン」段階として新規作成。
// 1人のメンバーが同じ案件に複数回アサインされる（稼働期間をずらして複数回参加する）ケースも
// 想定し、Project:Userの組み合わせに一意制約は付けない（ユーザー指示により決定。
// Data/AppDbContext.csのコメントも参照）。
/// <summary>
/// 案件1件に対する、ある社員1人分のアサイン情報（稼働期間つき）。
/// </summary>
public class ProjectAssignment
{
    public int Id { get; set; }

    // アサイン先の案件。
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    // アサインされた社員（メンバー）。
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    // このアサインにおける稼働開始日・終了予定日。案件全体の期間(Project.StartDate/EndDate)とは別に、
    // メンバーごとに実際の参加期間をずらして持てるようにしている（ユーザー指示により決定。
    // 例: 案件全体は4月〜12月だが、このメンバーは6月からの途中参加、等）。
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    // 登録日時。UTCで統一して記録する（他のモデルと同じ方針）。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
