using Ganss.Xss;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

// === このファイルについて ===
// 社内お知らせ管理機能のAPIエンドポイントを定義するコントローラー。2026-12-21、ユーザー指示により追加。
// 「現在メールでいちいち送られてきているお知らせを、アプリ上でまとめて見られるようにしたい」
// という要望から生まれた機能。権限は2段階: 「閲覧」はログイン中の全ユーザー、
// 「投稿・編集・削除」は管理者(Admin)のみ（EquipmentControllerと同じ権限設計）。
//
// お知らせの本文はリッチテキスト（太字・文字色・文字サイズ変更・リンク挿入ができる簡易ツールバー付きの
// contenteditable）で作られたHTMLをそのまま受け取る。ブラウザのcontenteditableが生成するHTMLには
// <script>タグやonerror等のイベント属性は通常含まれないが、コピー＆ペーストで外部サイトの
// HTMLが混入する可能性があるため、保存前に必ずHtmlSanitizer（Ganss.Xssライブラリ）で
// 許可したタグ・属性だけを残すサニタイズ処理を行う（XSS = 悪意あるスクリプトを他人のブラウザで
// 実行させる攻撃、への対策。投稿者が管理者のみとはいえ、多層防御として行っておく）。
/// <summary>
/// 社内お知らせ（一覧・投稿・編集・削除）のAPIエンドポイントを定義するコントローラー。
/// </summary>
[ApiController]
[Route("api/announcements")]
public class AnnouncementController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    // HtmlSanitizerは内部に許可タグ・属性のリストを持つだけで状態を変えずに使えるため、
    // リクエストのたびに新しく作らずコントローラーのコンストラクタで1回だけ組み立てて使い回す。
    private readonly HtmlSanitizer _htmlSanitizer;

    public AnnouncementController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;

        // リッチテキストエディタのツールバー（太字・文字色・文字サイズ）が生成する範囲だけを
        // 許可する。それ以外のタグ（<script>、<img>、<a>等）やon*イベント属性は自動的に
        // 取り除かれる（HtmlSanitizerのデフォルト動作）。
        _htmlSanitizer = new HtmlSanitizer();
        _htmlSanitizer.AllowedTags.Clear();
        _htmlSanitizer.AllowedTags.Add("b");
        _htmlSanitizer.AllowedTags.Add("strong");
        _htmlSanitizer.AllowedTags.Add("i");
        _htmlSanitizer.AllowedTags.Add("em");
        _htmlSanitizer.AllowedTags.Add("u");
        _htmlSanitizer.AllowedTags.Add("br");
        _htmlSanitizer.AllowedTags.Add("p");
        _htmlSanitizer.AllowedTags.Add("div");
        _htmlSanitizer.AllowedTags.Add("span");
        _htmlSanitizer.AllowedTags.Add("font");
        // 本文中にリンクを置けるようにする（2026-12-21、ユーザー指示により追加）。
        // href に javascript: のような危険なスキームが入っていても、HtmlSanitizerが
        // AllowedSchemes（デフォルトでhttp/https/mailto等のみ）でチェックして自動的に
        // 無害化してくれるため、タグと属性を許可するだけでよい。
        _htmlSanitizer.AllowedTags.Add("a");

        _htmlSanitizer.AllowedAttributes.Clear();
        _htmlSanitizer.AllowedAttributes.Add("style");
        _htmlSanitizer.AllowedAttributes.Add("color");
        _htmlSanitizer.AllowedAttributes.Add("size");
        _htmlSanitizer.AllowedAttributes.Add("href");

        // style属性の中身も、文字色・文字サイズ・太字・下線だけに絞る
        // （例えばposition:fixedやbackground:url(javascript:...)のような、
        // レイアウト崩しや別種の攻撃に使われうるCSSプロパティを許可しないため）。
        _htmlSanitizer.AllowedCssProperties.Clear();
        _htmlSanitizer.AllowedCssProperties.Add("color");
        _htmlSanitizer.AllowedCssProperties.Add("font-size");
        _htmlSanitizer.AllowedCssProperties.Add("font-weight");
        _htmlSanitizer.AllowedCssProperties.Add("text-decoration");
    }

    private AnnouncementResponse ToResponse(Announcement announcement) => new()
    {
        Id = announcement.Id,
        Title = announcement.Title,
        BodyHtml = announcement.BodyHtml,
        AuthorUsername = announcement.Author?.Username,
        CreatedAt = announcement.CreatedAt,
        UpdatedAt = announcement.UpdatedAt,
    };

    /// <summary>
    /// ログイン中のユーザーを取得し、管理者でなければ適切なエラーをActionResultとして返す
    /// （EquipmentController.EnsureAdminAsyncと同じ考え方）。
    /// 戻り値がnullなら呼び出し元はそのまま処理を続けてよく、非nullならそれをそのまま return する。
    /// </summary>
    private async System.Threading.Tasks.Task<(User? Admin, IActionResult? Error)> EnsureAdminAsync()
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();
        if (user is null)
        {
            return (null, Unauthorized(new { detail = "Not authenticated" }));
        }

        if (user.Role != UserRole.Admin)
        {
            return (null, StatusCode(403, new { detail = "Admin role required" }));
        }

        return (user, null);
    }

    /// <summary>
    /// お知らせの一覧を取得する（ログイン中の全ユーザーが閲覧可能）。
    /// 新しいお知らせが上に来るよう、投稿日時の降順で返す。
    /// </summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> ListAnnouncements()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var announcements = await _db.Announcements
            .Include(a => a.Author)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        return Ok(announcements.Select(ToResponse));
    }

    /// <summary>お知らせを新規投稿する（管理者のみ）。</summary>
    [HttpPost]
    public async System.Threading.Tasks.Task<IActionResult> CreateAnnouncement([FromBody] AnnouncementCreateRequest request)
    {
        var (admin, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var announcement = new Announcement
        {
            Title = request.Title,
            // 必ずサニタイズを通してから保存する（本文の安全性はここで保証する）。
            BodyHtml = _htmlSanitizer.Sanitize(request.BodyHtml),
            AuthorUserId = admin!.Id,
            Author = admin,
        };
        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(announcement));
    }

    /// <summary>お知らせを編集する（管理者のみ）。</summary>
    [HttpPut("{announcementId}")]
    public async System.Threading.Tasks.Task<IActionResult> UpdateAnnouncement(int announcementId, [FromBody] AnnouncementUpdateRequest request)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var announcement = await _db.Announcements
            .Include(a => a.Author)
            .FirstOrDefaultAsync(a => a.Id == announcementId);
        if (announcement is null)
        {
            return NotFound(new { detail = "Announcement not found" });
        }

        announcement.Title = request.Title;
        announcement.BodyHtml = _htmlSanitizer.Sanitize(request.BodyHtml);
        announcement.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(ToResponse(announcement));
    }

    /// <summary>お知らせを削除する（管理者のみ）。</summary>
    [HttpDelete("{announcementId}")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteAnnouncement(int announcementId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var announcement = await _db.Announcements.FindAsync(announcementId);
        if (announcement is null)
        {
            return NotFound(new { detail = "Announcement not found" });
        }

        _db.Announcements.Remove(announcement);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
