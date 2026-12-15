using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// 認証機能（登録・ログイン・ログアウト・アカウント削除）のテスト。
/// Python版 tests/test_auth.py の仕様をそのままxUnitへ移植したもの
/// （テストの意図・アサーション内容は元のPython版と1対1で対応させている）。
///
/// IClassFixture&lt;CustomWebApplicationFactory&gt; を使うことで、このテストクラス内の
/// 各テストメソッドが同じFactory（＝同じインメモリDB）を共有する。
/// ただしPython版の conftest.py の client fixture は「テストごとに新しいDB」を
/// 使う設計だったため、それと同じ分離を保つために各テストメソッドの冒頭で
/// ユーザー名をテストごとに変える（Python版も各テストでユニークなユーザー名を使っている）。
/// </summary>
public class AuthTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AuthTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// セッションCookieを保持できるHttpClientを作成する。
    /// CreateClient()のデフォルトではCookieコンテナが無効なため、
    /// HttpClientHandler経由でCookieContainerを明示的に有効化する必要がある
    /// （これをしないとログイン後も毎回未ログイン扱いになってしまう）。
    /// </summary>
    private HttpClient CreateClientWithCookies()
    {
        return _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
        });
    }

    [Fact]
    public async System.Threading.Tasks.Task Register_NewUser_Succeeds()
    {
        // 新規ユーザー登録が成功し、作成されたユーザー情報が返ることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/auth/register", new { username = "alice", password = "password123" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("alice", body.GetProperty("username").GetString());
        // レスポンスにパスワード（平文・ハッシュ共に）が含まれていないことも確認する。
        Assert.False(body.TryGetProperty("password", out _));
        Assert.False(body.TryGetProperty("hashed_password", out _));
    }

    [Fact]
    public async System.Threading.Tasks.Task Register_DuplicateUsername_Fails()
    {
        // 同じユーザー名で2回登録しようとすると400エラーになることを確認する。
        var client = CreateClientWithCookies();

        await client.PostAsJsonAsync("/api/auth/register", new { username = "bob", password = "password123" });
        var response = await client.PostAsJsonAsync("/api/auth/register", new { username = "bob", password = "anotherpass" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Login_WithCorrectCredentials_Succeeds()
    {
        // 正しいユーザー名・パスワードでログインできることを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "carol", password = "password123" });

        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = "carol", password = "password123" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("carol", body.GetProperty("username").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task Login_WithWrongPassword_Fails()
    {
        // パスワードが間違っている場合は401エラーになることを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "dave", password = "password123" });

        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = "dave", password = "wrongpassword" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Me_WithoutLogin_Returns401()
    {
        // ログインしていない状態で /auth/me にアクセスすると401になることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Me_AfterLogin_ReturnsCurrentUser()
    {
        // ログイン後は /auth/me で自分自身の情報が取得できることを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "erin", password = "password123" });
        await client.PostAsJsonAsync("/api/auth/login", new { username = "erin", password = "password123" });

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("erin", body.GetProperty("username").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task Logout_ThenMe_Returns401()
    {
        // ログアウト後は /auth/me にアクセスできなくなる（401になる）ことを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "frank", password = "password123" });
        await client.PostAsJsonAsync("/api/auth/login", new { username = "frank", password = "password123" });

        var logoutResponse = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logoutResponse.StatusCode);

        var response = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteAccount_RequiresLogin()
    {
        // 未ログイン状態でアカウント削除（DELETE /api/auth/me）を呼ぶと401になることを確認する。
        var client = CreateClientWithCookies();

        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me")
        {
            Content = JsonContent.Create(new { password = "password123" }),
        };
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteAccount_WithWrongPassword_Fails()
    {
        // パスワードが間違っている場合は403エラーになり、アカウントが削除されない
        // （本人確認を突破できないことを保証する）。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "grace", password = "password123" });
        await client.PostAsJsonAsync("/api/auth/login", new { username = "grace", password = "password123" });

        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me")
        {
            Content = JsonContent.Create(new { password = "wrongpassword" }),
        };
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        // 削除されていないので、引き続き自分の情報が取得できるはず。
        var meResponse = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteAccount_WithCorrectPassword_Succeeds()
    {
        // 正しいパスワードを入力するとアカウントが削除され、
        // 以降はセッションも無効化されて /auth/me にアクセスできなくなることを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "henry", password = "password123" });
        await client.PostAsJsonAsync("/api/auth/login", new { username = "henry", password = "password123" });

        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me")
        {
            Content = JsonContent.Create(new { password = "password123" }),
        };
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var meResponse = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meResponse.StatusCode);

        // 同じユーザー名で再度登録できる（完全に削除されたことの確認）。
        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", new { username = "henry", password = "newpassword123" });
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteAccount_AlsoDeletesOwnTasks()
    {
        // アカウントを削除すると、そのユーザーが作成したタスクも一緒に削除されることを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "iris", password = "password123" });
        await client.PostAsJsonAsync("/api/auth/login", new { username = "iris", password = "password123" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "irisのタスク" });

        var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me")
        {
            Content = JsonContent.Create(new { password = "password123" }),
        };
        await client.SendAsync(deleteRequest);

        // 同じユーザー名で登録し直しても、削除されたはずの古いタスクは見えない
        // （タスクがDBに残っていればここでバグが露呈する）。
        await client.PostAsJsonAsync("/api/auth/register", new { username = "iris", password = "newpassword123" });
        await client.PostAsJsonAsync("/api/auth/login", new { username = "iris", password = "newpassword123" });

        var listResponse = await client.GetAsync("/api/tasks");
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, tasks.GetArrayLength());
    }
}
