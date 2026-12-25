using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

/// <summary>
/// タスクの期限とは無関係に、ユーザーが自由な日時を指定して通知メールを送らせる
/// 「汎用リマインダー」機能のAPIエンドポイント。/api/remindersから始まる。
/// タスクの期限通知（登録時点のDueDateの当日0時に自動送信）はTasksController側で扱っており、
/// こちらは完全に独立した機能（2026-12-25、ユーザー指示により追加）。
/// </summary>
[ApiController]
[Route("api/reminders")]
public class RemindersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public RemindersController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    private static ReminderResponse ToResponse(Reminder reminder) => new()
    {
        Id = reminder.Id,
        Title = reminder.Title,
        Memo = reminder.Memo,
        NotifyAt = reminder.NotifyAt,
        IsSent = reminder.IsSent,
    };

    /// <summary>
    /// ログイン中ユーザー自身のリマインダー一覧を、通知予定日時の近い順に取得する。
    /// </summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> ListReminders()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var reminders = await _db.Reminders
            .Where(r => r.UserId == currentUser.Id)
            .OrderBy(r => r.NotifyAt)
            .ToListAsync();

        return Ok(reminders.Select(ToResponse));
    }

    /// <summary>
    /// 新しいリマインダーを作成する。所有者は常にログイン中のユーザー自身になる。
    /// </summary>
    [HttpPost]
    public async System.Threading.Tasks.Task<IActionResult> CreateReminder([FromBody] ReminderCreateRequest request)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var newReminder = new Reminder
        {
            UserId = currentUser.Id,
            Title = request.Title,
            Memo = request.Memo,
            // 画面側から送られてくる日時はブラウザのローカルタイムゾーンのため、
            // DB・バックグラウンド処理側の基準であるUTCに統一して保存する。
            NotifyAt = request.NotifyAt.ToUniversalTime(),
        };
        _db.Reminders.Add(newReminder);
        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(newReminder));
    }

    /// <summary>
    /// リマインダーを削除する（送信済み・未送信を問わず削除可能）。
    /// </summary>
    [HttpDelete("{reminderId}")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteReminder(int reminderId)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var reminder = await _db.Reminders.FindAsync(reminderId);
        if (reminder is null || reminder.UserId != currentUser.Id)
        {
            return NotFound(new { detail = "Reminder not found" });
        }

        _db.Reminders.Remove(reminder);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
