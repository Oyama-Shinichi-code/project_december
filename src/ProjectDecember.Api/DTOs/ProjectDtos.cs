using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.DTOs;

// === このファイルについて ===
// 案件管理機能（Controllers/ProjectController.cs）がHTTPでやり取りするデータの形をまとめたファイル。
// 2026-12-21、ユーザー指示により案件管理・社員マッチング機能を追加した際に新規作成。
// EquipmentDtos.csと同じ考え方で、新規登録用(ProjectCreateRequest)・部分更新用(ProjectUpdateRequest)・
// レスポンス用(ProjectResponse)を分けている。

/// <summary>案件に必要なスキル1件分の入出力共通の形（登録・更新・レスポンスいずれでも使う）。</summary>
public class ProjectRequiredSkillDto
{
    [Required]
    [MinLength(1)]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    // 必要な習熟レベル（A/B/C/Dのいずれか、またはレベル不問ならnull）。
    [MaxLength(20)]
    public string? RequiredLevel { get; set; }
}

/// <summary>案件の新規登録時に受け取るデータの形（管理者のみ実行可）。</summary>
public class ProjectCreateRequest
{
    [Required]
    [MinLength(1)]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ClientName { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ProjectStatus? Status { get; set; }

    // 必要スキルの一覧。未指定ならスキル無しの案件として登録する。
    public List<ProjectRequiredSkillDto>? RequiredSkills { get; set; }
}

/// <summary>
/// 案件の編集時に受け取るデータの形（管理者のみ実行可）。
/// EquipmentUpdateRequestと同じ考え方で、「変更したい項目だけ」を送ってもらう部分更新を想定している。
/// ただしRequiredSkillsは「送られてきたら全件まるごと入れ替える」方式にする（個別追加・削除のAPIを
/// 増やすより、案件編集フォームでスキル一覧をまとめて保存する運用の方がシンプルなため）。
/// </summary>
public class ProjectUpdateRequest
{
    [MinLength(1)]
    [MaxLength(100)]
    public string? Name { get; set; }

    [MaxLength(100)]
    public string? ClientName { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ProjectStatus? Status { get; set; }

    // nullなら変更しない。空リスト[]を送れば「必要スキルを全て削除する」ことを表す
    // （Controllers/ProjectController.cs側でJSONのキー有無を見て判定する）。
    public List<ProjectRequiredSkillDto>? RequiredSkills { get; set; }
}

/// <summary>案件情報をレスポンスとして返す際の形。</summary>
public class ProjectResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ClientName { get; set; }
    public string? Description { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ProjectStatus Status { get; set; }

    public List<ProjectRequiredSkillDto> RequiredSkills { get; set; } = new();

    // この案件にアサインされているメンバー一覧。2026-12-21、ユーザー指示により
    // 「案件への社員アサイン」機能を追加した際に追加。
    public List<ProjectAssignmentResponse> Assignments { get; set; } = new();

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// 案件へメンバーをアサインする際に受け取るデータの形（管理者のみ実行可）。
/// メンバー一覧（/admin/users）からユーザーIdを選んでもらう想定。
/// </summary>
public class ProjectAssignmentCreateRequest
{
    [Required]
    public int UserId { get; set; }

    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

/// <summary>
/// アサイン情報の編集時に受け取るデータの形（稼働期間のみ変更可。管理者のみ実行可）。
/// どのメンバーかという点(UserId)は変更対象にしない（割り当て先を変えたい場合は
/// 一度削除して新しいメンバーで登録し直す運用にする。入れ替えAPIを増やさずシンプルにするため）。
/// </summary>
public class ProjectAssignmentUpdateRequest
{
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

/// <summary>
/// アサイン情報をレスポンスとして返す際の形。
/// UsernameもあわせてProjectResponse側に持たせることで、フロント側が一覧表示のたびに
/// ユーザー名を別途問い合わせる必要が無いようにしている（EquipmentResponse.CurrentBorrowerUsernameと同じ考え方）。
/// </summary>
public class ProjectAssignmentResponse
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

/// <summary>
/// 社員1人分のマッチング度（案件の必要スキルに対する充足度）を返す際の形。
/// 2026-12-23、ユーザー指示によりマッチング度算出機能を追加した際に新設
/// （算出ロジック本体はServices/ProjectMatchCalculator.cs参照）。
/// </summary>
public class ProjectMatchResponse
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;

    // マッチング度（0〜100の整数、%）。案件に必要スキルが1件も無い場合は常に100。
    public int MatchPercentage { get; set; }
}
