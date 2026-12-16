using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.DTOs;

/// <summary>カテゴリー新規作成時に受け取るデータの形。</summary>
public class CategoryCreateRequest
{
    // カテゴリー名は必須。空文字での作成を防ぐため Required + MinLength(1)。
    [Required]
    [MinLength(1)]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;
}

/// <summary>カテゴリー情報をレスポンスとして返す際の形。</summary>
public class CategoryResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
