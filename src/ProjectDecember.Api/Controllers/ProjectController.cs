using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

// === このファイルについて ===
// 案件管理機能のAPIエンドポイントを定義するコントローラー。2026-12-21、ユーザー指示により
// 「案件管理・社員マッチングシステム」の第一段階（案件情報の登録・編集、必要スキルの設定）として追加。
// 閲覧・追加・編集・削除のすべてを管理者のみに限定する（ペースト頂いた要件で「触れるのは管理者だけ」と
// 指定されたため、EquipmentControllerと異なり閲覧も一般ユーザーには開放しない）。
/// <summary>
/// 案件（一覧・登録・編集・削除）のAPIエンドポイントを定義するコントローラー。すべて管理者のみ操作可。
/// </summary>
[ApiController]
[Route("api/projects")]
public class ProjectController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public ProjectController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    private static ProjectResponse ToResponse(Project project) => new()
    {
        Id = project.Id,
        Name = project.Name,
        ClientName = project.ClientName,
        Description = project.Description,
        StartDate = project.StartDate,
        EndDate = project.EndDate,
        Status = project.Status,
        RequiredSkills = project.RequiredSkills
            .Select(s => new ProjectRequiredSkillDto { Name = s.Name, RequiredLevel = s.RequiredLevel })
            .ToList(),
        Assignments = project.Assignments
            .Select(a => new ProjectAssignmentResponse
            {
                Id = a.Id,
                UserId = a.UserId,
                Username = a.User.Username,
                StartDate = a.StartDate,
                EndDate = a.EndDate,
            })
            .ToList(),
        CreatedAt = project.CreatedAt,
        UpdatedAt = project.UpdatedAt,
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

    /// <summary>案件を新規登録する（管理者のみ）。</summary>
    [HttpPost]
    public async System.Threading.Tasks.Task<IActionResult> CreateProject([FromBody] ProjectCreateRequest request)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var project = new Project
        {
            Name = request.Name,
            ClientName = request.ClientName,
            Description = request.Description,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Status = request.Status ?? ProjectStatus.Recruiting,
        };

        if (request.RequiredSkills is not null)
        {
            project.RequiredSkills = request.RequiredSkills
                .Select(s => new ProjectRequiredSkill { Name = s.Name, RequiredLevel = s.RequiredLevel })
                .ToList();
        }

        _db.Projects.Add(project);
        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(project));
    }

    /// <summary>案件の一覧を取得する（管理者のみ）。</summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> ListProjects()
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var projects = await _db.Projects
            .Include(p => p.RequiredSkills)
            .Include(p => p.Assignments).ThenInclude(a => a.User)
            .OrderByDescending(p => p.Id)
            .ToListAsync();

        return Ok(projects.Select(ToResponse));
    }

    /// <summary>案件1件の詳細を取得する（管理者のみ）。</summary>
    [HttpGet("{projectId}")]
    public async System.Threading.Tasks.Task<IActionResult> GetProject(int projectId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var project = await _db.Projects
            .Include(p => p.RequiredSkills)
            .Include(p => p.Assignments).ThenInclude(a => a.User)
            .FirstOrDefaultAsync(p => p.Id == projectId);
        if (project is null)
        {
            return NotFound(new { detail = "Project not found" });
        }

        return Ok(ToResponse(project));
    }

    /// <summary>案件情報を部分更新する（管理者のみ）。</summary>
    [HttpPatch("{projectId}")]
    public async System.Threading.Tasks.Task<IActionResult> UpdateProject(int projectId, [FromBody] ProjectUpdateRequest request)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var project = await _db.Projects
            .Include(p => p.RequiredSkills)
            .Include(p => p.Assignments).ThenInclude(a => a.User)
            .FirstOrDefaultAsync(p => p.Id == projectId);
        if (project is null)
        {
            return NotFound(new { detail = "Project not found" });
        }

        if (request.Name is not null)
        {
            project.Name = request.Name;
        }
        if (request.ClientName is not null)
        {
            project.ClientName = request.ClientName;
        }
        if (request.Description is not null)
        {
            project.Description = request.Description;
        }
        if (request.StartDate is not null)
        {
            project.StartDate = request.StartDate;
        }
        if (request.EndDate is not null)
        {
            project.EndDate = request.EndDate;
        }
        if (request.Status is not null)
        {
            project.Status = request.Status.Value;
        }

        // RequiredSkillsが送られてきた場合のみ、既存の必要スキルを全件削除して送られてきた内容で
        // 丸ごと入れ替える（DTOのコメント参照。個別の追加・削除APIを増やさず、編集フォーム側で
        // 一覧をまとめて保存する運用にするため）。
        if (request.RequiredSkills is not null)
        {
            _db.ProjectRequiredSkills.RemoveRange(project.RequiredSkills);
            project.RequiredSkills = request.RequiredSkills
                .Select(s => new ProjectRequiredSkill { Name = s.Name, RequiredLevel = s.RequiredLevel })
                .ToList();
        }

        project.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(ToResponse(project));
    }

    /// <summary>案件を削除する（管理者のみ）。</summary>
    [HttpDelete("{projectId}")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteProject(int projectId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var project = await _db.Projects.FindAsync(projectId);
        if (project is null)
        {
            return NotFound(new { detail = "Project not found" });
        }

        _db.Projects.Remove(project);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>
    /// 案件にメンバーをアサインする（管理者のみ）。2026-12-21、ユーザー指示により
    /// 「案件への社員アサイン」機能として追加。メンバー一覧（/admin/users）からユーザーを選ぶ想定。
    /// 同じメンバーを同じ案件に複数回アサインすること（稼働期間違いで複数回参加する等）も許可する
    /// （Models/ProjectAssignment.csのコメント参照。一意制約を設けていない）。
    /// </summary>
    [HttpPost("{projectId}/assignments")]
    public async System.Threading.Tasks.Task<IActionResult> CreateAssignment(int projectId, [FromBody] ProjectAssignmentCreateRequest request)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var project = await _db.Projects
            .Include(p => p.RequiredSkills)
            .Include(p => p.Assignments).ThenInclude(a => a.User)
            .FirstOrDefaultAsync(p => p.Id == projectId);
        if (project is null)
        {
            return NotFound(new { detail = "Project not found" });
        }

        var targetUser = await _db.Users.FindAsync(request.UserId);
        if (targetUser is null)
        {
            return NotFound(new { detail = "User not found" });
        }

        var assignment = new ProjectAssignment
        {
            ProjectId = projectId,
            UserId = targetUser.Id,
            User = targetUser,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
        };
        project.Assignments.Add(assignment);
        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(project));
    }

    /// <summary>アサインの稼働期間を編集する（管理者のみ）。</summary>
    [HttpPatch("{projectId}/assignments/{assignmentId}")]
    public async System.Threading.Tasks.Task<IActionResult> UpdateAssignment(int projectId, int assignmentId, [FromBody] ProjectAssignmentUpdateRequest request)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var assignment = await _db.ProjectAssignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId && a.ProjectId == projectId);
        if (assignment is null)
        {
            return NotFound(new { detail = "Assignment not found" });
        }

        if (request.StartDate is not null)
        {
            assignment.StartDate = request.StartDate;
        }
        if (request.EndDate is not null)
        {
            assignment.EndDate = request.EndDate;
        }

        await _db.SaveChangesAsync();

        var project = await _db.Projects
            .Include(p => p.RequiredSkills)
            .Include(p => p.Assignments).ThenInclude(a => a.User)
            .FirstAsync(p => p.Id == projectId);
        return Ok(ToResponse(project));
    }

    /// <summary>アサインを解除する（管理者のみ）。</summary>
    [HttpDelete("{projectId}/assignments/{assignmentId}")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteAssignment(int projectId, int assignmentId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var assignment = await _db.ProjectAssignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId && a.ProjectId == projectId);
        if (assignment is null)
        {
            return NotFound(new { detail = "Assignment not found" });
        }

        _db.ProjectAssignments.Remove(assignment);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>
    /// 案件の必要スキルに対する、全社員それぞれのマッチング度一覧を取得する（管理者のみ）。
    /// 2026-12-23、ユーザー指示により「案件管理のマッチング度を出したい」という要望を受けて追加。
    /// 算出ロジック本体はServices/ProjectMatchCalculator.csに分離し、このメソッドでは
    /// 全ユーザー分のProfile.Skillsを読み込んで1人ずつ計算を呼び出すだけにしている。
    /// マッチング度が高い順に並べ替えて返す（管理者がアサイン候補を探しやすくするため）。
    /// </summary>
    [HttpGet("{projectId}/matches")]
    public async System.Threading.Tasks.Task<IActionResult> GetProjectMatches(int projectId)
    {
        var (_, error) = await EnsureAdminAsync();
        if (error is not null)
        {
            return error;
        }

        var project = await _db.Projects
            .Include(p => p.RequiredSkills)
            .FirstOrDefaultAsync(p => p.Id == projectId);
        if (project is null)
        {
            return NotFound(new { detail = "Project not found" });
        }

        // プロフィール未登録のユーザーも「保有スキル0件」として計算対象に含める
        // （Profileを持たない新規ユーザーがマッチング一覧から漏れて見えなくなるのを防ぐため）。
        var usersWithProfiles = await _db.Users
            .Select(u => new
            {
                u.Id,
                u.Username,
                Skills = u.Profile != null ? u.Profile.Skills : new List<ProfileSkill>(),
            })
            .ToListAsync();

        var matches = usersWithProfiles
            .Select(u => new ProjectMatchResponse
            {
                UserId = u.Id,
                Username = u.Username,
                MatchPercentage = ProjectMatchCalculator.CalculateMatchPercentage(project.RequiredSkills, u.Skills),
            })
            .OrderByDescending(m => m.MatchPercentage)
            .ToList();

        return Ok(matches);
    }
}
