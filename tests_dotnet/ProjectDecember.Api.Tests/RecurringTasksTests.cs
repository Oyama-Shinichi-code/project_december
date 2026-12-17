using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// 繰り返しタスク機能（毎日/毎週/毎月の間隔で、指定した期間内のタスクを一括生成する機能）のテスト。
/// 2026-12-17、ユーザー指示により追加。
///
/// 注意: このテストクラスも他のテストクラスと同じCustomWebApplicationFactoryをIClassFixtureで
/// 共有するため、同じインメモリDBを複数のテストメソッドで使い回す。テストメソッドごとに
/// 一意なユーザー名を使うことでデータの衝突を避けている。
/// </summary>
public class RecurringTasksTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public RecurringTasksTests(CustomWebApplicationFactory factory)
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
    public async System.Threading.Tasks.Task CreateRecurringTask_RequiresLogin()
    {
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/recurring-tasks", new
        {
            title = "毎日の日課",
            recurrence_type = "Daily",
            start_date = "2027-01-01",
            end_date = "2027-01-03",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateDailyRecurringTask_GeneratesOneTaskPerDay()
    {
        // 毎日の繰り返しは、開始日〜終了日の日数分だけTaskが生成されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "recurringuser1");

        var createResponse = await client.PostAsJsonAsync("/api/recurring-tasks", new
        {
            title = "毎日の日課",
            recurrence_type = "Daily",
            start_date = "2027-01-01",
            end_date = "2027-01-05",
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        // 1/1, 1/2, 1/3, 1/4, 1/5 の5日分。
        Assert.Equal(5, created.GetProperty("generated_task_count").GetInt32());

        var tasksResponse = await client.GetAsync("/api/tasks");
        var tasks = await tasksResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5, tasks.GetArrayLength());
        foreach (var task in tasks.EnumerateArray())
        {
            Assert.Equal("毎日の日課", task.GetProperty("title").GetString());
            Assert.NotEqual(JsonValueKind.Null, task.GetProperty("recurring_task_id").ValueKind);
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateWeeklyRecurringTask_GeneratesOnlyMatchingWeekdays()
    {
        // 毎週(曜日指定)の繰り返しは、指定した曜日に該当する日だけTaskが生成されることを確認する。
        // 2027-01-01は金曜日。月(1)・水(3)を指定すると、1/4(月)・1/6(水)・1/11(月)・1/13(水)の4件になる。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "recurringuser2");

        var createResponse = await client.PostAsJsonAsync("/api/recurring-tasks", new
        {
            title = "週2回のジム",
            recurrence_type = "Weekly",
            days_of_week = new[] { 1, 3 },
            start_date = "2027-01-01",
            end_date = "2027-01-14",
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4, created.GetProperty("generated_task_count").GetInt32());

        var tasksResponse = await client.GetAsync("/api/tasks");
        var tasks = await tasksResponse.Content.ReadFromJsonAsync<JsonElement>();
        var dueDates = tasks.EnumerateArray().Select(t => t.GetProperty("due_date").GetString()).OrderBy(d => d).ToList();
        Assert.Equal(new[] { "2027-01-04", "2027-01-06", "2027-01-11", "2027-01-13" }, dueDates);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateMonthlyRecurringTask_GeneratesOnlyMatchingDayOfMonth()
    {
        // 毎月(日付指定)の繰り返しは、該当する日付の月だけTaskが生成され、その日付が存在しない月
        // (例: 31日指定で2月)はスキップされることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "recurringuser3");

        var createResponse = await client.PostAsJsonAsync("/api/recurring-tasks", new
        {
            title = "家賃の支払い",
            recurrence_type = "Monthly",
            day_of_month = 31,
            start_date = "2027-01-01",
            end_date = "2027-03-31",
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        // 1/31, 3/31 の2件。2月は31日が存在しないのでスキップされる。
        Assert.Equal(2, created.GetProperty("generated_task_count").GetInt32());

        var tasksResponse = await client.GetAsync("/api/tasks");
        var tasks = await tasksResponse.Content.ReadFromJsonAsync<JsonElement>();
        var dueDates = tasks.EnumerateArray().Select(t => t.GetProperty("due_date").GetString()).OrderBy(d => d).ToList();
        Assert.Equal(new[] { "2027-01-31", "2027-03-31" }, dueDates);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateRecurringTask_EndDateBeforeStartDate_Fails()
    {
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "recurringuser4");

        var response = await client.PostAsJsonAsync("/api/recurring-tasks", new
        {
            title = "不正な期間",
            recurrence_type = "Daily",
            start_date = "2027-01-10",
            end_date = "2027-01-01",
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateWeeklyRecurringTask_WithoutDaysOfWeek_Fails()
    {
        // 毎週を選んだのに曜日を1つも指定しないと422になることを確認する(必須項目)。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "recurringuser5");

        var response = await client.PostAsJsonAsync("/api/recurring-tasks", new
        {
            title = "曜日未指定",
            recurrence_type = "Weekly",
            start_date = "2027-01-01",
            end_date = "2027-01-31",
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteRecurringTask_CascadeDeletesGeneratedTasks()
    {
        // 繰り返し設定を削除すると、そこから生成された個々のTaskもまとめて削除されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "recurringuser6");

        var createResponse = await client.PostAsJsonAsync("/api/recurring-tasks", new
        {
            title = "削除予定の繰り返し",
            recurrence_type = "Daily",
            start_date = "2027-02-01",
            end_date = "2027-02-03",
        });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var recurringTaskId = created.GetProperty("id").GetInt32();

        var beforeDelete = await (await client.GetAsync("/api/tasks")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, beforeDelete.GetArrayLength());

        var deleteResponse = await client.DeleteAsync($"/api/recurring-tasks/{recurringTaskId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var afterDelete = await (await client.GetAsync("/api/tasks")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, afterDelete.GetArrayLength());
    }

    [Fact]
    public async System.Threading.Tasks.Task ListRecurringTasks_OnlyReturnsOwnEntries()
    {
        // 他人が作成した繰り返しタスク設定は一覧に出てこないことを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "recurringowner1");
        await client.PostAsJsonAsync("/api/recurring-tasks", new
        {
            title = "ownerの繰り返し",
            recurrence_type = "Daily",
            start_date = "2027-01-01",
            end_date = "2027-01-02",
        });

        await client.PostAsync("/api/auth/logout", null);
        await RegisterAndLoginAsync(client, "recurringintruder1");

        var listResponse = await client.GetAsync("/api/recurring-tasks");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, list.GetArrayLength());
    }
}
