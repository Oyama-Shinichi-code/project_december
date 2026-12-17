using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// プロフィール（スキルシート）1件に対して複数登録できる「作業経歴（案件実績）」1件分を表すモデル。
// 元のExcelシートの「期間／作業工程・役割／H・W・OS・DB／使用言語,ツール,等々」の表の1行に相当する。
// 案件数は人によって大きく異なるため、自由に追加・削除できるよう別テーブルにしている。
/// <summary>
/// プロフィールに紐づく1件の作業経歴（期間・工程・役割・使用環境/技術）。
/// </summary>
public class ProfileWorkHistory
{
    public int Id { get; set; }

    // 所有者プロフィールへの外部キー。
    public int ProfileId { get; set; }
    public Profile Profile { get; set; } = null!;

    // 従事期間（開始・終了）。在職中など終了日が無いケースもあるためNullable。
    public DateOnly? PeriodFrom { get; set; }
    public DateOnly? PeriodTo { get; set; }

    // 担当工程（例: "1：要件定義・調査分析", "3：詳細設計" のように元シートの凡例に対応する文字列をカンマ区切り等で保存）。
    [MaxLength(100)]
    public string? Process { get; set; }

    // 役割（元シートの【役割】欄に相当。PM/PL/メンバー等の記述を想定）。
    [MaxLength(100)]
    public string? Role { get; set; }

    // 使用したH/W・OS・DB。
    [MaxLength(200)]
    public string? HardwareOsDb { get; set; }

    // 使用した言語・ツール等。
    [MaxLength(200)]
    public string? LanguagesAndTools { get; set; }
}
