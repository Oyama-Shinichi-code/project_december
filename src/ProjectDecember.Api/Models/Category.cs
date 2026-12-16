using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

/// <summary>
/// タスクを分類するためのカテゴリーを表すテーブル。
/// 必ず1人のユーザー（UserId）に紐づき、他のユーザーのカテゴリーは参照・操作できない
/// （アクセス制御はコントローラー側で、ログイン中のユーザーIDと一致するかをチェックして実現する）。
/// 同じユーザー内では同名のカテゴリーを重複登録できないよう、DbContext側で一意制約を設定する。
/// </summary>
public class Category
{
    // 主キー。自動採番される。
    public int Id { get; set; }

    // このカテゴリーの所有者となるユーザーのID。外部キー制約でUsersテーブルと結びつける。
    public int UserId { get; set; }
    public User? Owner { get; set; }

    // カテゴリー名。必須項目。
    [Required]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    // このカテゴリーに属するタスク一覧（1カテゴリーに対して複数のタスク = 1対多）。
    public List<Task> Tasks { get; set; } = new();
}
