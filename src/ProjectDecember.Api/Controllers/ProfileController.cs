using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

// === このファイルについて ===
// プロフィール（スキルシート）の取得・更新APIを提供するコントローラー。
// /api/profile から始まるエンドポイントをまとめている。
// 「自分のプロフィールを見る/編集する」機能のみをここで扱う。管理者が他人のプロフィールを
// 閲覧する機能（案件マッチング用）は将来のステップで別途追加する想定（現時点では未実装）。
/// <summary>
/// ログイン中ユーザー自身のプロフィール（スキルシート）を取得・更新するAPIエンドポイント。
/// </summary>
[ApiController]
[Route("api/profile")]
public class ProfileController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public ProfileController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    // Profileエンティティ（DBの形）をProfileResponse（API応答の形）に変換する。
    // 年齢はここで生年月日から計算する（DBには保存しない値のため）。
    // internalにしているのは、管理者が他ユーザーのプロフィールを閲覧する機能（AdminController側）
    // でも同じ変換処理を再利用するため（同じ変換ロジックを2箇所に重複させないための措置）。
    internal static ProfileResponse ToResponse(Profile profile)
    {
        return new ProfileResponse
        {
            FuriganaName = profile.FuriganaName,
            FullName = profile.FullName,
            Email = profile.Email,
            Gender = profile.Gender,
            BirthDate = profile.BirthDate,
            Age = CalculateAge(profile.BirthDate),
            Address = profile.Address,
            NearestStation = profile.NearestStation,
            MinutesFromNearestStation = profile.MinutesFromNearestStation,
            Hometown = profile.Hometown,
            Education = profile.Education,
            MaritalStatus = profile.MaritalStatus,
            DependentsCount = profile.DependentsCount,
            HasDrivingLicense = profile.HasDrivingLicense,
            CarOwnershipStatus = profile.CarOwnershipStatus,
            SelfPr = profile.SelfPr,
            HobbiesAndSkills = profile.HobbiesAndSkills,
            DesiredWorkStyle = profile.DesiredWorkStyle,
            DesiredCommuteTime = profile.DesiredCommuteTime,
            DesiredWorkContent = profile.DesiredWorkContent,
            DesiredEnvironment = profile.DesiredEnvironment,
            RequestFreeText = profile.RequestFreeText,
            UpdatedAt = profile.UpdatedAt,
            Skills = profile.Skills
                .Select(s => new ProfileSkillItem { Category = s.Category, Name = s.Name, Level = s.Level })
                .ToList(),
            Certifications = profile.Certifications
                .Select(c => new ProfileCertificationItem { AcquiredDate = c.AcquiredDate, Name = c.Name })
                .ToList(),
            WorkHistories = profile.WorkHistories
                .Select(w => new ProfileWorkHistoryItem
                {
                    PeriodFrom = w.PeriodFrom,
                    PeriodTo = w.PeriodTo,
                    Process = w.Process,
                    Role = w.Role,
                    HardwareOsDb = w.HardwareOsDb,
                    LanguagesAndTools = w.LanguagesAndTools,
                })
                .ToList(),
            Educations = profile.Educations
                .Select(e => new ProfileEducationItem { OccurredOn = e.OccurredOn, SchoolName = e.SchoolName, Department = e.Department, EventType = e.EventType })
                .ToList(),
            Employments = profile.Employments
                .Select(e => new ProfileEmploymentItem { OccurredOn = e.OccurredOn, CompanyName = e.CompanyName, EventType = e.EventType })
                .ToList(),
        };
    }

    // 生年月日から満年齢を計算する。誕生日を迎えていなければ1引く（まだ満年齢になっていないため）。
    private static int? CalculateAge(DateOnly? birthDate)
    {
        if (birthDate is null)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - birthDate.Value.Year;
        if (today < birthDate.Value.AddYears(age))
        {
            age--;
        }
        return age;
    }

    /// <summary>
    /// ログイン中ユーザー自身のプロフィールを取得する。まだ一度も保存していない場合は、
    /// 全項目が空のプロフィール（DBには保存しない一時的なオブジェクト）を返す。
    /// </summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> GetMyProfile()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var profile = await _db.Profiles
            .Include(p => p.Skills)
            .Include(p => p.Certifications)
            .Include(p => p.WorkHistories)
            .Include(p => p.Educations)
            .Include(p => p.Employments)
            .FirstOrDefaultAsync(p => p.UserId == currentUser.Id);

        // まだプロフィールを作成していないユーザーには、空のプロフィールを返す
        // （フロントエンド側で「未登録」と「登録済みだが空欄」を区別する必要がないようにするため）。
        profile ??= new Profile { UserId = currentUser.Id };

        return Ok(ToResponse(profile));
    }

    /// <summary>
    /// ログイン中ユーザー自身のプロフィールを更新する。
    /// まだレコードが無ければ新規作成し、あれば全項目を丸ごと上書きする
    /// （スキル・資格・作業経歴は一旦全削除してリクエストの内容で作り直す）。
    /// </summary>
    // 引数名を"request"にすると、ASP.NET Coreのモデルバインダーが
    // ProfileUpdateRequest.Request プロパティ（JSON上は"request"キー）と
    // 混同し、正しくバインドできなくなる（実機確認で判明）。
    // そのため引数名は"body"など、プロパティ名と衝突しない名前にする必要がある。
    [HttpPut]
    public async System.Threading.Tasks.Task<IActionResult> UpdateMyProfile([FromBody] ProfileUpdateRequest body)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var profile = await _db.Profiles
            .Include(p => p.Skills)
            .Include(p => p.Certifications)
            .Include(p => p.WorkHistories)
            .Include(p => p.Educations)
            .Include(p => p.Employments)
            .FirstOrDefaultAsync(p => p.UserId == currentUser.Id);

        if (profile is null)
        {
            profile = new Profile { UserId = currentUser.Id };
            _db.Profiles.Add(profile);
        }

        // 単一項目はそのまま上書き。
        profile.FuriganaName = body.FuriganaName;
        profile.FullName = body.FullName;
        profile.Email = body.Email;
        profile.Gender = body.Gender;
        profile.BirthDate = body.BirthDate;
        profile.Address = body.Address;
        profile.NearestStation = body.NearestStation;
        profile.MinutesFromNearestStation = body.MinutesFromNearestStation;
        profile.Hometown = body.Hometown;
        profile.Education = body.Education;
        profile.MaritalStatus = body.MaritalStatus;
        profile.DependentsCount = body.DependentsCount;
        profile.HasDrivingLicense = body.HasDrivingLicense;
        profile.CarOwnershipStatus = body.CarOwnershipStatus;
        profile.SelfPr = body.SelfPr;
        profile.HobbiesAndSkills = body.HobbiesAndSkills;
        profile.DesiredWorkStyle = body.DesiredWorkStyle;
        profile.DesiredCommuteTime = body.DesiredCommuteTime;
        profile.DesiredWorkContent = body.DesiredWorkContent;
        profile.DesiredEnvironment = body.DesiredEnvironment;
        profile.RequestFreeText = body.RequestFreeText;
        profile.UpdatedAt = DateTime.UtcNow;

        // 可変件数のスキル・資格・作業経歴は、既存分を全削除してリクエストの内容で作り直す
        // （どの行が増減・変更されたかを個別に突き合わせるより単純で、編集フォームの
        // 「まとめて保存」という使い方と相性が良いため）。
        profile.Skills.Clear();
        foreach (var item in body.Skills)
        {
            profile.Skills.Add(new ProfileSkill { Category = item.Category, Name = item.Name, Level = item.Level });
        }

        profile.Certifications.Clear();
        foreach (var item in body.Certifications)
        {
            profile.Certifications.Add(new ProfileCertification { AcquiredDate = item.AcquiredDate, Name = item.Name });
        }

        profile.WorkHistories.Clear();
        foreach (var item in body.WorkHistories)
        {
            profile.WorkHistories.Add(new ProfileWorkHistory
            {
                PeriodFrom = item.PeriodFrom,
                PeriodTo = item.PeriodTo,
                Process = item.Process,
                Role = item.Role,
                HardwareOsDb = item.HardwareOsDb,
                LanguagesAndTools = item.LanguagesAndTools,
            });
        }

        profile.Educations.Clear();
        foreach (var item in body.Educations)
        {
            profile.Educations.Add(new ProfileEducation { OccurredOn = item.OccurredOn, SchoolName = item.SchoolName, Department = item.Department, EventType = item.EventType });
        }

        profile.Employments.Clear();
        foreach (var item in body.Employments)
        {
            profile.Employments.Add(new ProfileEmployment { OccurredOn = item.OccurredOn, CompanyName = item.CompanyName, EventType = item.EventType });
        }

        await _db.SaveChangesAsync();

        return Ok(ToResponse(profile));
    }

    /// <summary>
    /// ログイン中ユーザー自身のプロフィールを、案件提案先企業に送るためのExcelファイル(.xlsx)として
    /// ダウンロードする。本人希望記入欄などの自社向け参考情報は含めない
    /// （詳細はProfileExcelExporterのコメント参照）。
    /// </summary>
    [HttpGet("export/excel")]
    public async System.Threading.Tasks.Task<IActionResult> ExportMyProfileExcel()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var profile = await _db.Profiles
            .Include(p => p.Skills)
            .Include(p => p.Certifications)
            .Include(p => p.WorkHistories)
            .Include(p => p.Educations)
            .Include(p => p.Employments)
            .FirstOrDefaultAsync(p => p.UserId == currentUser.Id);

        profile ??= new Profile { UserId = currentUser.Id };

        var fileBytes = ProfileExcelExporter.Export(profile);
        var fileName = BuildExcelFileName(profile.FullName);
        return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    // ダウンロードファイル名を組み立てる（氏名未登録の場合は"profile"のみとする）。
    // internalにしているのはAdminController側でも同じ命名規則を使うため。
    internal static string BuildExcelFileName(string? fullName)
    {
        var namePart = string.IsNullOrWhiteSpace(fullName) ? "profile" : fullName;
        return $"スキルシート_{namePart}.xlsx";
    }
}
