using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

/// <summary>
/// 管理者(UserRole.Admin)専用のAPIをまとめたコントローラー。
/// 全エンドポイントで「ログイン済みか」「ログイン中のユーザーが管理者か」の2段階を
/// EnsureAdminAsyncで共通チェックしてから処理する（CurrentUserAccessorと同じ考え方の延長）。
/// 将来的にメンバーのプロフィール閲覧・案件マッチング機能などもここに追加していく想定。
/// </summary>
[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public AdminController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    /// <summary>
    /// ログイン中のユーザーを取得し、管理者でなければ適切なエラーをActionResultとして返す。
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
            // 401(未認証)ではなく403(権限不足)。ログインはできているが権限が足りないケース。
            return (null, StatusCode(403, new { detail = "Admin role required" }));
        }

        return (user, null);
    }

    /// <summary>全ユーザーの一覧を返す（管理者のみ）。メンバーのプロフィール閲覧機能は次Step以降で拡張予定。</summary>
    [HttpGet("users")]
    public async System.Threading.Tasks.Task<IActionResult> ListUsers()
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var users = await _db.Users
            .OrderBy(u => u.Id)
            .Select(u => new AdminUserListItem
            {
                Id = u.Id,
                Username = u.Username,
                Role = u.Role,
                CreatedAt = u.CreatedAt,
            })
            .ToListAsync();

        return Ok(users);
    }

    /// <summary>指定したユーザーを管理者(Admin)に昇格させる（管理者のみ実行可）。</summary>
    [HttpPost("users/{userId:int}/promote")]
    public async System.Threading.Tasks.Task<IActionResult> PromoteToAdmin(int userId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var target = await _db.Users.FindAsync(userId);
        if (target is null)
        {
            return NotFound(new { detail = "User not found" });
        }

        target.Role = UserRole.Admin;
        await _db.SaveChangesAsync();

        return Ok(new AdminUserListItem
        {
            Id = target.Id,
            Username = target.Username,
            Role = target.Role,
            CreatedAt = target.CreatedAt,
        });
    }

    /// <summary>
    /// 指定したユーザーを一般メンバー(Member)に降格させる（管理者のみ実行可）。
    /// 固定の初期管理者(master_admin)は降格できない（管理者が常に1人以上存在する状態を保証するため）。
    /// </summary>
    [HttpPost("users/{userId:int}/demote")]
    public async System.Threading.Tasks.Task<IActionResult> DemoteToMember(int userId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var target = await _db.Users.FindAsync(userId);
        if (target is null)
        {
            return NotFound(new { detail = "User not found" });
        }

        if (target.Username == Models.User.InitialAdminUsername)
        {
            return StatusCode(403, new { detail = "Initial admin account cannot be demoted" });
        }

        target.Role = UserRole.Member;
        await _db.SaveChangesAsync();

        return Ok(new AdminUserListItem
        {
            Id = target.Id,
            Username = target.Username,
            Role = target.Role,
            CreatedAt = target.CreatedAt,
        });
    }

    /// <summary>
    /// 指定したユーザーのプロフィール（スキルシート）を閲覧する（管理者のみ、読み取り専用）。
    /// メンバー一覧画面（/admin/users）でユーザー名をクリックしたときに使う想定。
    /// 更新用のAPIは用意していない（管理者が他人のプロフィールを編集することは想定していないため）。
    /// ProfileController.ToResponse と同じ変換処理を再利用し、応答の形はProfileController.GetMyProfileと揃えている。
    /// </summary>
    [HttpGet("users/{userId:int}/profile")]
    public async System.Threading.Tasks.Task<IActionResult> GetUserProfile(int userId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var target = await _db.Users.FindAsync(userId);
        if (target is null)
        {
            return NotFound(new { detail = "User not found" });
        }

        var profile = await _db.Profiles
            .Include(p => p.Skills)
            .Include(p => p.Certifications)
            .Include(p => p.WorkHistories)
            .Include(p => p.Educations)
            .Include(p => p.Employments)
            .FirstOrDefaultAsync(p => p.UserId == userId);

        // まだプロフィールを作成していないユーザーの場合は、空のプロフィールを返す
        // （ProfileController.GetMyProfileと同じ扱い。「未登録」と区別する必要が無いため）。
        profile ??= new Profile { UserId = userId };

        var response = ProfileController.ToResponse(profile);
        return Ok(new AdminUserProfileResponse
        {
            Username = target.Username,
            Profile = response,
        });
    }

    /// <summary>
    /// 指定したユーザーのプロフィールを、案件提案先企業に送るためのExcelファイル(.xlsx)として
    /// ダウンロードする（管理者のみ）。ProfileController.ExportMyProfileExcelと同じ変換処理
    /// （ProfileExcelExporter）を使い、対象ユーザーが異なるだけで出力内容の方針は同じ。
    /// </summary>
    [HttpGet("users/{userId:int}/profile/export/excel")]
    public async System.Threading.Tasks.Task<IActionResult> ExportUserProfileExcel(int userId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var target = await _db.Users.FindAsync(userId);
        if (target is null)
        {
            return NotFound(new { detail = "User not found" });
        }

        var profile = await _db.Profiles
            .Include(p => p.Skills)
            .Include(p => p.Certifications)
            .Include(p => p.WorkHistories)
            .Include(p => p.Educations)
            .Include(p => p.Employments)
            .FirstOrDefaultAsync(p => p.UserId == userId);

        profile ??= new Profile { UserId = userId };

        var fileBytes = ProfileExcelExporter.Export(profile);
        var fileName = ProfileController.BuildExcelFileName(profile.FullName);
        return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }
}
