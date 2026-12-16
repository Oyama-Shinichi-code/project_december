using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// プロフィール（スキルシート）1件に対して複数登録できる「スキル」1件分を表すモデル。
// 元のExcelシートでは「環境(OS等)」「開発言語」「DB」「ツール・パッケージ等」「その他」「言語」という
// カテゴリごとに固定の項目名（Windows, C#, SQL Server...）が並び、それぞれにレベル（読み/書き/会話等）を
// つける形式だった。このアプリでは、カテゴリ内の固定項目をフロントエンド側でマスタとして用意しつつ、
// マスタに無い技術も自由入力で追加できるようにするため、Name列は文字列自由入力にしている
// （＝固定リストかどうかはフロントエンドの入力補助の話であり、DB上は全て同じ形で保存する）。
/// <summary>
/// プロフィールに紐づく1件のスキル項目（カテゴリ・名前・習熟レベル）。
/// </summary>
public class ProfileSkill
{
    public int Id { get; set; }

    // 所有者プロフィールへの外部キー。
    public int ProfileId { get; set; }
    public Profile Profile { get; set; } = null!;

    // カテゴリ（例: "環境", "開発言語", "DB", "ツール", "その他", "言語"）。
    [Required]
    [MaxLength(30)]
    public string Category { get; set; } = string.Empty;

    // スキル名（例: "C#", "SQL Server"）。固定マスタ項目でも自由入力項目でも同じ列に入れる。
    [Required]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    // 習熟レベル（例: "A", "B", "C", "D" や「読み/書き/会話」のような表記はフロントエンド側の表示で解釈する）。
    [MaxLength(20)]
    public string? Level { get; set; }
}
