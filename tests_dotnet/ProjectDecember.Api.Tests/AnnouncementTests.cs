using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// 社内お知らせ管理機能のテスト。2026-12-21、ユーザー指示により追加。
/// 投稿・編集・削除は管理者のみ、閲覧は全ユーザーが行える。
/// 本文はサーバー側でHTMLサニタイズされるため、危険なタグ（&lt;script&gt;等）や
/// イベント属性（onerror等）が確実に取り除かれることも確認する。
///
/// 管理者の確認には固定の初期管理者アカウント(master_admin)を使う（EquipmentTestsと同じ考え方）。
/// </summary>
public class AnnouncementTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    private const string InitialAdminPassword = "ChangeMe123!";

    public AnnouncementTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWithCookies()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
        });
    }

    private static async System.Threading.Tasks.Task RegisterAndLoginAsync(HttpClient client, string username, string password = "password123")
    {
        await client.PostAsJsonAsync("/api/auth/register", new { username, password });
        await client.PostAsJsonAsync("/api/auth/login", new { username, password });
    }

    private static async System.Threading.Tasks.Task LoginAsAdminAsync(HttpClient client)
    {
        await client.PostAsJsonAsync("/api/auth/login", new { username = "master_admin", password = InitialAdminPassword });
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAnnouncement_RequiresLogin()
    {
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/announcements", new { title = "お知らせ", body_html = "本文" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAnnouncement_AsNonAdmin_Fails()
    {
        // 一般メンバーはお知らせを投稿できない（403）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "announcementuser1");

        var response = await client.PostAsJsonAsync("/api/announcements", new { title = "お知らせ", body_html = "本文" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAnnouncement_AsAdmin_Succeeds()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var response = await client.PostAsJsonAsync("/api/announcements", new
        {
            title = "年末年始休業のお知らせ",
            body_html = "<b>12/29〜1/3は休業します</b>",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("年末年始休業のお知らせ", created.GetProperty("title").GetString());
        Assert.Equal("master_admin", created.GetProperty("author_username").GetString());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("updated_at").ValueKind);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAnnouncement_SanitizesDangerousHtml()
    {
        // <script>タグやonerror属性は、サーバー側のHtmlSanitizerで必ず取り除かれる（XSS対策）。
        // 一方、許可されたタグ・スタイル（太字・文字色）はそのまま残ることを確認する。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var response = await client.PostAsJsonAsync("/api/announcements", new
        {
            title = "危険なHTMLを含む投稿",
            body_html = "<b>太字</b><span style=\"color: rgb(255, 0, 0);\">赤文字</span>" +
                         "<script>alert(1)</script><img src=\"x\" onerror=\"alert(1)\">",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var bodyHtml = created.GetProperty("body_html").GetString();

        Assert.Contains("<b>太字</b>", bodyHtml);
        Assert.Contains("color", bodyHtml);
        Assert.DoesNotContain("<script", bodyHtml);
        Assert.DoesNotContain("onerror", bodyHtml);
        Assert.DoesNotContain("<img", bodyHtml);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAnnouncement_AllowsSafeLinkButStripsJavascriptScheme()
    {
        // <a href="https://...">は許可する（2026-12-21、ユーザー指示によりリンク挿入機能を追加）。
        // 一方、href="javascript:..."のような危険なスキームはHtmlSanitizerのAllowedSchemesチェックで
        // 自動的に無害化されること（href属性自体が落ちる）も確認する。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var response = await client.PostAsJsonAsync("/api/announcements", new
        {
            title = "リンク付きのお知らせ",
            body_html = "<a href=\"https://example.com\">公式サイト</a>" +
                         "<a href=\"javascript:alert(1)\">危険なリンク</a>",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var bodyHtml = created.GetProperty("body_html").GetString();

        Assert.Contains("href=\"https://example.com\"", bodyHtml);
        Assert.DoesNotContain("javascript:", bodyHtml);
    }

    [Fact]
    public async System.Threading.Tasks.Task ListAnnouncements_VisibleToNonAdminUsers()
    {
        // 一覧の閲覧は一般メンバーでも可能（ユーザー指示により決定。EquipmentControllerと同じ方針）。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        await client.PostAsJsonAsync("/api/announcements", new { title = "お知らせA", body_html = "本文A" });
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "announcementuser2");
        var listResponse = await client.GetAsync("/api/announcements");

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(list.GetArrayLength() >= 1);
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateAnnouncement_AsAdmin_Succeeds()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var createResponse = await client.PostAsJsonAsync("/api/announcements", new { title = "元のタイトル", body_html = "元の本文" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var announcementId = created.GetProperty("id").GetInt32();

        var updateResponse = await client.PutAsJsonAsync($"/api/announcements/{announcementId}", new
        {
            title = "編集後のタイトル",
            body_html = "編集後の本文",
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("編集後のタイトル", updated.GetProperty("title").GetString());
        // 編集するとUpdatedAtが記録される（新規投稿直後はnullのまま）。
        Assert.NotEqual(JsonValueKind.Null, updated.GetProperty("updated_at").ValueKind);
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateAnnouncement_AsNonAdmin_Fails()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/announcements", new { title = "お知らせ", body_html = "本文" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var announcementId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "announcementuser3");
        var updateResponse = await client.PutAsJsonAsync($"/api/announcements/{announcementId}", new { title = "改ざん", body_html = "改ざん" });

        Assert.Equal(HttpStatusCode.Forbidden, updateResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteAnnouncement_AsAdmin_Succeeds()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/announcements", new { title = "削除対象", body_html = "本文" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var announcementId = created.GetProperty("id").GetInt32();

        var deleteResponse = await client.DeleteAsync($"/api/announcements/{announcementId}");

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteAnnouncement_AsNonAdmin_Fails()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/announcements", new { title = "削除対象", body_html = "本文" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var announcementId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "announcementuser4");
        var deleteResponse = await client.DeleteAsync($"/api/announcements/{announcementId}");

        Assert.Equal(HttpStatusCode.Forbidden, deleteResponse.StatusCode);
    }
}
