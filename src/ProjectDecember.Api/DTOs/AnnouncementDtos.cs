using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.DTOs;

/// <summary>お知らせの新規作成時に受け取るデータの形（管理者のみ実行可）。</summary>
public class AnnouncementCreateRequest
{
    [Required]
    [MinLength(1)]
    public string Title { get; set; } = string.Empty;

    // リッチテキストエディタ（太字・文字色・文字サイズ）が生成したHTML。
    // サニタイズ（危険なタグ・属性の除去）はコントローラー側で行うため、ここでは生の値を受け取る。
    [Required]
    public string BodyHtml { get; set; } = string.Empty;
}

/// <summary>
/// お知らせの編集時に受け取るデータの形（管理者のみ実行可）。
/// EquipmentUpdateRequestと同じ考え方で、両方とも必須で送ってもらう想定
/// （タイトル・本文のどちらも空にはしたくないため、部分更新ではなく全体を受け取る）。
/// </summary>
public class AnnouncementUpdateRequest
{
    [Required]
    [MinLength(1)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string BodyHtml { get; set; } = string.Empty;
}

/// <summary>お知らせ情報をレスポンスとして返す際の形。</summary>
public class AnnouncementResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string BodyHtml { get; set; } = string.Empty;

    // 投稿者名も一緒に返すことで、フロント側が一覧表示のたびに
    // ユーザー名を別途問い合わせる必要がないようにしている（EquipmentResponse.CurrentBorrowerUsernameと同じ考え方）。
    public string? AuthorUsername { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
