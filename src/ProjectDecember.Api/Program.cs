// === このファイルについて ===
// ASP.NET Coreアプリの「エントリポイント」（＝アプリ起動時に一番最初に実行されるファイル）。
// トップレベルステートメント（class/Mainを省略して直接文を書けるC#9以降の機能）で書かれている。
// 大きく3段階の処理が順番に並んでいる。
//   1. builder.Services.Add～ : 使いたい機能（DB接続、セッション、JSON設定など）をDIコンテナに登録する
//   2. app.Use～                : リクエストが来たときに通す処理（ミドルウェア）を順番に並べる
//   3. app.Map～ / app.Run()    : どのURLにどのControllerやRazor Pageを対応させるか決めて、実際に待受を開始する
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

// アプリ全体の設定を組み立てるためのビルダーを作成する（起動時のコマンドライン引数argsを渡す）。
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// JSONのプロパティ名をPython版(FastAPI)と同じ snake_case に統一する。
// FastAPI版のレスポンス/リクエストは is_done, due_date のようなスネークケースのキーを
// 使っており、フロントエンド(wwwroot/js)やテストもそれを前提に書かれているため、
// C#側のPascalCaseプロパティ名をそのままJSONに出すと互換性が崩れる。
// SnakeCaseLower という名前付きポリシーは .NET 8 時点では存在しないため、
// 自前のJsonNamingPolicyを実装して適用する。
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = SnakeCaseNamingPolicy.Instance;
    options.JsonSerializerOptions.DictionaryKeyPolicy = SnakeCaseNamingPolicy.Instance;
    // 注意: TaskPriorityを文字列でJSONに出したいが、ここでJsonStringEnumConverterを
    // グローバルに登録すると、既存のUserRole（一般メンバー/管理者の権限区分。数値のまま
    // やり取りする前提でAdminTests等が書かれている）まで巻き込んで文字列化されてしまい、
    // 既存のテストを壊してしまう（2026-12-17、優先度機能追加時に実際に発生し判明）。
    // そのため、ここでは何もせず、TaskPriority専用のJsonConverter属性を
    // DTOs/TaskDtos.cs側の各Priorityプロパティに個別に付ける方式にした。
});
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// セッション機能を使うには、裏側でCookieベースのセッションストアと
// レスポンスへCookieを書き込むためのミドルウェアの両方が必要。
// DistributedMemoryCacheはプロセス内メモリにセッションデータを保持する実装で、
// ローカル実行のみを想定した本アプリの要件には十分。
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    // JavaScriptからCookieを読み取れないようにし、XSS経由でのセッションID窃取を防ぐ。
    options.Cookie.HttpOnly = true;
    // ログイン状態をブラウザを閉じても保持するかどうかはPython版の挙動に合わせ、
    // とりあえずアイドルタイムアウトを十分長く設定しておく（要件が固まれば調整する）。
    options.IdleTimeout = TimeSpan.FromDays(7);
});

// HttpContext（リクエストごとの情報）をコントローラー以外のサービスからも参照できるようにする。
// CurrentUserAccessorがセッション情報を読み書きするために必要。
builder.Services.AddHttpContextAccessor();

// データベースへの接続。2026-12-23、オンラインサーバー(Azure App Service)での複数人利用に
// 対応するため、ローカル専用のSQLiteからクラウドの無料PostgreSQL(Supabase)に切り替えた。
// 接続文字列はappsettings.json（ローカル開発用、Gitには含めずdotnet user-secrets等で設定する想定）
// または、デプロイ先（Azure App Serviceのアプリケーション設定）の環境変数経由で渡される。
// Npgsqlが「PostgreSQL用のADO.NETドライバー」、UseNpgsqlが「EF CoreにPostgreSQLを使わせる」設定。
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// 認証・タスクアクセス制御で使う共通サービス群をDIコンテナに登録する。
builder.Services.AddScoped<CurrentUserAccessor>();
builder.Services.AddSingleton<StaticFileVersionProvider>();

// 通知メール機能（タスク期限通知・汎用リマインダー）で使うサービス群。
// NotificationEmailSenderは実際のメール送信処理、NotificationBackgroundServiceは
// アプリ起動中ずっと裏側で動き続け、定期的に送るべき通知がないかチェックする処理
// （2026-12-25、ユーザー指示により追加。詳細はServices/NotificationBackgroundService.cs参照）。
// AddHttpClient()は、NotificationEmailSenderがResendのメール配送APIをHTTPS経由で
// 呼び出す際に使うIHttpClientFactoryを登録する（Renderの無料プランがSMTPポートを
// ブロックしていたため、SMTP直接送信からHTTPS API方式に変更した経緯あり）。
builder.Services.AddHttpClient();
builder.Services.AddScoped<NotificationEmailSender>();
builder.Services.AddHostedService<NotificationBackgroundService>();

