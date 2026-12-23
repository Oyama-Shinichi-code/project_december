using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProjectDecember.Api.Data;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// テスト用にアプリケーションをインプロセス起動するためのWebApplicationFactory。
/// 本番用のSQLite接続（AppDbContext登録）を取り除き、代わりにEF Coreの
/// InMemoryプロバイダーに差し替えることで、実ファイル(app.db)に触れずテストを完結させる。
///
/// Python版（FastAPI + pytest）の tests/conftest.py にある「テストごとに独立したDBを使う」
/// というfixtureの役割に相当する。InMemoryのデータベース名をテストクラスごとに
/// ユニークなGUIDにすることで、テスト間でデータが混ざらないようにしている
/// （同じプロセス内で複数のWebApplicationFactoryインスタンスを作る場合の分離のため）。
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    // インメモリDBの名前。インスタンスごとに一意にすることで、
    // 並行して動く複数のテストクラス間でデータが混ざらないようにする。
    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Program.cs内で登録された本番用のAppDbContext（PostgreSQL/Npgsql）関連の登録を
            // すべて取り除く。2026-12-23、onlineブランチでSQLite→PostgreSQLに切り替えた際、
            // DbContextOptions<AppDbContext>の1件だけをRemoveする従来のやり方では、
            // Npgsqlプロバイダーが内部的に登録する関連サービスが残ってしまい、
            // 「NpgsqlプロバイダーとInMemoryプロバイダーが両方登録されている」エラーになった
            // （EF Core 10でプロバイダーごとの内部サービス登録の扱いが変わったため、SQLite時代には
            // 顕在化していなかった問題）。RemoveAll<DbContextOptions<AppDbContext>>()で
            // AppDbContext関連の登録を型ごとまとめて除去してから、InMemoryを登録し直す。
            // DbContextOptions<AppDbContext>単体のRemoveAllだけでは、Npgsqlプロバイダーが
            // AddDbContext呼び出し時に副作用的に登録する内部サービス（IDbContextOptionsConfiguration等、
            // ジェネリック型を含む）が残ってしまう。Program.cs/EF Core/Npgsql関連の登録を
            // 名前空間で広めに洗い出して削除することで、確実にクリーンな状態からInMemoryを登録し直す。
            var efRelatedDescriptors = services
                .Where(d =>
                    (d.ServiceType.FullName ?? string.Empty).Contains("EntityFrameworkCore") ||
                    (d.ServiceType.FullName ?? string.Empty).Contains("Npgsql"))
                .ToList();
            foreach (var d in efRelatedDescriptors)
            {
                services.Remove(d);
            }

            // 代わりにインメモリDBを使うAppDbContextを登録する。
            services.AddDbContext<AppDbContext>(options =>
            {
                options.UseInMemoryDatabase(_databaseName);
            });

            // Program.cs の EnsureCreated() 呼び出し用に、ここでも一応サービス構築後に
            // スキーマが作られることを保証しておく（InMemoryプロバイダーはマイグレーション不要）。
            using var scope = services.BuildServiceProvider().CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
        });
    }
}
