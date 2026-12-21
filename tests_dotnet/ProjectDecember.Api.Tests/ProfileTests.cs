using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// プロフィール（スキルシート）機能のテスト。
///
/// 注意: 他のテストクラスと同じCustomWebApplicationFactoryを共有するため、
/// テストメソッドごとに一意なユーザー名を使ってデータの衝突を避けている。
/// </summary>
public class ProfileTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ProfileTests(CustomWebApplicationFactory factory)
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
    public async System.Threading.Tasks.Task GetProfile_RequiresLogin()
    {
        // 未ログイン状態でプロフィールを取得しようとすると401になることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.GetAsync("/api/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task GetProfile_BeforeAnySave_ReturnsEmptyProfile()
    {
        // 一度も保存していないユーザーでも、空のプロフィールが200で返ることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "profileuser1");

        var response = await client.GetAsync("/api/profile");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, body.GetProperty("full_name").ValueKind);
        Assert.Equal(0, body.GetProperty("skills").GetArrayLength());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateProfile_ThenGet_ReturnsSavedValues()
    {
        // 基本情報・スキル・資格・作業経歴を保存し、取得結果に反映されることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "profileuser2");

        var updateRequest = new
        {
            full_name = "山田太郎",
            furigana_name = "ヤマダタロウ",
            birth_date = "1990-05-10",
            address = "東京都",
            nearest_station = "新宿駅",
            minutes_from_nearest_station = 10,
            has_driving_license = true,
            car_ownership_status = "所持（通勤利用可）",
            skills = new[]
            {
                new { category = "開発言語", name = "C#", level = "B" },
            },
            certifications = new[]
            {
                new { acquired_date = "2015-04-01", name = "基本情報技術者" },
            },
            work_histories = new[]
            {
                new
                {
                    period_from = "2020-04-01",
                    period_to = (string?)null,
                    process = "3：詳細設計,4：製造工程",
                    role = "PL",
                    hardware_os_db = "Windows, SQL Server",
                    languages_and_tools = "C#, ASP.NET Core",
                },
            },
            educations = new[]
            {
                new { occurred_on = "2010-04-01", school_name = "XX高等学校", department = (string?)null, event_type = "入学" },
                new { occurred_on = "2013-04-01", school_name = "XX大学", department = (string?)"情報工学部 情報工学科", event_type = "入学" },
            },
            employments = new[]
            {
                new { occurred_on = "2015-04-01", company_name = "XX株式会社", event_type = "入社" },
            },
        };

        var updateResponse = await client.PutAsJsonAsync("/api/profile", updateRequest);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var getResponse = await client.GetAsync("/api/profile");
        var body = await getResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("山田太郎", body.GetProperty("full_name").GetString());
        Assert.Equal("ヤマダタロウ", body.GetProperty("furigana_name").GetString());
        Assert.Equal(10, body.GetProperty("minutes_from_nearest_station").GetInt32());
        Assert.True(body.GetProperty("has_driving_license").GetBoolean());
        Assert.Equal("所持（通勤利用可）", body.GetProperty("car_ownership_status").GetString());
        // 年齢はDBに保存せず生年月日から計算して返す。
        Assert.True(body.GetProperty("age").GetInt32() > 0);

        Assert.Equal(1, body.GetProperty("skills").GetArrayLength());
        Assert.Equal("C#", body.GetProperty("skills")[0].GetProperty("name").GetString());

        Assert.Equal(1, body.GetProperty("certifications").GetArrayLength());
        Assert.Equal("基本情報技術者", body.GetProperty("certifications")[0].GetProperty("name").GetString());

        Assert.Equal(1, body.GetProperty("work_histories").GetArrayLength());
        Assert.Equal("PL", body.GetProperty("work_histories")[0].GetProperty("role").GetString());

        Assert.Equal(2, body.GetProperty("educations").GetArrayLength());
        Assert.Equal("XX高等学校", body.GetProperty("educations")[0].GetProperty("school_name").GetString());
        Assert.Equal("入学", body.GetProperty("educations")[0].GetProperty("event_type").GetString());
        Assert.Equal("情報工学部 情報工学科", body.GetProperty("educations")[1].GetProperty("department").GetString());

        Assert.Equal(1, body.GetProperty("employments").GetArrayLength());
        Assert.Equal("XX株式会社", body.GetProperty("employments")[0].GetProperty("company_name").GetString());
        Assert.Equal("入社", body.GetProperty("employments")[0].GetProperty("event_type").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateProfile_Twice_ReplacesSkillsEntirely()
    {
        // 2回目の更新では、1回目に登録したスキルが残らず上書きされることを確認する
        // （「全件まとめて上書き」方式の検証）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "profileuser3");

        await client.PutAsJsonAsync("/api/profile", new
        {
            skills = new[] { new { category = "環境", name = "Windows", level = (string?)null } },
        });

        await client.PutAsJsonAsync("/api/profile", new
        {
            skills = new[] { new { category = "DB", name = "Oracle", level = (string?)null } },
        });

        var getResponse = await client.GetAsync("/api/profile");
        var body = await getResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(1, body.GetProperty("skills").GetArrayLength());
        Assert.Equal("Oracle", body.GetProperty("skills")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task Profile_IsIsolatedPerUser()
    {
        // 他人が保存したプロフィールが見えないことを確認する。
        var client = CreateClientWithCookies();

        await RegisterAndLoginAsync(client, "profileowner1");
        await client.PutAsJsonAsync("/api/profile", new { full_name = "所有者本人" });
        await client.PostAsync("/api/auth/logout", null);

        await RegisterAndLoginAsync(client, "profileintruder1");
        var response = await client.GetAsync("/api/profile");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(JsonValueKind.Null, body.GetProperty("full_name").ValueKind);
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateProfile_SelfPrOver1000Chars_Returns400WithFieldName()
    {
        // 自己PR（自由記述欄）が上限の1000文字を超えると400になり、
        // どの項目が原因か分かるエラーメッセージ（フィールド名付き）が返ることを確認する
        // （2026-12-17、「大量に入力すると保存に失敗するが原因が分からない」問題への対応として追加）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "profileuser_toolong");

        var response = await client.PutAsJsonAsync("/api/profile", new { self_pr = new string('あ', 1001) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty("self_pr", out _));
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateProfile_SelfPrExactly1000Chars_Succeeds()
    {
        // ちょうど1000文字（上限値）は保存できることを確認する（境界値テスト）。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "profileuser_exactlimit");

        var response = await client.PutAsJsonAsync("/api/profile", new { self_pr = new string('あ', 1000) });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task UpdateProfile_EmptyStringForNumberField_IsTreatedAsNull()
    {
        // 数値項目(minutes_from_nearest_station)に空文字列("")が送られても、
        // 400エラー（JSON value could not be converted to System.Nullable`1[System.Int32]）に
        // ならずnullとして扱われることを確認する。
        // 2026-12-17、ユーザー報告で実際にこのエラーが発生し、原因が画面から分からなかったため、
        // NullableIntLenientConverter（Converters/NullableIntLenientConverter.cs）で対策した。
        // PutAsJsonAsyncは匿名型のnull/数値しか送れないため、生のJSON文字列で直接リクエストする。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "profileuser_emptynum");

        var request = new HttpRequestMessage(HttpMethod.Put, "/api/profile")
        {
            Content = new StringContent("{\"minutes_from_nearest_station\": \"\"}", System.Text.Encoding.UTF8, "application/json"),
        };
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, body.GetProperty("minutes_from_nearest_station").ValueKind);
    }

    [Fact]
    public async System.Threading.Tasks.Task ExportExcel_RequiresLogin()
    {
        // 未ログイン状態でExcel出力しようとすると401になることを確認する。
        var client = CreateClientWithCookies();

        var response = await client.GetAsync("/api/profile/export/excel");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task ExportExcel_ReturnsXlsxContainingProfileDataButNotRequestFields()
    {
        // 自己PR・氏名などを含む出力項目がExcelシートに含まれる一方、
        // 本人希望記入欄（自社管理者向けの参考情報）は企業向け資料のため出力されないことを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "profileuser_export1");

        await client.PutAsJsonAsync("/api/profile", new
        {
            full_name = "山田太郎",
            self_pr = "責任感を持って業務に取り組みます。",
            desired_work_content = "この文言は企業向け資料には出てはいけない希望欄の内容です",
            skills = new[]
            {
                new { category = "開発言語", name = "C#", level = "B" },
            },
        });

        var response = await client.GetAsync("/api/profile/export/excel");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            response.Content.Headers.ContentType?.MediaType);

        var bytes = await response.Content.ReadAsByteArrayAsync();
        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var allText = string.Join("\n", sheet.CellsUsed().Select(c => c.GetString()));

        Assert.Contains("山田太郎", allText);
        Assert.Contains("責任感を持って業務に取り組みます。", allText);
        Assert.Contains("C#", allText);
        Assert.DoesNotContain("この文言は企業向け資料には出てはいけない希望欄の内容です", allText);
    }

    [Fact]
    public async System.Threading.Tasks.Task ExportExcel_ForOtherUser_RequiresAdmin()
    {
        // 一般メンバーが他ユーザーのExcel出力エンドポイントを叩いても403になることを確認する。
        var client = CreateClientWithCookies();
        await RegisterAndLoginAsync(client, "profileuser_export2");

        var response = await client.GetAsync("/api/admin/users/1/profile/export/excel");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
