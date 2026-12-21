using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

// === このファイルについて ===
// 社内設備・備品管理機能のAPIエンドポイントを定義するコントローラー。2026-12-17、ユーザー指示により追加。
// 備品は「共用設備（冷蔵庫・電子レンジ等、IsRentable=false）」と「個人貸与備品（サブモニター・
// 袖机・パソコン等、IsRentable=true）」の2種類に分けて登録する。
// 権限は3段階: 「閲覧」はログイン中の全ユーザー、「追加・編集・削除」は管理者のみ、
// 「借りる/返却する」はログイン中のユーザー自身が自分の分だけ操作できる。
/// <summary>
/// 社内設備・備品（一覧・追加・編集・削除・貸出/返却）のAPIエンドポイントを定義するコントローラー。
/// </summary>
[ApiController]
[Route("api/equipment")]
public class EquipmentController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public EquipmentController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    private static EquipmentResponse ToResponse(Equipment equipment) => new()
    {
        Id = equipment.Id,
        Name = equipment.Name,
        IsRentable = equipment.IsRentable,
        Status = equipment.Status,
        Location = equipment.Location,
        CurrentBorrowerId = equipment.CurrentBorrowerId,
        CurrentBorrowerUsername = equipment.CurrentBorrower?.Username,
        CreatedAt = equipment.CreatedAt,
    };

    /// <summary>
    /// ログイン中のユーザーを取得し、管理者でなければ適切なエラーをActionResultとして返す
    /// （AdminController.EnsureAdminAsyncと同じ考え方）。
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

    /// <summary>備品を新規登録する（管理者のみ）。</summary>
    [HttpPost]
    public async System.Threading.Tasks.Task<IActionResult> CreateEquipment([FromBody] EquipmentCreateRequest request)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        // 状態が明示的に指定されなかった場合のデフォルトは、共用設備か個人貸与備品かで変える
        // （2026-12-17、ユーザー指示により追加）。
        //   - 共用設備(IsRentable=false): 登録した時点で既にみんなが使っている状態のため「使用中」。
        //   - 個人貸与備品(IsRentable=true): まだ誰も借りていない状態のため「未使用」。
        var defaultStatus = request.IsRentable ? EquipmentStatus.Unused : EquipmentStatus.InUse;

        var equipment = new Equipment
        {
            Name = request.Name,
            IsRentable = request.IsRentable,
            Status = request.Status ?? defaultStatus,
            Location = request.Location,
        };
        _db.Equipments.Add(equipment);
        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(equipment));
    }

    /// <summary>
    /// 備品の一覧を取得する（ログイン中の全ユーザーが閲覧可能）。
    /// 共用設備・個人貸与備品の区別はIsRentableで返すので、フロント側で2グループに分けて表示する。
    /// </summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> ListEquipment()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var equipments = await _db.Equipments
            .Include(e => e.CurrentBorrower)
            .OrderBy(e => e.Id)
            .ToListAsync();

        return Ok(equipments.Select(ToResponse));
    }

    /// <summary>備品情報を部分更新する（管理者のみ）。</summary>
    [HttpPatch("{equipmentId}")]
    public async System.Threading.Tasks.Task<IActionResult> UpdateEquipment(int equipmentId, [FromBody] EquipmentUpdateRequest request)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var equipment = await _db.Equipments
            .Include(e => e.CurrentBorrower)
            .FirstOrDefaultAsync(e => e.Id == equipmentId);
        if (equipment is null)
        {
            return NotFound(new { detail = "Equipment not found" });
        }

        if (request.Name is not null)
        {
            equipment.Name = request.Name;
        }
        if (request.IsRentable is not null)
        {
            equipment.IsRentable = request.IsRentable.Value;
            // 共用設備に変更した場合、借りている人がいたら解消しておく
            // （共用設備は「誰かが占有する」概念自体が無いため）。
            if (!equipment.IsRentable)
            {
                equipment.CurrentBorrowerId = null;
                equipment.CurrentBorrower = null;
            }
        }
        if (request.Location is not null)
        {
            equipment.Location = request.Location;
        }
        if (request.Status is not null)
        {
            equipment.Status = request.Status.Value;
        }

        await _db.SaveChangesAsync();

        return Ok(ToResponse(equipment));
    }

    /// <summary>備品を削除する（管理者のみ）。</summary>
    [HttpDelete("{equipmentId}")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteEquipment(int equipmentId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var equipment = await _db.Equipments.FindAsync(equipmentId);
        if (equipment is null)
        {
            return NotFound(new { detail = "Equipment not found" });
        }

        _db.Equipments.Remove(equipment);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>
    /// ログイン中のユーザー自身が備品を借りる（個人貸与備品のみ）。
    /// すでに誰かが借りている場合、共用設備（IsRentable=false）の場合はエラーになる。
    /// </summary>
    [HttpPost("{equipmentId}/borrow")]
    public async System.Threading.Tasks.Task<IActionResult> BorrowEquipment(int equipmentId)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var equipment = await _db.Equipments
            .Include(e => e.CurrentBorrower)
            .FirstOrDefaultAsync(e => e.Id == equipmentId);
        if (equipment is null)
        {
            return NotFound(new { detail = "Equipment not found" });
        }

        if (!equipment.IsRentable)
        {
            return UnprocessableEntity(new { detail = "This equipment is shared and cannot be borrowed" });
        }
        if (equipment.CurrentBorrowerId is not null)
        {
            return UnprocessableEntity(new { detail = "Equipment is already borrowed" });
        }

        equipment.CurrentBorrowerId = currentUser.Id;
        equipment.CurrentBorrower = currentUser;
        // 借りた時点で「使用中」に自動的に切り替える（2026-12-17、ユーザー指示により追加。
        // 借りる前の状態が「未使用」等であっても、借りられた以上は実際に使われている状態になるため）。
        equipment.Status = EquipmentStatus.InUse;
        await _db.SaveChangesAsync();

        return Ok(ToResponse(equipment));
    }

    /// <summary>
    /// ログイン中のユーザー自身が、自分が借りている備品を返却する。
    /// 自分以外が借りている備品は返却できない（他人の貸出を勝手に解除できないようにするため）。
    /// </summary>
    [HttpPost("{equipmentId}/return")]
    public async System.Threading.Tasks.Task<IActionResult> ReturnEquipment(int equipmentId)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var equipment = await _db.Equipments.FirstOrDefaultAsync(e => e.Id == equipmentId);
        if (equipment is null)
        {
            return NotFound(new { detail = "Equipment not found" });
        }

        if (equipment.CurrentBorrowerId != currentUser.Id)
        {
            return UnprocessableEntity(new { detail = "You are not the current borrower of this equipment" });
        }

        equipment.CurrentBorrowerId = null;
        equipment.CurrentBorrower = null;
        await _db.SaveChangesAsync();

        return Ok(ToResponse(equipment));
    }
}
