using System.ComponentModel.DataAnnotations;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.DTOs;

// === このファイルについて ===
// 認証（ユーザー登録・ログイン・アカウント削除）に関するDTO(Data Transfer Object = データ受け渡し用のクラス)をまとめたファイル。
// DTOは「このAPIがHTTPリクエスト/レスポンスとしてやり取りするJSONの形」を表す入れ物で、
// Models/ 配下のデータベース用クラス（User等）とは別に用意する。
// こうすることで、DBの内部構造（例: HashedPasswordカラム）がそのまま外部に漏れるのを防げる。
// [Required]や[MinLength]などの属性（Attribute）はASP.NET Coreの入力検証（バリデーション）機能で、
// リクエストがこの条件を満たさない場合は、コントローラーの処理に入る前に自動でエラーを返してくれる。

/// <summary>ユーザー新規登録時に受け取るデータの形。</summary>
public class UserCreateRequest
{
    // ユーザー名は1〜50文字。空文字での登録を防ぐため Required + MinLength(1) を指定。
    [Required]
    [MinLength(1)]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    // パスワードは最低8文字を要求し、簡単すぎるパスワードでの登録を防ぐ。
    [Required]
    [MinLength(8)]
    [MaxLength(255)]
    public string Password { get; set; } = string.Empty;
}

/// <summary>ログイン時に受け取るデータの形。</summary>
public class UserLoginRequest
{
    [Required]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// アカウント削除時に受け取るデータの形。
/// 誤操作・第三者による意図しない削除を防ぐため、本人確認用にパスワードの再入力を必須とする。
/// </summary>
public class AccountDeleteRequest
{
    [Required]
    public string Password { get; set; } = string.Empty;
}

/// <summary>ユーザー情報をレスポンスとして返す際の形（パスワード関連は一切含めない）。</summary>
public class UserResponse
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;

    // フロントエンド側で管理者向けメニューの表示切り替え等に使う権限区分。
    public UserRole Role { get; set; }
}
