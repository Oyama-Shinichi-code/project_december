using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// 案件管理機能のテスト。2026-12-21、ユーザー指示により「案件管理・社員マッチングシステム」の
/// 第一段階（案件情報の登録・編集、必要スキルの設定）として追加。
/// 閲覧・追加・編集・削除のすべてを管理者のみに限定する（EquipmentControllerと異なり閲覧も含む）。
///
/// 管理者の確認には固定の初期管理者アカウント(master_admin)を使う（EquipmentTestsと同じ考え方）。
/// </summary>
public class ProjectTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    private const string InitialAdminPassword = "ChangeMe123!";

    public ProjectTests(CustomWebApplicationFactory factory)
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
    public async System.Threading.Tasks.Task CreateProject_RequiresLogin()
    {
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/projects", new { name = "新規Webシステム開発" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateProject_AsNonAdmin_Fails()
    {
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "projectuser1");

        var response = await client.PostAsJsonAsync("/api/projects", new { name = "新規Webシステム開発" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task ListProjects_AsNonAdmin_Fails()
    {
        // 案件管理画面は管理者のみ使える想定のため、一覧取得も一般メンバーには開放しない
        // （EquipmentControllerの一覧取得と違い、閲覧自体を管理者限定にしている点に注意）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "projectuser2");

        var response = await client.GetAsync("/api/projects");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateProject_AsAdmin_Succeeds()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var response = await client.PostAsJsonAsync("/api/projects", new
        {
            name = "新規Webシステム開発",
            client_name = "株式会社サンプル",
            description = "社内業務システムのリプレース案件",
            required_skills = new[]
            {
                new { name = "C#", required_level = (string?)"B" },
                new { name = "SQL Server", required_level = (string?)null },
            },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("新規Webシステム開発", created.GetProperty("name").GetString());
        Assert.Equal("株式会社サンプル", created.GetProperty("client_name").GetString());
        // ステータスを指定しなかった場合のデフォルトは「募集中」になる。
        Assert.Equal("Recruiting", created.GetProperty("status").GetString());
        var skills = created.GetProperty("required_skills");
        Assert.Equal(2, skills.GetArrayLength());
        Assert.Equal("C#", skills[0].GetProperty("name").GetString());
        Assert.Equal("B", skills[0].GetProperty("required_level").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateProject_ReplacesRequiredSkills()
    {
        // 必要スキルは「送られてきたら全件まるごと入れ替える」方式になっている
        // （DTOs/ProjectDtos.csのProjectUpdateRequestコメント参照）。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var createResponse = await client.PostAsJsonAsync("/api/projects", new
        {
            name = "案件A",
            required_skills = new[] { new { name = "Java", required_level = "A" } },
        });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = created.GetProperty("id").GetInt32();

        var updateResponse = await client.PatchAsJsonAsync($"/api/projects/{projectId}", new
        {
            status = "InProgress",
            required_skills = new[] { new { name = "Python", required_level = "C" } },
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("InProgress", updated.GetProperty("status").GetString());
        var skills = updated.GetProperty("required_skills");
        Assert.Equal(1, skills.GetArrayLength());
        Assert.Equal("Python", skills[0].GetProperty("name").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteProject_AsAdmin_Succeeds()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var createResponse = await client.PostAsJsonAsync("/api/projects", new { name = "削除予定の案件" });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = created.GetProperty("id").GetInt32();

        var deleteResponse = await client.DeleteAsync($"/api/projects/{projectId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getResponse = await client.GetAsync($"/api/projects/{projectId}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAssignment_AsAdmin_Succeeds()
    {
        // メンバーを登録しておき、管理者がそのメンバーを案件にアサインできることを確認する
        // （2026-12-21、ユーザー指示により「案件への社員アサイン」機能として追加）。
        var memberClient = CreateClientWithCookies();
        var registerResponse = await memberClient.PostAsJsonAsync("/api/auth/register", new { username = "assign_target1", password = "password123" });
        var registered = await registerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var memberId = registered.GetProperty("id").GetInt32();

        var adminClient = CreateClientWithCookies();
        await LoginAsAdminAsync(adminClient);

        var createProjectResponse = await adminClient.PostAsJsonAsync("/api/projects", new { name = "アサイン対象案件" });
        var createdProject = await createProjectResponse.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = createdProject.GetProperty("id").GetInt32();

        var assignResponse = await adminClient.PostAsJsonAsync($"/api/projects/{projectId}/assignments", new
        {
            user_id = memberId,
            start_date = "2027-01-01",
        });

        Assert.Equal(HttpStatusCode.Created, assignResponse.StatusCode);
        var assigned = await assignResponse.Content.ReadFromJsonAsync<JsonElement>();
        var assignments = assigned.GetProperty("assignments");
        Assert.Equal(1, assignments.GetArrayLength());
        Assert.Equal("assign_target1", assignments[0].GetProperty("username").GetString());
        Assert.Equal("2027-01-01", assignments[0].GetProperty("start_date").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateAssignment_AsNonAdmin_Fails()
    {
        var adminClient = CreateClientWithCookies();
        await LoginAsAdminAsync(adminClient);
        var createProjectResponse = await adminClient.PostAsJsonAsync("/api/projects", new { name = "アサイン対象案件2" });
        var createdProject = await createProjectResponse.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = createdProject.GetProperty("id").GetInt32();

        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "projectuser3");

        var response = await client.PostAsJsonAsync($"/api/projects/{projectId}/assignments", new { user_id = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteAssignment_AsAdmin_RemovesIt()
    {
        var memberClient = CreateClientWithCookies();
        var registerResponse = await memberClient.PostAsJsonAsync("/api/auth/register", new { username = "assign_target2", password = "password123" });
        var registered = await registerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var memberId = registered.GetProperty("id").GetInt32();

        var adminClient = CreateClientWithCookies();
        await LoginAsAdminAsync(adminClient);

        var createProjectResponse = await adminClient.PostAsJsonAsync("/api/projects", new { name = "アサイン解除対象案件" });
        var createdProject = await createProjectResponse.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = createdProject.GetProperty("id").GetInt32();

        var assignResponse = await adminClient.PostAsJsonAsync($"/api/projects/{projectId}/assignments", new { user_id = memberId });
        var assigned = await assignResponse.Content.ReadFromJsonAsync<JsonElement>();
        var assignmentId = assigned.GetProperty("assignments")[0].GetProperty("id").GetInt32();

        var deleteResponse = await adminClient.DeleteAsync($"/api/projects/{projectId}/assignments/{assignmentId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getResponse = await adminClient.GetAsync($"/api/projects/{projectId}");
        var afterDelete = await getResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, afterDelete.GetProperty("assignments").GetArrayLength());
    }

    // ここから、2026-12-23に追加したマッチング度算出機能（GET /api/projects/{id}/matches）のテスト。
    // アルゴリズムの詳細な境界値（レベル不足時の部分点計算など）はProjectMatchCalculatorTests側で検証し、
    // ここではAPIとしての疎通・権限チェック・社員ごとの結果が正しく返るかを確認する。

    [Fact]
    public async System.Threading.Tasks.Task GetProjectMatches_RequiresLogin()
    {
        var client = CreateClientWithCookies();

        var response = await client.GetAsync("/api/projects/1/matches");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task GetProjectMatches_AsNonAdmin_Fails()
    {
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "matchuser_nonadmin");

        var response = await client.GetAsync("/api/projects/1/matches");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task GetProjectMatches_UnknownProject_ReturnsNotFound()
    {
        var adminClient = CreateClientWithCookies();
        await LoginAsAdminAsync(adminClient);

        var response = await adminClient.GetAsync("/api/projects/999999/matches");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task GetProjectMatches_ReturnsPercentagePerUser_SortedDescending()
    {
        // 案件: C#(必要B)のみが必要スキル。
        // ユーザーA: C#をAレベルで保有 → 必要レベル超過なので100%。
        // ユーザーB: C#を保有していない → 0%。
        // 結果は降順（A, Bの順）で返ることを確認する。
        var userAClient = CreateClientWithCookies();
        var registerA = await userAClient.PostAsJsonAsync("/api/auth/register", new { username = "match_userA", password = "password123" });
        var registeredA = await registerA.Content.ReadFromJsonAsync<JsonElement>();
        var userAId = registeredA.GetProperty("id").GetInt32();
        await userAClient.PostAsJsonAsync("/api/auth/login", new { username = "match_userA", password = "password123" });
        await userAClient.PutAsJsonAsync("/api/profile", new
        {
            skills = new[] { new { category = "開発言語", name = "C#", level = "A" } },
        });

        var userBClient = CreateClientWithCookies();
        var registerB = await userBClient.PostAsJsonAsync("/api/auth/register", new { username = "match_userB", password = "password123" });
        var registeredB = await registerB.Content.ReadFromJsonAsync<JsonElement>();
        var userBId = registeredB.GetProperty("id").GetInt32();

        var adminClient = CreateClientWithCookies();
        await LoginAsAdminAsync(adminClient);
        var createProjectResponse = await adminClient.PostAsJsonAsync("/api/projects", new
        {
            name = "マッチング度確認案件",
            required_skills = new[] { new { name = "C#", required_level = "B" } },
        });
        var createdProject = await createProjectResponse.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = createdProject.GetProperty("id").GetInt32();

        var response = await adminClient.GetAsync($"/api/projects/{projectId}/matches");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var matches = await response.Content.ReadFromJsonAsync<JsonElement>();
        var matchList = matches.EnumerateArray().ToList();

        var matchA = matchList.First(m => m.GetProperty("user_id").GetInt32() == userAId);
        var matchB = matchList.First(m => m.GetProperty("user_id").GetInt32() == userBId);
        Assert.Equal(100, matchA.GetProperty("match_percentage").GetInt32());
        Assert.Equal(0, matchB.GetProperty("match_percentage").GetInt32());

        // 降順で並んでいること（match_percentageが前の要素以下であること）を確認。
        var percentages = matchList.Select(m => m.GetProperty("match_percentage").GetInt32()).ToList();
        for (var i = 1; i < percentages.Count; i++)
        {
            Assert.True(percentages[i - 1] >= percentages[i]);
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task GetProjectMatches_ProjectWithNoRequiredSkills_Returns100ForEveryone()
    {
        var memberClient = CreateClientWithCookies();
        await RegisterAndLoginAsync(memberClient, "match_noskill_user");

        var adminClient = CreateClientWithCookies();
        await LoginAsAdminAsync(adminClient);
        var createProjectResponse = await adminClient.PostAsJsonAsync("/api/projects", new { name = "スキル不問案件" });
        var createdProject = await createProjectResponse.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = createdProject.GetProperty("id").GetInt32();

        var response = await adminClient.GetAsync($"/api/projects/{projectId}/matches");
        var matches = await response.Content.ReadFromJsonAsync<JsonElement>();

        foreach (var match in matches.EnumerateArray())
        {
            Assert.Equal(100, match.GetProperty("match_percentage").GetInt32());
        }
    }
}
