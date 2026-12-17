namespace ProjectDecember.Api.DTOs;

// === このファイルについて ===
// プロフィール（スキルシート）関連API（ProfileController）が使うDTOをまとめたファイル。
// スキル・資格・作業経歴は件数が可変なので、それぞれ専用のItem DTOを作り、
// ProfileResponse/ProfileUpdateRequestの中でリストとして持たせている。
// 更新は「全件まとめて上書き」方式にしている（スキル1件だけの追加・削除APIを個別に生やすと
// フロントエンド側の実装が複雑になるため。編集フォームで一括保存するUIと相性が良い）。

/// <summary>1件のスキル項目（表示・更新共通）。</summary>
public class ProfileSkillItem
{
    public string Category { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Level { get; set; }
}

/// <summary>1件の資格情報（表示・更新共通）。</summary>
public class ProfileCertificationItem
{
    public DateOnly? AcquiredDate { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>1件の作業経歴（表示・更新共通）。</summary>
public class ProfileWorkHistoryItem
{
    public DateOnly? PeriodFrom { get; set; }
    public DateOnly? PeriodTo { get; set; }
    public string? Process { get; set; }
    public string? Role { get; set; }
    public string? HardwareOsDb { get; set; }
    public string? LanguagesAndTools { get; set; }
}

/// <summary>1件の学歴（表示・更新共通）。</summary>
public class ProfileEducationItem
{
    public DateOnly? OccurredOn { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string EventType { get; set; } = string.Empty;
}

/// <summary>1件の職歴（表示・更新共通）。</summary>
public class ProfileEmploymentItem
{
    public DateOnly? OccurredOn { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
}

/// <summary>プロフィール取得APIのレスポンス全体。</summary>
public class ProfileResponse
{
    public string? FuriganaName { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Gender { get; set; }
    public DateOnly? BirthDate { get; set; }

    // 生年月日から計算した年齢。保存はせず取得時に都度算出する。
    public int? Age { get; set; }

    public string? Address { get; set; }
    public string? NearestStation { get; set; }
    public int? MinutesFromNearestStation { get; set; }
    public string? Hometown { get; set; }
    public string? Education { get; set; }
    public string? MaritalStatus { get; set; }
    public int? DependentsCount { get; set; }
    public bool? HasDrivingLicense { get; set; }
    public string? CarOwnershipStatus { get; set; }

    public string? SelfPr { get; set; }
    public string? HobbiesAndSkills { get; set; }
    public string? DesiredWorkStyle { get; set; }
    public string? DesiredCommuteTime { get; set; }
    public string? DesiredWorkContent { get; set; }
    public string? DesiredEnvironment { get; set; }
    public string? RequestFreeText { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public List<ProfileSkillItem> Skills { get; set; } = new();
    public List<ProfileCertificationItem> Certifications { get; set; } = new();
    public List<ProfileWorkHistoryItem> WorkHistories { get; set; } = new();
    public List<ProfileEducationItem> Educations { get; set; } = new();
    public List<ProfileEmploymentItem> Employments { get; set; } = new();
}

/// <summary>プロフィール更新APIのリクエストボディ。全項目を毎回まとめて送信して丸ごと上書きする。</summary>
public class ProfileUpdateRequest
{
    public string? FuriganaName { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Gender { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Address { get; set; }
    public string? NearestStation { get; set; }
    public int? MinutesFromNearestStation { get; set; }
    public string? Hometown { get; set; }
    public string? Education { get; set; }
    public string? MaritalStatus { get; set; }
    public int? DependentsCount { get; set; }
    public bool? HasDrivingLicense { get; set; }
    public string? CarOwnershipStatus { get; set; }

    public string? SelfPr { get; set; }
    public string? HobbiesAndSkills { get; set; }
    public string? DesiredWorkStyle { get; set; }
    public string? DesiredCommuteTime { get; set; }
    public string? DesiredWorkContent { get; set; }
    public string? DesiredEnvironment { get; set; }
    public string? RequestFreeText { get; set; }

    public List<ProfileSkillItem> Skills { get; set; } = new();
    public List<ProfileCertificationItem> Certifications { get; set; } = new();
    public List<ProfileWorkHistoryItem> WorkHistories { get; set; } = new();
    public List<ProfileEducationItem> Educations { get; set; } = new();
    public List<ProfileEmploymentItem> Employments { get; set; } = new();
}
