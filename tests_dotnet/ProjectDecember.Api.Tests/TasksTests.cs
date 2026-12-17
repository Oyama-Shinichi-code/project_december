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

    [Fact]
    public async System.Threading.Tasks.Task CompletedTasksSinkToBottomAndRestorePositionWhenUndone()
    {
        // 「完了」にしたタスクは一覧の下（完了済みグループ）に移動し、
        // 「未完了」に戻すと元の並び順（期限日順）の位置に自然に戻ることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "sortuser2");

        var createEarly = await client.PostAsJsonAsync("/api/tasks", new { title = "早い期限", due_date = "2026-12-01" });
        var earlyId = (await createEarly.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        await client.PostAsJsonAsync("/api/tasks", new { title = "遅い期限", due_date = "2026-12-31" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "期限なしタスク" });

        async System.Threading.Tasks.Task<string[]> GetTitlesAsync()
        {
            var listResponse = await client.GetAsync("/api/tasks");
            var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
            return tasks.EnumerateArray().Select(t => t.GetProperty("title").GetString()!).ToArray();
        }

        // 最も早い期限のタスクを完了にすると、一覧の末尾（完了済みグループ）に移動する。
        await client.PatchAsync($"/api/tasks/{earlyId}", JsonContent.Create(new { is_done = true }));
        Assert.Equal(new[] { "遅い期限", "期限なしタスク", "早い期限" }, await GetTitlesAsync());

        // 未完了に戻すと、期限日順での元の位置（先頭）に戻る。
        await client.PatchAsync($"/api/tasks/{earlyId}", JsonContent.Create(new { is_done = false }));
        Assert.Equal(new[] { "早い期限", "遅い期限", "期限なしタスク" }, await GetTitlesAsync());
    }

    [Fact]
    public async System.Threading.Tasks.Task TitleExceedingDisplayWidthIsRejected()
    {
        // タイトルの上限は「表示幅」30（全角=2, 半角=1換算。2026-12-16、ユーザー指示により
        // 単純な文字数制限（15文字固定）から変更）。全角だけなら従来通り15文字、
        // 半角を混ぜればその分多く（半角のみなら30文字まで）入力できることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "titlelimituser1");

        // 全角16文字（表示幅32）は上限超過で422エラーになる。
        var tooLongFullWidthTitle = new string('あ', 16);
        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = tooLongFullWidthTitle });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, createResponse.StatusCode);

        // 全角15文字（表示幅30）ちょうどなら作成できる。
        var exactlyFifteenFullWidthTitle = new string('あ', 15);
        var okCreateResponse = await client.PostAsJsonAsync("/api/tasks", new { title = exactlyFifteenFullWidthTitle });
        Assert.Equal(HttpStatusCode.Created, okCreateResponse.StatusCode);
        var createdTask = await okCreateResponse.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = createdTask.GetProperty("id").GetInt32();

        // 半角30文字（表示幅30）ちょうどなら、全角15文字より文字数は多いが作成できる。
        var exactlyThirtyHalfWidthTitle = new string('a', 30);
        var okHalfWidthResponse = await client.PostAsJsonAsync("/api/tasks", new { title = exactlyThirtyHalfWidthTitle });
        Assert.Equal(HttpStatusCode.Created, okHalfWidthResponse.StatusCode);

        // 半角31文字（表示幅31）は上限超過で422エラーになる。
        var tooLongHalfWidthTitle = new string('a', 31);
        var tooLongHalfWidthResponse = await client.PostAsJsonAsync("/api/tasks", new { title = tooLongHalfWidthTitle });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLongHalfWidthResponse.StatusCode);

        // 更新時（PATCH）でも同様に表示幅超過は422エラーになる。
        var updateResponse = await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { title = tooLongFullWidthTitle }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, updateResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateTask_DefaultsToMediumPriority()
    {
        // 優先度を指定せずにタスクを作成すると、デフォルトの「Medium」（中）になることを確認する
        // （2026-12-17、ユーザー指示により優先度機能を追加）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "priorityuser1");

        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "優先度未指定のタスク" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("Medium", created.GetProperty("priority").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateTask_WithExplicitPriority()
    {
        // 優先度を明示的に指定して作成すると、その値がそのまま反映されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "priorityuser2");

        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "優先度高のタスク", priority = "High" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("High", created.GetProperty("priority").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateTask_ChangesPriority()
    {
        // 優先度をPATCHで変更できることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "priorityuser3");

        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "優先度を変更するタスク" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = created.GetProperty("id").GetInt32();

        var updateResponse = await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { priority = "Low" }));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("Low", updated.GetProperty("priority").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateTask_RejectsInvalidPriority()
    {
        // "high"/"medium"/"low"以外の文字列が送られてきた場合は422エラーになることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "priorityuser4");

        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "不正な優先度のテスト" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = created.GetProperty("id").GetInt32();

        var updateResponse = await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { priority = "invalid" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, updateResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task TasksAreListedInPriorityOrderWithinSameCompletionState()
    {
        // 同じ完了状態（未完了）の中では、優先度が高いものほど先に並ぶことを確認する
        // （完了状態→優先度→期限日の順。2026-12-17、ユーザー指示により優先度機能を追加した際に決定）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "priorityuser5");

        await client.PostAsJsonAsync("/api/tasks", new { title = "優先度低", priority = "Low", due_date = "2026-12-01" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "優先度高", priority = "High", due_date = "2026-12-31" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "優先度中", priority = "Medium", due_date = "2026-12-15" });

        var listResponse = await client.GetAsync("/api/tasks");
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var titles = tasks.EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToArray();

        // 期限日では「優先度低」が一番早いが、優先度ソートが期限日より優先されるため、
        // 優先度の高い順（高→中→低）に並ぶ。
        Assert.Equal(new[] { "優先度高", "優先度中", "優先度低" }, titles);
    }

    [Fact]
    public async System.Threading.Tasks.Task ListTasks_FilteredByPriority_ReturnsOnlyMatchingTasks()
    {
        // ?priority=... を指定すると、その優先度のタスクだけに絞り込まれることを確認する
        // （2026-12-17、ユーザー指示により優先度での絞り込み機能を追加）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "priorityuser6");

        await client.PostAsJsonAsync("/api/tasks", new { title = "高のタスク", priority = "High" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "中のタスクA", priority = "Medium" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "中のタスクB", priority = "Medium" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "低のタスク", priority = "Low" });

        var listResponse = await client.GetAsync("/api/tasks?priority=Medium");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var titles = tasks.EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToArray();

        Assert.Equal(new[] { "中のタスクA", "中のタスクB" }, titles);
    }

    [Fact]
    public async System.Threading.Tasks.Task ListTasks_FilteredBySearch_MatchesTitleOrDescription()
    {
        // ?search=... を指定すると、タイトル・詳細のどちらかに検索語を含むタスクだけに
        // 絞り込まれることを確認する（2026-12-17、ユーザー指示によりキーワード検索機能を追加）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "searchuser1");

        await client.PostAsJsonAsync("/api/tasks", new { title = "買い物リストを作る", description = "牛乳とパン" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "掃除をする", description = "買い物袋を片付ける" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "読書", description = "図書館で借りた本を読む" });

        var listResponse = await client.GetAsync("/api/tasks?search=買い物");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var titles = tasks.EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToArray();

        // タイトルに「買い物」を含む「買い物リストを作る」と、詳細に「買い物」を含む「掃除をする」の
        // 両方がヒットする（タイトル・詳細のどちらかに一致すればよいため）。
        Assert.Equal(new[] { "買い物リストを作る", "掃除をする" }, titles);
    }

    [Fact]
    public async System.Threading.Tasks.Task ListTasks_FilteredBySearch_IsCaseInsensitive()
    {
        // 検索は大文字小文字を区別しないことを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "searchuser2");

        await client.PostAsJsonAsync("/api/tasks", new { title = "Buy Milk" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "読書" });

        var listResponse = await client.GetAsync("/api/tasks?search=milk");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var titles = tasks.EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToArray();

        Assert.Equal(new[] { "Buy Milk" }, titles);
    }

    [Fact]
    public async System.Threading.Tasks.Task ListTasks_SearchCombinedWithPriorityFilter_AppliesBothConditions()
    {
        // 検索キーワードとpriorityフィルターを同時に指定した場合、両方の条件を満たす
        // タスクだけが返ることを確認する（AND条件）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "searchuser3");

        await client.PostAsJsonAsync("/api/tasks", new { title = "買い物に行く", priority = "High" });
        await client.PostAsJsonAsync("/api/tasks", new { title = "買い物の予算を決める", priority = "Low" });

        var listResponse = await client.GetAsync("/api/tasks?search=買い物&priority=High");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var titles = tasks.EnumerateArray().Select(t => t.GetProperty("title").GetString()).ToArray();

        Assert.Equal(new[] { "買い物に行く" }, titles);
    }
}
