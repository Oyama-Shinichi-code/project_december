using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// タスク統計機能（GET /api/stats/summary）のテスト。
/// 合計/完了/未完了数、優先度別内訳、週ごとの完了数の集計が正しいことを確認する。
///
/// 注意: TasksTestsと同様、IClassFixtureで同じインメモリDBを複数のテストメソッドで
/// 共有するため、テストメソッドごとに一意なユーザー名を使う。
/// </summary>
public class StatsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public StatsTests(CustomWebApplicationFactory factory)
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
    public async System.Threading.Tasks.Task GetSummary_RequiresLogin()
    {
        // 未ログイン状態で統計を取得しようとすると401になることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.GetAsync("/api/stats/summary");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task GetSummary_ReturnsTotalsAndPriorityBreakdown()
    {
        // 合計/完了/未完了数と、優先度別の内訳が正しく集計されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "statsuser1");

        var task1 = await client.PostAsJsonAsync("/api/tasks", new { title = "高のタスク", priority = "High" });
        var task1Id = (await task1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        await client.PostAsJsonAsync("/api/tasks", new { title = "中のタスク", priority = "Medium" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "低のタスク", priority = "Low" });

        // 1件だけ完了にしておく。
        await client.PatchAsync($"/api/tasks/{task1Id}", JsonContent.Create(new { is_done = true }));

        var response = await client.GetAsync("/api/stats/summary");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(3, summary.GetProperty("total_tasks").GetInt32());
        Assert.Equal(1, summary.GetProperty("completed_tasks").GetInt32());
        Assert.Equal(2, summary.GetProperty("incomplete_tasks").GetInt32());

        var breakdown = summary.GetProperty("priority_breakdown");
        Assert.Equal(1, breakdown.GetProperty("high").GetInt32());
        Assert.Equal(1, breakdown.GetProperty("medium").GetInt32());
        Assert.Equal(1, breakdown.GetProperty("low").GetInt32());
    }

    [Fact]
    public async System.Threading.Tasks.Task GetSummary_WeeklyCompletions_HasEightWeeksAndCountsTodaysCompletion()
    {
        // weekly_completionsが常に8週間分返り、今日完了にしたタスクが「今週」の件数に
        // カウントされることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "statsuser2");

        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "今日完了させるタスク" });
        var taskId = (await createResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { is_done = true }));

        var response = await client.GetAsync("/api/stats/summary");
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        var weeklyCompletions = summary.GetProperty("weekly_completions");

        // 常に8週間分（当該週を含む）が返る。
        Assert.Equal(8, weeklyCompletions.GetArrayLength());

        // 最後の要素が「今週」のはずなので、そこに1件カウントされている。
        var lastWeek = weeklyCompletions[weeklyCompletions.GetArrayLength() - 1];
        Assert.Equal(1, lastWeek.GetProperty("count").GetInt32());
    }

    [Fact]
    public async System.Threading.Tasks.Task GetSummary_UndoingCompletion_RemovesItFromWeeklyCount()
    {
        // 完了にしたタスクを未完了に戻すと、週ごとの完了数からも除外されることを確認する
        // （CompletedAtがnullに戻るため）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "statsuser3");

        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "完了にしてから取り消すタスク" });
        var taskId = (await createResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { is_done = true }));
        await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { is_done = false }));

        var response = await client.GetAsync("/api/stats/summary");
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        var weeklyCompletions = summary.GetProperty("weekly_completions");
        var lastWeek = weeklyCompletions[weeklyCompletions.GetArrayLength() - 1];

        Assert.Equal(0, lastWeek.GetProperty("count").GetInt32());
        Assert.Equal(0, summary.GetProperty("completed_tasks").GetInt32());
    }

    [Fact]
    public async System.Threading.Tasks.Task GetSummary_OnlyIncludesOwnTasks()
    {
        // 他ユーザーのタスクは統計に混ざらないことを確認する（アクセス制御の確認）。
        var clientA = CreateClientWithCookies();
        await RegisterAndLoginAsync(clientA, "statsuser4a");
        await clientA.PostAsJsonAsync("/api/tasks", new { title = "Aさんのタスク" });

        var clientB = CreateClientWithCookies();
        await RegisterAndLoginAsync(clientB, "statsuser4b");
        await clientB.PostAsJsonAsync("/api/tasks", new { title = "Bさんのタスク1" });
        await clientB.PostAsJsonAsync("/api/tasks", new { title = "Bさんのタスク2" });

        var response = await clientA.GetAsync("/api/stats/summary");
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(1, summary.GetProperty("total_tasks").GetInt32());
    }

    [Fact]
    public async System.Threading.Tasks.Task GetSummary_DeadlineBreakdown_ClassifiesTasksByDaysUntilDue()
    {
        // 未完了タスクが、期限までの日数に応じて「超過/本日/3日以内/1週間以内/それ以降」の
        // 5段階に正しく分類されることを確認する（2026-12-17、ユーザー指示により追加）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "statsuser5");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await client.PostAsJsonAsync("/api/tasks", new { title = "超過タスク", due_date = today.AddDays(-2).ToString("yyyy-MM-dd") });
        await client.PostAsJsonAsync("/api/tasks", new { title = "本日期限タスク", due_date = today.ToString("yyyy-MM-dd") });
        await client.PostAsJsonAsync("/api/tasks", new { title = "3日以内タスク", due_date = today.AddDays(3).ToString("yyyy-MM-dd") });
        await client.PostAsJsonAsync("/api/tasks", new { title = "1週間以内タスク", due_date = today.AddDays(7).ToString("yyyy-MM-dd") });
        await client.PostAsJsonAsync("/api/tasks", new { title = "それ以降タスク", due_date = today.AddDays(10).ToString("yyyy-MM-dd") });
        await client.PostAsJsonAsync("/api/tasks", new { title = "期限なしタスク" });

        var response = await client.GetAsync("/api/stats/summary");
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        var deadline = summary.GetProperty("deadline_breakdown");

        Assert.Equal(1, deadline.GetProperty("overdue").GetInt32());
        Assert.Equal(1, deadline.GetProperty("today").GetInt32());
        Assert.Equal(1, deadline.GetProperty("within3_days").GetInt32());
        Assert.Equal(1, deadline.GetProperty("within_week").GetInt32());
        // 「それ以降」には、期限10日後のタスクと期限なしタスクの両方が含まれる。
        Assert.Equal(2, deadline.GetProperty("later").GetInt32());
    }

    [Fact]
    public async System.Threading.Tasks.Task GetSummary_DeadlineBreakdown_OverdueAndTodayListsIncludeTaskTitles()
    {
        // 「超過」「本日」の2区分だけは、件数に加えて具体的なタスク名も一覧として返ることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "statsuser6");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await client.PostAsJsonAsync("/api/tasks", new { title = "超過タスクA", due_date = today.AddDays(-1).ToString("yyyy-MM-dd") });
        await client.PostAsJsonAsync("/api/tasks", new { title = "本日期限タスクA", due_date = today.ToString("yyyy-MM-dd") });
        await client.PostAsJsonAsync("/api/tasks", new { title = "来週のタスク", due_date = today.AddDays(7).ToString("yyyy-MM-dd") });

        var response = await client.GetAsync("/api/stats/summary");
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        var deadline = summary.GetProperty("deadline_breakdown");

        var overdueTitles = deadline.GetProperty("overdue_tasks").EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToArray();
        var todayTitles = deadline.GetProperty("today_tasks").EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToArray();

        Assert.Equal(new[] { "超過タスクA" }, overdueTitles);
        Assert.Equal(new[] { "本日期限タスクA" }, todayTitles);
    }

    [Fact]
    public async System.Threading.Tasks.Task GetSummary_DeadlineBreakdown_ExcludesCompletedTasks()
    {
        // 完了済みタスクは、期限が過ぎていても締め切り状況の集計対象外になることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "statsuser7");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var createResponse = await client.PostAsJsonAsync(
            "/api/tasks",
            new { title = "完了済みの超過タスク", due_date = today.AddDays(-5).ToString("yyyy-MM-dd") });
        var taskId = (await createResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { is_done = true }));

        var response = await client.GetAsync("/api/stats/summary");
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        var deadline = summary.GetProperty("deadline_breakdown");

        Assert.Equal(0, deadline.GetProperty("overdue").GetInt32());
        Assert.Empty(deadline.GetProperty("overdue_tasks").EnumerateArray());
    }
}
