using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.DTOs;

/// <summary>
/// 繰り返しタスク新規作成時に受け取るデータの形。
/// 「どんなタスクを」「どの間隔で」「いつからいつまで」繰り返すかを一度に指定してもらい、
/// Controllers/RecurringTasksController.cs側で範囲内の該当日ごとにTaskを一括生成する。
/// </summary>
public class RecurringTaskCreateRequest
{
    // 生成される各タスクのタイトル。通常のタスク作成（TaskCreateRequest.Title）と
    // 同じく、上限は表示幅30（全角15文字相当。TextWidthHelper参照）。
    [Required]
    [MinLength(1)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int? CategoryId { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    // 繰り返しの間隔の種類（"Daily"/"Weekly"/"Monthly"の文字列でやり取りする）。
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public RecurrenceType RecurrenceType { get; set; }

    // Weeklyのときだけ必須。繰り返す曜日（複数選択可）。
    // System.DayOfWeekは0=日曜〜6=土曜の数値を持つenumで、JSON上は数値の配列としてやり取りする
    // （例: 月・水・金なら [1, 3, 5]）。
    public List<DayOfWeek>? DaysOfWeek { get; set; }

    // Monthlyのときだけ必須。繰り返す日付（1〜31）。
    [Range(1, 31)]
    public int? DayOfMonth { get; set; }

    // 繰り返しの対象期間。ユーザー指示により両方必須（「無期限の繰り返し」は対象外とし、
    // 必ず「ある期間」を指定してもらう）。型はDateOnly?にしているが、これは既存の
    // DateOnlyJsonConverter（DateOnly?専用）をそのまま使うためで、[Required]により
    // 値が送られてこなかった場合はモデルバインディングの時点で検証エラーになる。
    [Required]
    public DateOnly? StartDate { get; set; }

    [Required]
    public DateOnly? EndDate { get; set; }
}

/// <summary>繰り返しタスクの設定情報をレスポンスとして返す際の形。</summary>
public class RecurringTaskResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TaskPriority Priority { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public RecurrenceType RecurrenceType { get; set; }

    public List<DayOfWeek>? DaysOfWeek { get; set; }
    public int? DayOfMonth { get; set; }

    [JsonConverter(typeof(DateOnlyJsonConverter))]
    public DateOnly? StartDate { get; set; }

    [JsonConverter(typeof(DateOnlyJsonConverter))]
    public DateOnly? EndDate { get; set; }

    // この繰り返し設定から実際に生成されたタスクの件数（作成直後の確認用）。
    public int GeneratedTaskCount { get; set; }
}
