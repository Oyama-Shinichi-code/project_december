using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// 管理者機能（固定の初期管理者アカウント、ユーザー一覧、昇格・降格）のテスト。
/// master_admin はアプリ起動時にProgram.cs側のシード処理で自動作成される前提
/// （appsettings.json の InitialAdmin:Password を使ってログインする）。
/// </summary>
public class AdminTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AdminTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWithCookies()
    {
        return _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
        });
    }

    // テスト実行環境でもProgram.csのシード処理が読む設定値と合わせる
    // （appsettings.jsonのデフォルト値。環境変数等で上書きされていないテスト環境を前提とする）。
    private const string InitialAdminPassword = "ChangeMe123!";

    [Fact]
    public async System.Threading.Tasks.Task InitialAdmin_CanLogin_AndHasAdminRole()
    {
        // 固定の初期管理者アカウント(master_admin)がシードで既に存在し、
        // ログインするとRoleがAdminとして返ってくることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = User.InitialAdminUsername, password = InitialAdminPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)UserRole.Admin, body.GetProperty("role").GetInt32());
    }

    [Fact]
    public async System.Threading.Tasks.Task NewlyRegisteredUser_HasMemberRole()
    {
        // 新規登録したユーザーは常に一般メンバー(Member)として作成されることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/auth/register", new { username = "member_role_check", password = "password123" });

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)UserRole.Member, body.GetProperty("role").GetInt32());
    }

    [Fact]
    public async System.Threading.Tasks.Task ListUsers_AsNonAdmin_Returns403()
    {
        // 一般メンバーが管理者用のユーザー一覧APIを呼ぶと403になることを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "plain_member", password = "password123" });
        await client.PostAsJsonAsync("/api/auth/login", new { username = "plain_member", password = "password123" });

        var response = await client.GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task ListUsers_AsAdmin_ReturnsAllUsers()
    {
        // 管理者としてログインすれば、登録済みの全ユーザーの一覧が取得できることを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "listed_member", password = "password123" });

        var adminClient = CreateClientWithCookies();
        await adminClient.PostAsJsonAsync("/api/auth/login", new { username = User.InitialAdminUsername, password = InitialAdminPassword });

        var response = await adminClient.GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(body.EnumerateArray(), u => u.GetProperty("username").GetString() == "listed_member");
    }

    [Fact]
    public async System.Threading.Tasks.Task PromoteThenDemote_ChangesRole()
    {
        // 管理者がメンバーを昇格・降格させると、Roleが実際に切り替わることを確認する。
        var memberClient = CreateClientWithCookies();
        var registerResponse = await memberClient.PostAsJsonAsync("/api/auth/register", new { username = "promote_target", password = "password123" });
        var registered = await registerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var targetId = registered.GetProperty("id").GetInt32();

        var adminClient = CreateClientWithCookies();
        await adminClient.PostAsJsonAsync("/api/auth/login", new { username = User.InitialAdminUsername, password = InitialAdminPassword });

        var promoteResponse = await adminClient.PostAsync($"/api/admin/users/{targetId}/promote", null);
        Assert.Equal(HttpStatusCode.OK, promoteResponse.StatusCode);
        var promoted = await promoteResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)UserRole.Admin, promoted.GetProperty("role").GetInt32());

        var demoteResponse = await adminClient.PostAsync($"/api/admin/users/{targetId}/demote", null);
        Assert.Equal(HttpStatusCode.OK, demoteResponse.StatusCode);
        var demoted = await demoteResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)UserRole.Member, demoted.GetProperty("role").GetInt32());
    }

    [Fact]
    public async System.Threading.Tasks.Task InitialAdmin_CannotBeDeleted()
    {
        // 固定の初期管理者アカウント(master_admin)は、本人がパスワードを正しく入力しても
        // 削除できない（常に存在することを保証するための制約）ことを確認する。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/login", new { username = User.InitialAdminUsername, password = InitialAdminPassword });

        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me")
        {
            Content = JsonContent.Create(new { password = InitialAdminPassword }),
        };
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        // 削除されていないので引き続きログイン状態が有効なはず。
        var meResponse = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task InitialAdmin_CannotBeDemoted()
    {
        // 固定の初期管理者アカウント(master_admin)は、他の管理者から降格操作をされても
        // Adminのまま変わらない（管理者が常に1人以上存在する状態を保証するための制約）ことを確認する。
        var adminClient = CreateClientWithCookies();
        await adminClient.PostAsJsonAsync("/api/auth/login", new { username = User.InitialAdminUsername, password = InitialAdminPassword });

        var meResponse = await adminClient.GetAsync("/api/auth/me");
        var me = await meResponse.Content.ReadFromJsonAsync<JsonElement>();
        var adminId = me.GetProperty("id").GetInt32();

        var demoteResponse = await adminClient.PostAsync($"/api/admin/users/{adminId}/demote", null);

        Assert.Equal(HttpStatusCode.Forbidden, demoteResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task GetUserProfile_AsNonAdmin_Returns403()
    {
        // 一般メンバーが他ユーザーのプロフィール閲覧APIを呼ぶと403になることを確認する
        // （管理者専用の読み取り専用機能のため）。
        var client = CreateClientWithCookies();
        await client.PostAsJsonAsync("/api/auth/register", new { username = "profile_view_nonadmin", password = "password123" });
        await client.PostAsJsonAsync("/api/auth/login", new { username = "profile_view_nonadmin", password = "password123" });

        var response = await client.GetAsync("/api/admin/users/1/profile");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task GetUserProfile_AsAdmin_ReturnsTargetUsersProfile()
    {
        // 管理者としてログインすれば、対象ユーザーが保存したプロフィールの内容が
        // 読み取り専用で取得できることを確認する（ユーザー名も合わせて返ってくる）。
        var targetClient = CreateClientWithCookies();
        var registerResponse = await targetClient.PostAsJsonAsync("/api/auth/register", new { username = "profile_view_target", password = "password123" });
        var registered = await registerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var targetId = registered.GetProperty("id").GetInt32();
        await targetClient.PostAsJsonAsync("/api/auth/login", new { username = "profile_view_target", password = "password123" });
        await targetClient.PutAsJsonAsync("/api/profile", new { full_name = "閲覧対象太郎" });

        var adminClient = CreateClientWithCookies();
        await adminClient.PostAsJsonAsync("/api/auth/login", new { username = User.InitialAdminUsername, password = InitialAdminPassword });

        var response = await adminClient.GetAsync($"/api/admin/users/{targetId}/profile");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("profile_view_target", body.GetProperty("username").GetString());
        Assert.Equal("閲覧対象太郎", body.GetProperty("profile").GetProperty("full_name").GetString());
    }
}
