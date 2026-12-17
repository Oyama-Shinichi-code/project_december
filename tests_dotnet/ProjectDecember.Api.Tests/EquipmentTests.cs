using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// 社内設備・備品管理機能のテスト。2026-12-17、ユーザー指示により追加。
/// 備品は「共用設備（IsRentable=false）」と「個人貸与備品（IsRentable=true）」の2種類があり、
/// 追加・編集・削除は管理者のみ、閲覧は全ユーザー、借りる/返却は本人のみ行える。
///
/// 管理者の確認には固定の初期管理者アカウント(master_admin)を使う（AdminTestsと同じ考え方）。
/// 注意: このテストクラスも他のテストクラスと同じCustomWebApplicationFactoryをIClassFixtureで
/// 共有するため、同じインメモリDBを複数のテストメソッドで使い回す。テストメソッドごとに
/// 一意なユーザー名を使うことでデータの衝突を避けている。
/// </summary>
public class EquipmentTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    // テスト実行環境でもProgram.csのシード処理が読む設定値と合わせる（AdminTests参照）。
    private const string InitialAdminPassword = "ChangeMe123!";

    public EquipmentTests(CustomWebApplicationFactory factory)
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
    public async System.Threading.Tasks.Task CreateEquipment_RequiresLogin()
    {
        var client = CreateClientWithCookies();

        var response = await client.PostAsJsonAsync("/api/equipment", new { name = "冷蔵庫", is_rentable = false });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateEquipment_AsNonAdmin_Fails()
    {
        // 一般メンバーは備品を追加できない（403）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "equipmentuser1");

        var response = await client.PostAsJsonAsync("/api/equipment", new { name = "冷蔵庫", is_rentable = false });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateEquipment_AsAdmin_Succeeds()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var response = await client.PostAsJsonAsync("/api/equipment", new
        {
            name = "冷蔵庫",
            is_rentable = false,
            location = "3階 休憩室",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("冷蔵庫", created.GetProperty("name").GetString());
        Assert.False(created.GetProperty("is_rentable").GetBoolean());
        // 状態を指定せずに共用設備(is_rentable=false)を登録した場合、デフォルトは「使用中」になる
        // （2026-12-17、ユーザー指示により追加。共用設備は登録時点で既にみんなが使う状態にあるため）。
        Assert.Equal("InUse", created.GetProperty("status").GetString());
        Assert.Equal("3階 休憩室", created.GetProperty("location").GetString());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("current_borrower_id").ValueKind);
    }

    [Fact]
    public async System.Threading.Tasks.Task CreateEquipment_RentableWithoutStatus_DefaultsToUnused()
    {
        // 状態を指定せずに個人貸与備品(is_rentable=true)を登録した場合、デフォルトは「未使用」になる
        // （共用設備とは異なり、登録時点ではまだ誰も借りていない状態のため。2026-12-17、ユーザー指示により追加）。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);

        var response = await client.PostAsJsonAsync("/api/equipment", new
        {
            name = "サブモニター",
            is_rentable = true,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Unused", created.GetProperty("status").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task ListEquipment_VisibleToNonAdminUsers()
    {
        // 一覧の閲覧は一般メンバーでも可能(ユーザー指示により決定)。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        await client.PostAsJsonAsync("/api/equipment", new { name = "電子レンジ", is_rentable = false });
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser2");
        var listResponse = await client.GetAsync("/api/equipment");

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(list.GetArrayLength() >= 1);
    }

    [Fact]
    public async System.Threading.Tasks.Task BorrowAndReturnRentableEquipment_Succeeds()
    {
        // 個人貸与備品(IsRentable=true)は、一般メンバーが自分で借りる/返却できる。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "サブモニター", is_rentable = true });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser3");

        var borrowResponse = await client.PostAsync($"/api/equipment/{equipmentId}/borrow", null);
        Assert.Equal(HttpStatusCode.OK, borrowResponse.StatusCode);
        var borrowed = await borrowResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("equipmentuser3", borrowed.GetProperty("current_borrower_username").GetString());

        var returnResponse = await client.PostAsync($"/api/equipment/{equipmentId}/return", null);
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);
        var returned = await returnResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, returned.GetProperty("current_borrower_id").ValueKind);
    }

    [Fact]
    public async System.Threading.Tasks.Task BorrowEquipment_AutomaticallySwitchesStatusToInUse()
    {
        // 「未使用」状態の備品を借りると、状態が自動的に「使用中(InUse)」に切り替わることを確認する。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "ノートPC", is_rentable = true });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();

        await client.PatchAsync($"/api/equipment/{equipmentId}", JsonContent.Create(new { status = "Unused" }));
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser12");
        var borrowResponse = await client.PostAsync($"/api/equipment/{equipmentId}/borrow", null);

        Assert.Equal(HttpStatusCode.OK, borrowResponse.StatusCode);
        var borrowed = await borrowResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("InUse", borrowed.GetProperty("status").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task BorrowEquipment_AlreadyBorrowedByOther_Fails()
    {
        // 既に誰かが借りている備品は、別のユーザーが借りようとすると422エラーになる。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "袖机", is_rentable = true });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser4");
        await client.PostAsync($"/api/equipment/{equipmentId}/borrow", null);
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser5");
        var secondBorrowResponse = await client.PostAsync($"/api/equipment/{equipmentId}/borrow", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, secondBorrowResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task BorrowSharedEquipment_Fails()
    {
        // 共用設備(IsRentable=false)は「借りる」操作自体ができない(422)。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "電子レンジ2", is_rentable = false });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser6");
        var borrowResponse = await client.PostAsync($"/api/equipment/{equipmentId}/borrow", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, borrowResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task ReturnEquipment_ByNonBorrower_Fails()
    {
        // 自分が借りていない備品は返却できない(他人の貸出を勝手に解除できないようにするため)。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "パソコン", is_rentable = true });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser7");
        await client.PostAsync($"/api/equipment/{equipmentId}/borrow", null);
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser8");
        var returnResponse = await client.PostAsync($"/api/equipment/{equipmentId}/return", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, returnResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateEquipment_Status_AsAdmin_Succeeds()
    {
        // 管理者は備品の状態(故障中等)を更新できる。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "プリンター", is_rentable = false });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();

        var updateResponse = await client.PatchAsync($"/api/equipment/{equipmentId}", JsonContent.Create(new { status = "Broken" }));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Broken", updated.GetProperty("status").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateEquipment_AsNonAdmin_Fails()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "モニター", is_rentable = true });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser9");
        var updateResponse = await client.PatchAsync($"/api/equipment/{equipmentId}", JsonContent.Create(new { status = "Broken" }));

        Assert.Equal(HttpStatusCode.Forbidden, updateResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteEquipment_AsAdmin_Succeeds()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "削除予定の備品", is_rentable = false });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();

        var deleteResponse = await client.DeleteAsync($"/api/equipment/{equipmentId}");

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task DeleteEquipment_AsNonAdmin_Fails()
    {
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "削除テスト備品", is_rentable = false });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser10");
        var deleteResponse = await client.DeleteAsync($"/api/equipment/{equipmentId}");

        Assert.Equal(HttpStatusCode.Forbidden, deleteResponse.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateEquipment_ChangeToSharedWhileBorrowed_ClearsBorrower()
    {
        // レンタル品を共用設備に変更すると、借りている人がいても自動的に解消される
        // (共用設備は「誰かが占有する」概念自体が無いため)。
        var client = CreateClientWithCookies();
        await LoginAsAdminAsync(client);
        var createResponse = await client.PostAsJsonAsync("/api/equipment", new { name = "一時的なレンタル品", is_rentable = true });
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var equipmentId = created.GetProperty("id").GetInt32();
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "equipmentuser11");
        await client.PostAsync($"/api/equipment/{equipmentId}/borrow", null);
        await client.PostAsync("/api/auth/logout", null);

        await LoginAsAdminAsync(client);
        var updateResponse = await client.PatchAsync($"/api/equipment/{equipmentId}", JsonContent.Create(new { is_rentable = false }));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(updated.GetProperty("is_rentable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("current_borrower_id").ValueKind);
    }
}
