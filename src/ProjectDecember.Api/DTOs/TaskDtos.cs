using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.DTOs;

/// <summary>タスク新規作成時に受け取るデータの形。</summary>
public class TaskCreateRequest
{
    // タイトルは必須。空文字での作成を防ぐため Required + MinLength(1)。
    // 上限は「表示幅」30（全角=2, 半角=1換算で全角15文字相当。2026-12-16、ユーザー指示により
    // 単純な文字数制限（15文字固定）から変更）。表示幅での判定はDataAnnotationsだけでは
    // できないため、[MaxLength]は付けず、TasksController.CreateTask側で手動チェックする
    // （TextWidthHelper, TasksController.TitleMaxDisplayWidth参照）。
    [Required]
    [MinLength(1)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateOnly? DueDate { get; set; }

    // 所属させるカテゴリーのID。任意項目（指定しなければ未分類のタスクになる）。
    // 既存のカテゴリーを選ぶ場合はここにIDを指定する。新規カテゴリーを作りたい場合は
    // 先に POST /api/categories でカテゴリーを作成し、返ってきたIDをここに指定する。
    public int? CategoryId { get; set; }

    // 優先度（高/中/低）。指定しなければモデル側のデフォルト（Medium=「中」）になる
    // （2026-12-17、ユーザー指示により追加）。JSON上は数値ではなく"Low"/"Medium"/"High"という
    // 文字列でやり取りする（他のenum（UserRole）は数値のままのため、ここではグローバル設定ではなく
    // このプロパティ単体にJsonConverterを付けている。Program.cs参照）。
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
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
    // 上限は表示幅30（全角15文字相当。TaskCreateRequest.Titleのコメント・TextWidthHelper参照）。
    [MinLength(1)]
    public string? Title { get; set; }

    public string? Description { get; set; }

    public DateOnly? DueDate { get; set; }

    public bool? IsDone { get; set; }

    // 所属カテゴリーの変更先ID。nullを明示的に送ると「未分類に戻す」という意味になる
    // （フィールド自体が送られてこなかった場合は変更しない。TasksController参照）。
    public int? CategoryId { get; set; }

    // 優先度（高/中/低）。フィールド自体が送られてこなかった場合は変更しない
    // （2026-12-17、ユーザー指示により追加。TasksController参照。JsonConverterの理由はTaskCreateRequest.Priority参照）。
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TaskPriority? Priority { get; set; }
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

    // 所属カテゴリー。未分類の場合はどちらもnullになる。
    // CategoryNameも一緒に返すことで、フロント側が一覧表示のたびにカテゴリー名を
    // 別途問い合わせる必要がないようにしている。
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }

    // 優先度（高/中/低）。JSON上は"Low"/"Medium"/"High"の文字列になる
    // （2026-12-17、ユーザー指示により追加。JsonConverterの理由はTaskCreateRequest.Priority参照）。
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TaskPriority Priority { get; set; }

    // このタスクが繰り返しタスクから自動生成されたものかどうかを、フロント側が
    // 一覧表示で「繰り返し」バッジを出すかどうかの判定に使う（2026-12-17、
    // ユーザー指示により繰り返しタスク機能を追加した際に追加。Models/Task.cs参照）。
    public int? RecurringTaskId { get; set; }
}
