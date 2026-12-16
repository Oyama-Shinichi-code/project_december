using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.Data;

// === このファイルについて ===
// Entity Framework Core（ORM。C#のクラスとDBのテーブルを対応付けてくれるライブラリ）の
// DbContextクラス。「どのテーブル（DbSet）を持つか」「テーブル間の関係・制約をどう定義するか」
// をこのクラス1つにまとめている。
// Program.cs の AddDbContext<AppDbContext>(...) でDIコンテナに登録されており、
// 各コントローラーはコンストラクタ引数として受け取る（＝自分でnewしない。ASP.NET Coreが自動的に渡してくれる）。
/// <summary>
/// データベース接続・テーブル定義を一元化するDbContext。
/// Program.cs でDIコンテナに登録し、各コントローラーはコンストラクタインジェクションで受け取る。
/// </summary>
public class AppDbContext : DbContext
{
    // コンストラクタ。接続文字列などの設定（options）はProgram.cs側から渡される。
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Usersテーブルへのアクセス窓口。例: _context.Users.Where(...) のようにLINQでクエリを書ける。
    public DbSet<User> Users => Set<User>();

    // Tasksテーブルへのアクセス窓口。
    // "Models.Task" と完全修飾しているのは、クラス名TaskがSystem.Threading.Tasks.Taskと同名のため
    // （詳細はModels/Task.csのコメント参照）。
    public DbSet<Models.Task> Tasks => Set<Models.Task>();

    // Categoriesテーブルへのアクセス窓口。
    public DbSet<Category> Categories => Set<Category>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ユーザー名は重複登録を防ぐため一意制約を付ける（検索も多いため自動的にインデックスも張られる）。
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        // User:Task = 1:多 の関係。ユーザーを削除すると紐づくタスクも自動的にカスケード削除される
        // （アカウント削除時にそのユーザーのタスクも一緒に消す要件を満たすための設定）。
        modelBuilder.Entity<Models.Task>()
            .HasOne(t => t.Owner)
            .WithMany(u => u.Tasks)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // UserIdでの絞り込み検索（自分のタスク一覧取得）が頻繁に発生するためインデックスを張る。
        modelBuilder.Entity<Models.Task>()
            .HasIndex(t => t.UserId);

        // User:Category = 1:多 の関係。ユーザーを削除すると紐づくカテゴリーも自動的にカスケード削除される。
        modelBuilder.Entity<Category>()
            .HasOne(c => c.Owner)
            .WithMany(u => u.Categories)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // 同じユーザー内では同名のカテゴリーを重複登録できないようにする（ユーザーをまたいだ重複は許可）。
        modelBuilder.Entity<Category>()
            .HasIndex(c => new { c.UserId, c.Name })
            .IsUnique();

        // Category:Task = 1:多 の関係。カテゴリーを削除してもタスク自体は消さず、
        // 「未分類」（CategoryId = null）に戻すだけにする。
        modelBuilder.Entity<Models.Task>()
            .HasOne(t => t.Category)
            .WithMany(c => c.Tasks)
            .HasForeignKey(t => t.CategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        // カテゴリーによる絞り込み検索が頻繁に発生するためインデックスを張る。
        modelBuilder.Entity<Models.Task>()
            .HasIndex(t => t.CategoryId);
    }
}
