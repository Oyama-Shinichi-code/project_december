namespace ProjectDecember.Api.Services;

/// <summary>
/// パスワードのハッシュ化・検証をまとめたクラス。
/// 平文パスワードを直接DBに保存することは絶対に行わず、必ずこのクラス経由でハッシュ化する。
/// BCryptは計算に時間をかける設計になっており、総当たり攻撃（ブルートフォース）に強いため、
/// パスワードハッシュの定番として使われる。
/// </summary>
public static class PasswordHasher
{
    /// <summary>平文パスワードを受け取り、BCryptでハッシュ化した文字列を返す。DB保存用。</summary>
    public static string Hash(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    /// <summary>
    /// ログイン時に使用。入力された平文パスワードが、DBに保存されているハッシュ値と
    /// 一致するかどうかを検証する（ハッシュは元に戻せないため、再ハッシュして比較する）。
    /// </summary>
    public static bool Verify(string plainPassword, string hashedPassword)
    {
        return BCrypt.Net.BCrypt.Verify(plainPassword, hashedPassword);
    }
}
