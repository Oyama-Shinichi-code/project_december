using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// 社内のお知らせ（告知）を表すテーブル。2026-12-21、ユーザー指示により追加。
// 「現在メールでいちいち送られてきているお知らせを、アプリ上でまとめて見られるようにしたい」
// という要望から生まれた機能。作成・編集・削除は管理者(Admin)のみ、閲覧はログイン中の
// 全ユーザーが行える（Controllers/AnnouncementController.cs側で権限チェックする）。
//
// BodyHtmlには、お知らせ編集画面のリッチテキストエディタ（太字・文字色・文字サイズ変更が
// できる簡易ツールバー付きのcontenteditable）で作られたHTMLを保存する。
// ユーザーが入力した生のHTMLをそのまま保存するとXSS（悪意あるスクリプトの埋め込み）の
// 危険があるため、保存前に必ずサーバー側でHtmlSanitizerライブラリによるサニタイズ
// （許可したタグ・属性だけを残し、他は取り除く処理）を行う（AnnouncementController参照）。
// 画面表示側は、サニタイズ済みであることを前提にエスケープせずそのままHTMLとして描画する。
/// <summary>
/// 社内のお知らせ1件を表すテーブル。
/// </summary>
public class Announcement
{
    // 主キー。自動採番される。
    public int Id { get; set; }

    // お知らせのタイトル。
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    // お知らせの本文（サニタイズ済みHTML）。
    [Required]
    public string BodyHtml { get; set; } = string.Empty;

    // 投稿した管理者のユーザーID。ユーザーが削除された場合、お知らせ自体は記録として残したいため、
    // AppDbContext側でON DELETE SET NULLにしている（Equipment.CurrentBorrowerと同じ考え方）。
    public int? AuthorUserId { get; set; }
    public User? Author { get; set; }

    // 投稿日時。UTCで統一して記録する。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 更新日時。編集されたことがない場合はnullのまま。
    public DateTime? UpdatedAt { get; set; }
}
