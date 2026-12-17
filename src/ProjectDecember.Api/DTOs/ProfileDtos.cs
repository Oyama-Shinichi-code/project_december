using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ProjectDecember.Api.Converters;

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

    [MaxLength(100, ErrorMessage = "資格名は100文字以内で入力してください")]
    public string Name { get; set; } = string.Empty;
}

/// <summary>1件の作業経歴（表示・更新共通）。</summary>
public class ProfileWorkHistoryItem
{
    public DateOnly? PeriodFrom { get; set; }
    public DateOnly? PeriodTo { get; set; }

    [MaxLength(100, ErrorMessage = "工程は100文字以内で入力してください")]
    public string? Process { get; set; }

    [MaxLength(100, ErrorMessage = "役割は100文字以内で入力してください")]
    public string? Role { get; set; }

    [MaxLength(200, ErrorMessage = "H/W・OS・DBは200文字以内で入力してください")]
    public string? HardwareOsDb { get; set; }

    [MaxLength(200, ErrorMessage = "使用言語・ツール等は200文字以内で入力してください")]
    public string? LanguagesAndTools { get; set; }
}

/// <summary>1件の学歴（表示・更新共通）。</summary>
public class ProfileEducationItem
{
    public DateOnly? OccurredOn { get; set; }

    [MaxLength(100, ErrorMessage = "学校名は100文字以内で入力してください")]
    public string SchoolName { get; set; } = string.Empty;

    [MaxLength(100, ErrorMessage = "学部・学科は100文字以内で入力してください")]
    public string? Department { get; set; }

    [MaxLength(20, ErrorMessage = "区分は20文字以内で入力してください")]
    public string EventType { get; set; } = string.Empty;
}

/// <summary>1件の職歴（表示・更新共通）。</summary>
public class ProfileEmploymentItem
{
    public DateOnly? OccurredOn { get; set; }

    [MaxLength(100, ErrorMessage = "会社名は100文字以内で入力してください")]
    public string CompanyName { get; set; } = string.Empty;

    [MaxLength(20, ErrorMessage = "区分は20文字以内で入力してください")]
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

/// <summary>
/// プロフィール更新APIのリクエストボディ。全項目を毎回まとめて送信して丸ごと上書きする。
/// 各項目に付けた[MaxLength]・[StringLength]は、Models/Profile.cs側の同名プロパティの上限と
/// 揃えている（2026-12-17追加。ここに属性が無いと、[ApiController]による自動バリデーションが
/// 働かず、長すぎる入力がそのままDBまで届いて原因不明のエラーになっていたため）。
/// エラーメッセージは日本語の項目名で返すようにしている（ProfileController参照不要、
/// ErrorMessage自体をここで日本語化しているため、画面側でそのまま表示できる）。
/// </summary>
public class ProfileUpdateRequest
{
    [MaxLength(50, ErrorMessage = "フリガナは50文字以内で入力してください")]
    public string? FuriganaName { get; set; }

    [MaxLength(50, ErrorMessage = "氏名は50文字以内で入力してください")]
    public string? FullName { get; set; }

    [MaxLength(200, ErrorMessage = "メールアドレスは200文字以内で入力してください")]
    public string? Email { get; set; }

    [MaxLength(20, ErrorMessage = "性別は20文字以内で入力してください")]
    public string? Gender { get; set; }

    public DateOnly? BirthDate { get; set; }

    [MaxLength(200, ErrorMessage = "現住所は200文字以内で入力してください")]
    public string? Address { get; set; }

    [MaxLength(50, ErrorMessage = "最寄駅は50文字以内で入力してください")]
    public string? NearestStation { get; set; }

    // JsonConverterで空文字列もnullとして受け入れる（2026-12-17追加）。
    // クライアント側は未入力時にnullを送る想定だが、何らかの理由で空文字列(“”)が送られても
    // 400エラーにならずnull扱いにするための防御（詳細はConverters/NullableIntLenientConverter.cs参照）。
    [JsonConverter(typeof(NullableIntLenientConverter))]
    public int? MinutesFromNearestStation { get; set; }

    [MaxLength(200, ErrorMessage = "帰省先は200文字以内で入力してください")]
    public string? Hometown { get; set; }

    [MaxLength(100, ErrorMessage = "最終学歴は100文字以内で入力してください")]
    public string? Education { get; set; }

    [MaxLength(50, ErrorMessage = "婚姻は50文字以内で入力してください")]
    public string? MaritalStatus { get; set; }

    [JsonConverter(typeof(NullableIntLenientConverter))]
    public int? DependentsCount { get; set; }

    public bool? HasDrivingLicense { get; set; }

    [MaxLength(30, ErrorMessage = "車の所持・通勤利用は30文字以内で入力してください")]
    public string? CarOwnershipStatus { get; set; }

    [MaxLength(1000, ErrorMessage = "自己PRは1000文字以内で入力してください")]
    public string? SelfPr { get; set; }

    [MaxLength(1000, ErrorMessage = "趣味・特技などは1000文字以内で入力してください")]
    public string? HobbiesAndSkills { get; set; }

    [MaxLength(1000, ErrorMessage = "本人希望（勤務形態）は1000文字以内で入力してください")]
    public string? DesiredWorkStyle { get; set; }

    [MaxLength(1000, ErrorMessage = "本人希望（通勤時間）は1000文字以内で入力してください")]
    public string? DesiredCommuteTime { get; set; }

    [MaxLength(1000, ErrorMessage = "本人希望（業務内容）は1000文字以内で入力してください")]
    public string? DesiredWorkContent { get; set; }

    [MaxLength(1000, ErrorMessage = "本人希望（使用環境）は1000文字以内で入力してください")]
    public string? DesiredEnvironment { get; set; }

    [MaxLength(1000, ErrorMessage = "本人希望（自由記述）は1000文字以内で入力してください")]
    public string? RequestFreeText { get; set; }

    public List<ProfileSkillItem> Skills { get; set; } = new();
    public List<ProfileCertificationItem> Certifications { get; set; } = new();
    public List<ProfileWorkHistoryItem> WorkHistories { get; set; } = new();
    public List<ProfileEducationItem> Educations { get; set; } = new();
    public List<ProfileEmploymentItem> Employments { get; set; } = new();
}