// Razor Pages（画面側 /login, /tasks 等）を有効化する。
builder.Services.AddRazorPages();

// ここまでに登録した設定をもとに、実際に動くWebApplicationインスタンスを組み立てる。
var app = builder.Build();

// アプリ起動時にDBマイグレーションを自動適用する（ローカル実行専用アプリのため、
// 専用のマイグレーション実行コマンドを別途用意せず、起動時に最新化する方針とする）。
//
// 2026-12-16、EnsureCreated()からMigrate()に変更した。EnsureCreated()は
// 「DBファイルが存在しない場合にのみ」スキーマを作る仕組みで、既存のapp.dbに対しては
// 何もしない。そのため、モデルにカラムを追加しても既存DBには反映されず
// 「no such column」エラーになる不具合が発生した。Migrate()であれば、
// Migrations/ フォルダに記録されたスキーマ変更履歴を使って既存DBを安全に更新できる。
// モデルを変更した場合は、このプロジェクト(src/ProjectDecember.Api)配下で
// `dotnet tool run dotnet-ef migrations add <変更内容を表す名前>` を実行し、
// 生成されたMigrations/配下のファイルもコミットすること（このファイルを更新するだけでは
// 既存DBには反映されない点に注意）。
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // テスト環境(CustomWebApplicationFactory)ではSQLiteの代わりにInMemoryプロバイダーを
    // 使っており、InMemoryはMigrate()に対応していない（マイグレーション自体が不要なため）。
    // そのためテスト側で既にEnsureCreated()されている場合はここでは何もしない。
    if (db.Database.IsRelational())
    {
        db.Database.Migrate();
    }

    // 固定ユーザー名(master_admin)の管理者アカウントが存在しない場合は自動作成する。
    // チーム全員の環境で必ず同じ管理者アカウントが存在する状態を保証するための処理
    // （乱数でユーザー名やパスワードを生成すると、環境ごとに異なってしまい共有できないため）。
    if (!db.Users.Any(u => u.Username == User.InitialAdminUsername))
    {
        var initialAdminPassword = builder.Configuration["InitialAdmin:Password"]
            ?? throw new InvalidOperationException("InitialAdmin:Password が appsettings.json に設定されていません。");

        db.Users.Add(new User
        {
            Username = User.InitialAdminUsername,
            HashedPassword = PasswordHasher.Hash(initialAdminPassword),
            Role = UserRole.Admin,
        });
        db.SaveChanges();
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// HTTPでアクセスされたらHTTPSへリダイレクトする。
app.UseHttpsRedirection();
// wwwroot/ 配下の静的ファイル（css, js, 画像等）をそのまま配信できるようにする。
app.UseStaticFiles();

// UseSession() は UseAuthorization() より前、UseRouting() 以降に呼ぶ必要がある
// （セッションミドルウェアがリクエストごとのCookie読み書きを担当するため）。
app.UseSession();

// [Authorize]属性等を使った認可チェックを有効にする。
app.UseAuthorization();

// /api/～ のようなWeb APIのURLをControllers配下のクラスに振り分ける。
app.MapControllers();
// /login, /tasks のような画面URLをPages配下の.cshtmlに振り分ける。
app.MapRazorPages();

// ここで実際にHTTPリクエストの待受を開始する（このメソッドの中でブロックし続ける）。
app.Run();

// WebApplicationFactory<Program> を使ったテストプロジェクトからエントリポイントの
// クラスを参照できるようにするため、partial classとして公開する。
public partial class Program { }

/// <summary>
/// System.Text.Json用の、PascalCase→snake_caseへ変換するJsonNamingPolicy実装。
/// 例: "DueDate" → "due_date", "IsDone" → "is_done"。
/// </summary>
public class SnakeCaseNamingPolicy : JsonNamingPolicy
{
    public static readonly SnakeCaseNamingPolicy Instance = new();

    public override string ConvertName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        var builder = new System.Text.StringBuilder(name.Length + 5);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                // 先頭以外の大文字の前にはアンダースコアを挟む（例: DueDate -> due_Date -> due_date）。
                if (i > 0)
                {
                    builder.Append('_');
                }
                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }
        return builder.ToString();
    }
}
