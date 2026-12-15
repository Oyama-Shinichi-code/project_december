using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.Services;

/// <summary>
/// 「現在ログインしているユーザーを取得する」処理を共通化するクラス。
/// タスク管理など、ログインが必要なエンドポイントはすべてこのクラスを使うことで、
/// 認証チェックを一か所にまとめている（Python版の app/auth/dependencies.py に相当）。
/// </summary>
public class CurrentUserAccessor
{
    // セッション（Cookie）内でユーザーIDを保存する際のキー名。
    public const string SessionKey = "user_id";

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserAccessor(AppDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// リクエストのセッションCookieからユーザーIDを取り出し、該当するUserを返す。
    /// セッションが無い、またはIDに対応するユーザーがDBに存在しない場合はnullを返す
    /// （呼び出し元のコントローラーで401を返す判断に使う）。
    /// </summary>
    public async System.Threading.Tasks.Task<User?> GetCurrentUserAsync()
    {
        var session = _httpContextAccessor.HttpContext?.Session;
        var userId = session?.GetInt32(SessionKey);
        if (userId is null)
        {
            return null;
        }

        // セッションにIDは残っているが、DB上のユーザーが削除済み等のケースもnullとして扱う。
        return await _db.Users.FindAsync(userId.Value);
    }

    /// <summary>ログイン成功時に、セッションへユーザーIDを書き込む。</summary>
    public void SignIn(int userId)
    {
        _httpContextAccessor.HttpContext!.Session.SetInt32(SessionKey, userId);
    }

    /// <summary>ログアウト・アカウント削除時に、セッションからユーザーIDを削除する。</summary>
    public void SignOut()
    {
        _httpContextAccessor.HttpContext!.Session.Remove(SessionKey);
    }
}
