using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// タスク管理機能（作成・一覧・更新・削除）のテスト。
/// Python版 tests/test_tasks.py の仕様をそのままxUnitへ移植したもの。
/// 「他人のタスクにはアクセスできない」というアクセス制御の確認も含む。
///
/// 注意: このテストクラスはAuthTestsと同じCustomWebApplicationFactoryを
/// IClassFixtureで共有するため、同じインメモリDBを複数のテストメソッドで使い回す。
/// Python版の pytest fixture（テストごとに新しいDB）とは分離方式が異なるため、
/// テストメソッドごとに一意なユーザー名を使うことでデータの衝突を避けている
/// （例えば全テストで同じ "taskuser" を使うと、1件目のテストで作ったタスクが
/// 2件目のテストの一覧取得に紛れ込んでテストが不安定になる）。
/// </summary>
public class TasksTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public TasksTests(CustomWebApplicationFactory factory)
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

    /// <summary>テスト用のヘルパーメソッド。ユーザー登録とログインをまとめて行う。</summary>
    private static async System.Threading.Tasks.Task RegisterAndLoginAsync(HttpClient client, string username, string password = "password123")
    {
        await client.PostAsJsonAsync("/api/auth/register", new { username, password });
        await client.PostAsJsonAsync("/api/auth/login", new { username, password });
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateTask_RequiresLogin()
    {
        // 未ログイン状態でタスクを作成しようとすると401になることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/tasks", new { title = "ログイン前のタスク" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAndListTask()
    {
        // タスクを作成し、一覧に反映されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "taskuser1");

        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "買い物に行く", description = "牛乳を買う" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("買い物に行く", created.GetProperty("title").GetString());
        Assert.False(created.GetProperty("is_done").GetBoolean());

        var listResponse = await client.GetAsync("/api/tasks");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, tasks.GetArrayLength());
        Assert.Equal("買い物に行く", tasks[0].GetProperty("title").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateTask_MarksAsDone()
    {
        // タスクの完了フラグを更新でき、タイトル等の他の項目は変わらないことを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "taskuser2");
        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "完了予定のタスク" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = created.GetProperty("id").GetInt32();

        var updateResponse = await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { is_done = true }));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(updated.GetProperty("is_done").GetBoolean());
        // タイトルは更新対象に含めていないので変化しないはず。
        Assert.Equal("完了予定のタスク", updated.GetProperty("title").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateTask_EditsTitleDescriptionAndDueDate()
    {
        // タイトル・詳細・期限を編集すると、その内容がそのまま反映されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "taskuser3");
        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "元のタイトル" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = created.GetProperty("id").GetInt32();

        var updateResponse = await client.PatchAsync(
            $"/api/tasks/{taskId}",
            JsonContent.Create(new { title = "新しいタイトル", description = "詳細を追加", due_date = "2026-12-20" }));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("新しいタイトル", updated.GetProperty("title").GetString());
        Assert.Equal("詳細を追加", updated.GetProperty("description").GetString());
        Assert.Equal("2026-12-20", updated.GetProperty("due_date").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteTask()
    {
        // タスクを削除すると一覧から消えることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "taskuser4");
        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "削除予定のタスク" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = created.GetProperty("id").GetInt32();

        var deleteResponse = await client.DeleteAsync($"/api/tasks/{taskId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var listResponse = await client.GetAsync("/api/tasks");
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, tasks.GetArrayLength());
    }

    [Fact]
    public async System.Threading.Tasks.Task UserCannotAccessOtherUsersTask()
    {
        // 別ユーザーが作成したタスクには、IDを指定してもアクセス（更新・削除）できないことを確認する。
        // 要件定義書の「他ユーザーのタスクは参照・操作できない」を担保する最重要テスト。
        var client = CreateClientWithCookies();

        // ユーザー1がタスクを作成する。
        await RegisterAndLoginAsync(client, "owner1");
        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "ownerのタスク" });
        var task = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = task.GetProperty("id").GetInt32();

        // ユーザー2としてログインし直す（ログアウトしてから別ユーザーでログイン）。
        await client.PostAsync("/api/auth/logout", null);
        await RegisterAndLoginAsync(client, "intruder1");

        // ユーザー2から見ると、ユーザー1のタスク一覧には何も見えないはず。
        var listResponse = await client.GetAsync("/api/tasks");
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, tasks.GetArrayLength());

        // ユーザー2がユーザー1のタスクを更新・削除しようとしても404になるべき（存在を教えない）。
        var updateResponse = await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { is_done = true }));
        Assert.Equal(HttpStatusCode.NotFound, updateResponse.StatusCode);

        var deleteResponse = await client.DeleteAsync($"/api/tasks/{taskId}");
        Assert.Equal(HttpStatusCode.NotFound, deleteResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task TasksAreListedInDueDateOrderWithUnsetDatesLast()
    {
        // タスク一覧は期限日の昇順に並び、期限未設定のタスクは常に最後に表示されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "sortuser1");

        await client.PostAsJsonAsync("/api/tasks", new { title = "期限なしタスク" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "遅い期限", due_date = "2026-12-31" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "早い期限", due_date = "2026-12-01" });

        var listResponse = await client.GetAsync("/api/tasks");
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var titles = tasks.EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToArray();

        Assert.Equal(new[] { "早い期限", "遅い期限", "期限なしタスク" }, titles);
    }
}
