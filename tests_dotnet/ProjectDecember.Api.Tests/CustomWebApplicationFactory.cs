using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
            // Program.cs内で登録された本番用のAppDbContext（SQLite）の設定を取り除く。
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor is not null)
            {
                services.Remove(descriptor);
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
