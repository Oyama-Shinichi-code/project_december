using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

/// <summary>
/// 認証関連（登録・ログイン・ログアウト）のAPIエンドポイントを定義するコントローラー。
/// このコントローラーに属するエンドポイントはすべて /api/auth から始まる。
/// "/api" プレフィックスを付けることで、HTML画面用のパス（/login や /tasks など）と
/// APIのパスが衝突しないように明確に分離している。
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public AuthController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    /// <summary>
    /// 新規ユーザー登録。
    /// 同名のユーザー名が既に存在する場合は 400 Bad Request を返す。
    /// </summary>
    [HttpPost("register")]
    public async System.Threading.Tasks.Task<IActionResult> Register([FromBody] UserCreateRequest request)
    {
        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
        if (existing is not null)
        {
            return BadRequest(new { detail = "Username already registered" });
        }

        // パスワードは平文のまま保存せず、必ずハッシュ化してからDBに書き込む。
        var newUser = new User
        {
            Username = request.Username,
            HashedPassword = PasswordHasher.Hash(request.Password),
        };
        _db.Users.Add(newUser);
        await _db.SaveChangesAsync();

        return StatusCode(201, new UserResponse { Id = newUser.Id, Username = newUser.Username, Role = newUser.Role });
    }

    /// <summary>
    /// ログイン処理。ユーザー名とパスワードを検証し、成功したらセッションにユーザーIDを保存する。
    /// 以降のリクエストは、このセッションCookieを使って「ログイン済み」と判定される。
    /// </summary>
    [HttpPost("login")]
    public async System.Threading.Tasks.Task<IActionResult> Login([FromBody] UserLoginRequest request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == request.Username);

        // ユーザーが存在しない場合と、パスワードが違う場合を同じエラーメッセージにすることで、
        // 「そのユーザー名が存在するかどうか」が外部から推測されにくいようにしている。
        if (user is null || !PasswordHasher.Verify(request.Password, user.HashedPassword))
        {
            return Unauthorized(new { detail = "Invalid username or password" });
        }

        _currentUserAccessor.SignIn(user.Id);
        return Ok(new UserResponse { Id = user.Id, Username = user.Username, Role = user.Role });
    }

    /// <summary>ログアウト処理。セッションからユーザーIDの情報を削除する。</summary>
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        _currentUserAccessor.SignOut();
        return Ok(new { message = "Logged out" });
    }

    /// <summary>現在ログイン中のユーザー情報を返す。未ログインなら401を返す。</summary>
    [HttpGet("me")]
    public async System.Threading.Tasks.Task<IActionResult> Me()
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        return Ok(new UserResponse { Id = user.Id, Username = user.Username, Role = user.Role });
    }

    /// <summary>
    /// ログイン中のユーザー自身のアカウントを削除する。
    /// 誤操作・第三者による削除を防ぐため、パスワードの再入力による本人確認を必須とする。
    /// AppDbContext側でカスケード削除を設定しているため、ユーザーを削除すると紐づくタスクも
    /// DB側で自動的に削除される。
    /// </summary>
    [HttpDelete("me")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteAccount([FromBody] AccountDeleteRequest request)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        if (!PasswordHasher.Verify(request.Password, user.HashedPassword))
        {
            // パスワード不一致。ログイン失敗時と違い、ここでは「ログイン済みの本人かどうか」の
            // 確認なので 403 Forbidden を返す（401は「そもそも誰か分からない」場合に使う）。
            return StatusCode(403, new { detail = "Incorrect password" });
        }

        // 固定の初期管理者アカウント(master_admin)は、チーム全員の環境に必ず存在することを
        // 保証するため削除を禁止する（Program.cs起動時シードで復活させる運用にはしていないため、
        // ここで削除自体を止める必要がある）。
        if (user.Username == Models.User.InitialAdminUsername)
        {
            return StatusCode(403, new { detail = "Initial admin account cannot be deleted" });
        }

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();

        // アカウントを削除した以上、このセッション（ログイン状態）も無効化する。
        _currentUserAccessor.SignOut();

        return NoContent();
    }
}
