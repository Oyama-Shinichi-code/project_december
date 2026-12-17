using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.DTOs;

/// <summary>社内設備・備品の新規登録時に受け取るデータの形（管理者のみ実行可）。</summary>
public class EquipmentCreateRequest
{
    [Required]
    [MinLength(1)]
    public string Name { get; set; } = string.Empty;

    // レンタル（個人貸与）の概念があるかどうか。
    public bool IsRentable { get; set; }

    public string? Location { get; set; }

    // 状態。指定しなければ、共用設備(IsRentable=false)は「使用中」、個人貸与備品(IsRentable=true)は
    // 「未使用」がデフォルトになる（コントローラー側(EquipmentController.CreateEquipment)で判定する。
    // 2026-12-17、ユーザー指示により追加。共用設備（冷蔵庫等）は登録した時点で既にみんなが使う
    // 状態にあるのに対し、個人貸与備品はまだ誰も借りていない状態のため、デフォルトを分けている）。
    // nullable(EquipmentStatus?)にしているのは、「クライアントが明示的に指定したかどうか」を
    // コントローラー側で判定するため（未指定ならnullのまま届く）。
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public EquipmentStatus? Status { get; set; }
}

/// <summary>
/// 社内設備・備品の編集時に受け取るデータの形（管理者のみ実行可）。
/// TaskUpdateRequestと同じ考え方で、「変更したい項目だけ」を送ってもらう部分更新を想定している。
/// すべて任意（null許容）にしており、コントローラー側でJSONのキー有無を見て判定する
/// （Controllers/EquipmentController.cs参照）。
/// </summary>
public class EquipmentUpdateRequest
{
    [MinLength(1)]
    public string? Name { get; set; }

    public bool? IsRentable { get; set; }

    public string? Location { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public EquipmentStatus? Status { get; set; }
}

/// <summary>社内設備・備品情報をレスポンスとして返す際の形。</summary>
public class EquipmentResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsRentable { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public EquipmentStatus Status { get; set; }

    public string? Location { get; set; }

    // 現在の貸与者。誰も借りていない場合はどちらもnull。
    // CurrentBorrowerUsernameも一緒に返すことで、フロント側が一覧表示のたびに
    // ユーザー名を別途問い合わせる必要がないようにしている（TaskResponse.CategoryNameと同じ考え方）。
    public int? CurrentBorrowerId { get; set; }
    public string? CurrentBorrowerUsername { get; set; }

    public DateTime CreatedAt { get; set; }
}
