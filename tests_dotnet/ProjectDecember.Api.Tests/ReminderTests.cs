using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// 汎用リマインダー機能（RemindersController）のテスト。
/// 通知メールの実送信自体（NotificationEmailSender、NotificationBackgroundService）は
/// 外部のGmail SMTPに依存するためここではテストせず、APIによるCRUD（作成・一覧・削除）と
/// アクセス制御（未ログイン時401、他人のリマインダーを削除できない）のみを検証する
/// （2026-12-25、ユーザー指示により通知メール機能を追加した際に追加）。
/// </summary>
public class ReminderTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ReminderTests(CustomWebApplicationFactory factory)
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

    [Fact]
    public async System.Threading.Tasks.Task CreateReminder_RequiresLogin()
    {
        // 未ログイン状態でリマインダーを作成しようとすると401になることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/reminders", new
        {
            title = "打ち合わせ",
            notify_at = DateTime.UtcNow.AddHours(1),
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAndListReminder()
    {
        // リマインダーを作成し、一覧に反映されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "reminderuser1");

        var notifyAt = DateTime.UtcNow.AddDays(1);
        var createResponse = await client.PostAsJsonAsync("/api/reminders", new
        {
            title = "資料提出",
            memo = "期限厳守",
            notify_at = notifyAt,
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("資料提出", created.GetProperty("title").GetString());
        Assert.Equal("期限厳守", created.GetProperty("memo").GetString());
        Assert.False(created.GetProperty("is_sent").GetBoolean());

        var listResponse = await client.GetAsync("/api/reminders");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var reminders = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, reminders.GetArrayLength());
        Assert.Equal("資料提出", reminders[0].GetProperty("title").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteReminder_RemovesIt()
    {
        // 自分のリマインダーは削除でき、一覧から消えることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "reminderuser2");

        var createResponse = await client.PostAsJsonAsync("/api/reminders", new
        {
            title = "削除予定",
            notify_at = DateTime.UtcNow.AddDays(1),
        });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var reminderId = created.GetProperty("id").GetInt32();

        var deleteResponse = await client.DeleteAsync($"/api/reminders/{reminderId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var listResponse = await client.GetAsync("/api/reminders");
        var reminders = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, reminders.GetArrayLength());
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteReminder_OtherUsersReminder_Fails()
    {
        // 他人が作成したリマインダーを削除しようとすると404になることを確認する
        // （他人のリソースには存在自体を教えない設計。CategoryTests等と同じ方針）。
        var client = CreateClientWithCookies();

        await RegisterAndLoginAsync(client, "reminderowner1");
        var createResponse = await client.PostAsJsonAsync("/api/reminders", new
        {
            title = "ownerのリマインダー",
            notify_at = DateTime.UtcNow.AddDays(1),
        });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var reminderId = created.GetProperty("id").GetInt32();

        await client.PostAsync("/api/auth/logout", null);
        await RegisterAndLoginAsync(client, "reminderintruder1");

        var deleteResponse = await client.DeleteAsync($"/api/reminders/{reminderId}");
        Assert.Equal(HttpStatusCode.NotFound, deleteResponse.StatusCode);
    }
}
