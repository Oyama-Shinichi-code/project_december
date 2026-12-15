using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ProjectDecember.Api.DTOs;

/// <summary>タスク新規作成時に受け取るデータの形。</summary>
public class TaskCreateRequest
{
    // タイトルは必須。空文字での作成を防ぐため Required + MinLength(1)。
    [Required]
    [MinLength(1)]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateOnly? DueDate { get; set; }
}

/// <summary>
/// タスク編集時に受け取るデータの形。
/// すべての項目を任意（null許容）にしており、「変更したい項目だけ」を
/// 送ってもらう部分更新（PATCH）を想定している。
///
/// 「フィールド自体が送られてこなかった（変更しない）」と「nullを明示的に送った（クリアする）」
/// を区別するため、JsonIgnoreCondition は使わず、代わりに各プロパティの未設定を
/// JsonElement経由ではなく「送られてきたJSONのキー一覧」をコントローラー側で見て判定する。
/// 具体的には、System.Text.Json の JsonDocument を使い、リクエストボディを一度生のJSONとして
/// 受け取ってからキーの有無をチェックする（Controllers/TasksController.cs 参照）。
/// </summary>
public class TaskUpdateRequest
{
    [MinLength(1)]
    [MaxLength(200)]
    public string? Title { get; set; }

    public string? Description { get; set; }

    public DateOnly? DueDate { get; set; }

    public bool? IsDone { get; set; }
}

/// <summary>タスク情報をレスポンスとして返す際の形。</summary>
public class TaskResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    [JsonConverter(typeof(DateOnlyJsonConverter))]
    public DateOnly? DueDate { get; set; }

    public bool IsDone { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
