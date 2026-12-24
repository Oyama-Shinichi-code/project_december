using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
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

    // RecurringTasks（繰り返しタスクの設定）テーブルへのアクセス窓口。
    // 2026-12-17、ユーザー指示により繰り返しタスク機能を追加した際に追加。Models/RecurringTask.cs参照。
    public DbSet<RecurringTask> RecurringTasks => Set<RecurringTask>();

    // Profiles（スキルシート本体）テーブルへのアクセス窓口。
    public DbSet<Profile> Profiles => Set<Profile>();

    // プロフィールに紐づくスキル・資格・作業経歴・学歴・職歴（いずれも1プロフィールに対して複数件）。
    public DbSet<ProfileSkill> ProfileSkills => Set<ProfileSkill>();
    public DbSet<ProfileCertification> ProfileCertifications => Set<ProfileCertification>();
    public DbSet<ProfileWorkHistory> ProfileWorkHistories => Set<ProfileWorkHistory>();
    public DbSet<ProfileEducation> ProfileEducations => Set<ProfileEducation>();
    public DbSet<ProfileEmployment> ProfileEmployments => Set<ProfileEmployment>();

    // Equipment（社内設備・備品）テーブルへのアクセス窓口。
    // 2026-12-17、ユーザー指示により社内設備・備品管理機能を追加した際に追加。Models/Equipment.cs参照。
    public DbSet<Equipment> Equipments => Set<Equipment>();

    // Projects（案件）テーブルへのアクセス窓口。
    // 2026-12-21、ユーザー指示により案件管理・社員マッチング機能を追加した際に追加。Models/Project.cs参照。
    public DbSet<Project> Projects => Set<Project>();

    // 案件に紐づく必要スキル（1案件に対して複数件）。
    public DbSet<ProjectRequiredSkill> ProjectRequiredSkills => Set<ProjectRequiredSkill>();

    // 案件へのメンバーアサイン（案件:ユーザー = 多:多の中間テーブル）。
    // 2026-12-21、ユーザー指示により「案件への社員アサイン」機能を追加した際に追加。
    // Models/ProjectAssignment.cs参照。
    public DbSet<ProjectAssignment> ProjectAssignments => Set<ProjectAssignment>();

    // Announcement（社内お知らせ）テーブルへのアクセス窓口。
    // 2026-12-21、ユーザー指示により社内お知らせ管理機能を追加した際に追加。Models/Announcement.cs参照。
    public DbSet<Announcement> Announcements => Set<Announcement>();

    /// <summary>
    /// モデル全体に適用する型変換のルールを設定する。
    /// SQLiteは、保存するDateTimeが「UTCなのかローカル時刻なのか」という情報(DateTime.Kind)を
    /// 保持しない（単なる日時の数値として保存される）ため、DBから読み込んだ直後のDateTimeは
    /// 常にKind=Unspecifedになってしまう。
    /// このアプリはCreatedAt等のDateTimeを必ずDateTime.UtcNowで統一して保存しているが、
    /// Kind=Unspecifiedのまま画面側に返すと、JSON化した際にUTCを示す"Z"サフィックスが付かず、
    /// フロントエンドのJavaScript側で new Date(...) した時に「UTCの時刻をそのままローカル時刻だと
    /// 誤解釈してしまい、表示時刻が9時間ずれる」という不具合が起きる
    /// （2026-12-21、お知らせ機能の投稿日時表示でユーザー指示により発覚・修正。
    /// 当時の調査で、同じ問題が他の全DateTimeプロパティにも共通して起きうることが分かったため、
    /// 個別のプロパティごとにではなく、ここでモデル全体に一括で対策している）。
    /// DBから読み込むたびにKindをUtcへ明示的に付け替えることで、この問題を解決する
    /// （保存時は常にUtcNowを使っているため、Kindを付け替えるだけで値自体は変更しない）。
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcDateTimeValueConverter>();
        configurationBuilder.Properties<DateTime?>()
            .HaveConversion<NullableUtcDateTimeValueConverter>();
    }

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

        // User:RecurringTask = 1:多 の関係。ユーザーを削除すると繰り返し設定も自動的にカスケード削除される
        // （2026-12-17、ユーザー指示により繰り返しタスク機能を追加）。
        modelBuilder.Entity<RecurringTask>()
            .HasOne(r => r.Owner)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // RecurringTask:Category = 多:1 の関係。カテゴリーを削除してもRecurringTask自体は消さず、
        // 「未分類」（CategoryId = null）に戻すだけにする（通常のTask:Categoryの関係と同じ扱い）。
        modelBuilder.Entity<RecurringTask>()
            .HasOne(r => r.Category)
            .WithMany()
            .HasForeignKey(r => r.CategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        // RecurringTask:Task = 1:多 の関係。繰り返し設定を削除すると、そこから生成された
        // タスクもまとめてカスケード削除される（生成済みタスクだけを個別に残す運用は想定していない）。
        modelBuilder.Entity<Models.Task>()
            .HasOne(t => t.RecurringTaskTemplate)
            .WithMany(r => r.Tasks)
            .HasForeignKey(t => t.RecurringTaskId)
            .OnDelete(DeleteBehavior.Cascade);

        // User:Profile = 1:1 の関係。Profile.UserIdを主キーとして共有することで1:1を表現している。
        // ユーザーを削除するとプロフィールも自動的にカスケード削除される。
        modelBuilder.Entity<Profile>()
            .HasOne(p => p.Owner)
            .WithOne(u => u.Profile)
            .HasForeignKey<Profile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Profile:ProfileSkill = 1:多。プロフィールを削除すると紐づくスキルも自動的に削除される。
        modelBuilder.Entity<ProfileSkill>()
            .HasOne(s => s.Profile)
            .WithMany(p => p.Skills)
            .HasForeignKey(s => s.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Profile:ProfileCertification = 1:多。プロフィールを削除すると紐づく資格も自動的に削除される。
        modelBuilder.Entity<ProfileCertification>()
            .HasOne(c => c.Profile)
            .WithMany(p => p.Certifications)
            .HasForeignKey(c => c.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Profile:ProfileWorkHistory = 1:多。プロフィールを削除すると紐づく作業経歴も自動的に削除される。
        modelBuilder.Entity<ProfileWorkHistory>()
            .HasOne(w => w.Profile)
            .WithMany(p => p.WorkHistories)
            .HasForeignKey(w => w.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Profile:ProfileEducation = 1:多。プロフィールを削除すると紐づく学歴も自動的に削除される。
        modelBuilder.Entity<ProfileEducation>()
            .HasOne(e => e.Profile)
            .WithMany(p => p.Educations)
            .HasForeignKey(e => e.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Profile:ProfileEmployment = 1:多。プロフィールを削除すると紐づく職歴も自動的に削除される。
        modelBuilder.Entity<ProfileEmployment>()
            .HasOne(e => e.Profile)
            .WithMany(p => p.Employments)
            .HasForeignKey(e => e.ProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Equipment:CurrentBorrower(User) = 多:1（任意）の関係。ユーザーを削除しても備品自体は
        // 消さず、「誰も借りていない」状態（CurrentBorrowerId = null）に戻すだけにする
        // （退職等でユーザーが削除されても、備品の登録情報自体は残す想定。2026-12-17、
        // ユーザー指示により社内設備・備品管理機能を追加した際に追加）。
        modelBuilder.Entity<Equipment>()
            .HasOne(e => e.CurrentBorrower)
            .WithMany()
            .HasForeignKey(e => e.CurrentBorrowerId)
            .OnDelete(DeleteBehavior.SetNull);

        // Announcement:Author(User) = 多:1（任意）の関係。投稿した管理者が退職等でユーザー削除されても
        // お知らせ自体は記録として残したいため、Equipment.CurrentBorrowerと同じくSetNullにする
        // （2026-12-21、ユーザー指示により社内お知らせ管理機能を追加した際に追加）。
        modelBuilder.Entity<Announcement>()
            .HasOne(a => a.Author)
            .WithMany()
            .HasForeignKey(a => a.AuthorUserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Project:ProjectRequiredSkill = 1:多。案件を削除すると紐づく必要スキルも自動的に削除される
        // （Profile:ProfileSkillと同じ方針。2026-12-21、ユーザー指示により案件管理・社員マッチング
        // 機能を追加した際に追加）。
        modelBuilder.Entity<ProjectRequiredSkill>()
            .HasOne(s => s.Project)
            .WithMany(p => p.RequiredSkills)
            .HasForeignKey(s => s.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        // Project:ProjectAssignment = 1:多。案件を削除すると紐づくアサインも自動的に削除される
        // （2026-12-21、ユーザー指示により「案件への社員アサイン」機能を追加した際に追加）。
        modelBuilder.Entity<ProjectAssignment>()
            .HasOne(a => a.Project)
            .WithMany(p => p.Assignments)
            .HasForeignKey(a => a.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        // User:ProjectAssignment = 1:多。ユーザーを削除すると、そのユーザーのアサイン記録も
        // 自動的に削除される（退職等でユーザー自体が消えた場合、アサイン記録だけ残しても
        // 意味がないため。Equipment.CurrentBorrowerのSetNullとは異なり、ここはCascadeにする）。
        modelBuilder.Entity<ProjectAssignment>()
            .HasOne(a => a.User)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>
/// DateTime（null不可）用の変換ルール。保存時はそのまま、読み込み時にKindをUtcへ付け替える。
/// ConfigureConventions（上記）から使われる（AppDbContext.csにまとめて置いている）。
/// </summary>
public class UtcDateTimeValueConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeValueConverter() : base(
        v => v,
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }
}

/// <summary>DateTime?（null許容）用の変換ルール。考え方はUtcDateTimeValueConverterと同じ。</summary>
public class NullableUtcDateTimeValueConverter : ValueConverter<DateTime?, DateTime?>
{
    public NullableUtcDateTimeValueConverter() : base(
        v => v,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v)
    {
    }
}
