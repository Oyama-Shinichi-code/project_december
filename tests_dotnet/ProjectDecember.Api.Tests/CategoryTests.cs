using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// タスクのカテゴリー機能（カテゴリーの作成・一覧取得、タスクへの紐付け、カテゴリーによる絞り込み）のテスト。
///
/// 注意: このテストクラスもAuthTests/TasksTestsと同じCustomWebApplicationFactoryを
/// IClassFixtureで共有するため、同じインメモリDBを複数のテストメソッドで使い回す。
/// テストメソッドごとに一意なユーザー名を使うことでデータの衝突を避けている。
/// </summary>
public class CategoryTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public CategoryTests(CustomWebApplicationFactory factory)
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
    public async System.Threading.Tasks.Task CreateCategory_RequiresLogin()
    {
        // 未ログイン状態でカテゴリーを作成しようとすると401になることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/categories", new { name = "仕事" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAndListCategory()
    {
        // カテゴリーを作成し、一覧に反映されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "categoryuser1");

        var createResponse = await client.PostAsJsonAsync("/api/categories", new { name = "仕事" });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("仕事", created.GetProperty("name").GetString());

        var listResponse = await client.GetAsync("/api/categories");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var categories = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, categories.GetArrayLength());
        Assert.Equal("仕事", categories[0].GetProperty("name").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateCategory_DuplicateNameForSameUser_Fails()
    {
        // 同じユーザー内で同名のカテゴリーを重複登録しようとすると400になることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "categoryuser2");

        await client.PostAsJsonAsync("/api/categories", new { name = "プライベート" });
        var duplicateResponse = await client.PostAsJsonAsync("/api/categories", new { name = "プライベート" });

        Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateTask_WithCategoryId_AttachesCategory()
    {
        // タスク作成時に既存のカテゴリーIDを指定すると、そのカテゴリーに紐づくことを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "categoryuser3");

        var categoryResponse = await client.PostAsJsonAsync("/api/categories", new { name = "買い物" });
        var category = await categoryResponse.Content.ReadFromJsonAsync<JsonElement>();
        var categoryId = category.GetProperty("id").GetInt32();

        var taskResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "牛乳を買う", category_id = categoryId });
        Assert.Equal(HttpStatusCode.Created, taskResponse.StatusCode);
        var task = await taskResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(categoryId, task.GetProperty("category_id").GetInt32());
        Assert.Equal("買い物", task.GetProperty("category_name").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateTask_WithOtherUsersCategoryId_Fails()
    {
        // 他人が作成したカテゴリーIDを指定してタスクを作ろうとすると422エラーになることを確認する
        // （他人のカテゴリーに勝手にタスクを紐付けられないようにするための保護）。
        var client = CreateClientWithCookies();

        await RegisterAndLoginAsync(client, "categoryowner1");
        var categoryResponse = await client.PostAsJsonAsync("/api/categories", new { name = "ownerの仕事" });
        var category = await categoryResponse.Content.ReadFromJsonAsync<JsonElement>();
        var categoryId = category.GetProperty("id").GetInt32();

        await client.PostAsync("/api/auth/logout", null);
        await RegisterAndLoginAsync(client, "categoryintruder1");

        var taskResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "他人のカテゴリーを指定", category_id = categoryId });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, taskResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task ListTasks_FilteredByCategoryId_ReturnsOnlyMatchingTasks()
    {
        // category_id クエリパラメータで絞り込むと、そのカテゴリーのタスクだけが返ることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "categoryuser4");

        var workCategoryResponse = await client.PostAsJsonAsync("/api/categories", new { name = "仕事" });
        var workCategory = await workCategoryResponse.Content.ReadFromJsonAsync<JsonElement>();
        var workCategoryId = workCategory.GetProperty("id").GetInt32();

        await client.PostAsJsonAsync("/api/tasks", new { title = "仕事のタスク", category_id = workCategoryId });
        await client.PostAsJsonAsync("/api/tasks", new { title = "未分類のタスク" });

        var filteredResponse = await client.GetAsync($"/api/tasks?category_id={workCategoryId}");
        Assert.Equal(HttpStatusCode.OK, filteredResponse.StatusCode);
        var filteredTasks = await filteredResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, filteredTasks.GetArrayLength());
        Assert.Equal("仕事のタスク", filteredTasks[0].GetProperty("title").GetString());

        var allResponse = await client.GetAsync("/api/tasks");
        var allTasks = await allResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, allTasks.GetArrayLength());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateTask_CategoryIdNull_UnsetsCategory()
    {
        // category_id に明示的にnullを送ると、タスクが未分類に戻ることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "categoryuser5");

        var categoryResponse = await client.PostAsJsonAsync("/api/categories", new { name = "趣味" });
        var category = await categoryResponse.Content.ReadFromJsonAsync<JsonElement>();
        var categoryId = category.GetProperty("id").GetInt32();

        var createResponse = await client.PostAsJsonAsync("/api/tasks", new { title = "カテゴリー付きタスク", category_id = categoryId });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = created.GetProperty("id").GetInt32();

        var updateResponse = await client.PatchAsync($"/api/tasks/{taskId}", JsonContent.Create(new { category_id = (int?)null }));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("category_id").ValueKind);
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("category_name").ValueKind);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteCategory_UnsetsCategoryOnTasksInsteadOfDeletingThem()
    {
        // カテゴリーを削除しても、そのカテゴリーに属していたタスク自体は消えず「未分類」に戻ることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "categoryuser6");

        var categoryResponse = await client.PostAsJsonAsync("/api/categories", new { name = "一時的なカテゴリー" });
        var category = await categoryResponse.Content.ReadFromJsonAsync<JsonElement>();
        var categoryId = category.GetProperty("id").GetInt32();

        await client.PostAsJsonAsync("/api/tasks", new { title = "紐づいていたタスク", category_id = categoryId });

        var deleteResponse = await client.DeleteAsync($"/api/categories/{categoryId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var listResponse = await client.GetAsync("/api/tasks");
        var tasks = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, tasks.GetArrayLength());
        Assert.Equal(JsonValueKind.Null, tasks[0].GetProperty("category_id").ValueKind);
    }
}
