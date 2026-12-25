using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;

namespace ProjectDecember.Api.Services;

// === このファイルについて ===
// アプリ起動中、一定間隔ごとに「送るべき通知メールがないか」を自動でチェックし続ける
// バックグラウンド処理。ASP.NET Coreの BackgroundService を継承すると、アプリの起動と
// 同時にこの処理が裏側でずっと動き続け、アプリ終了時に自動的に停止してくれる
// （2026-12-25、ユーザー指示により通知メール機能を追加した際に追加）。
//
// チェック対象は2種類:
//   1. タスクの期限通知: 期日(DueDate)の当日0時を過ぎていて、未送信(DueDateNotificationSent=false)の
//      未完了タスク。登録時点で既に期日を過ぎている/当日の場合も、この仕組みで次回チェック時に
//      すぐ送信対象になる（「登録直後に即送信」は厳密には次のチェックタイミングになるが、
//      チェック間隔を短くすることで実質「登録後すぐ」に近い体験にする）。
//   2. 汎用リマインダー: 指定日時(NotifyAt)を過ぎていて、未送信(IsSent=false)のリマインダー。
//
// 注意: Renderの無料プランはアクセスが無いとコンテナがスピンダウンするため、スピンダウン中は
// このバックグラウンド処理も止まる。次にアクセスがあって起き上がったタイミングで、
// 溜まっていた未送信分がまとめて送信される（厳密な「指定時刻ちょうど」の送信は保証されない）。
public class NotificationBackgroundService : BackgroundService
{
    // チェックの間隔。短すぎるとDB負荷・メール送信頻度が増えるため、1分おきにしている。
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationBackgroundService> _logger;

    public NotificationBackgroundService(IServiceScopeFactory scopeFactory, ILogger<NotificationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async System.Threading.Tasks.Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // アプリ終了が要求される(stoppingToken)まで、チェック→待機を繰り返す。
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAndSendNotificationsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                // 1回のチェックで予期しないエラーが起きても、バックグラウンド処理自体は
                // 止めずに次回のチェックへ進む（ログにだけ残す）。
                _logger.LogError(ex, "通知チェック処理中にエラーが発生しました。");
            }

            await System.Threading.Tasks.Task.Delay(CheckInterval, stoppingToken);
        }
    }

    private async System.Threading.Tasks.Task CheckAndSendNotificationsAsync(CancellationToken stoppingToken)
    {
        // BackgroundServiceはシングルトンとして登録されるが、AppDbContextはスコープドのため、
        // 1回のチェックごとにスコープ（DIの有効範囲）を作り直してDbContextを取得する。
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var emailSender = scope.ServiceProvider.GetRequiredService<NotificationEmailSender>();

        await SendDueTaskNotificationsAsync(db, emailSender, stoppingToken);
        await SendReminderNotificationsAsync(db, emailSender, stoppingToken);
    }

    // タスクの期限通知: 期日当日の0時(UTC日付の切り替わり)を過ぎた未完了タスクのうち、
    // まだ通知していないものを探して送信する。
    private async System.Threading.Tasks.Task SendDueTaskNotificationsAsync(
        AppDbContext db, NotificationEmailSender emailSender, CancellationToken stoppingToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // DueDateが「今日以前」（＝当日になった、または登録時点で既に過ぎていた）で、
        // 未完了・未送信のタスクを対象にする。
        var targetTasks = await db.Tasks
            .Include(t => t.Owner)
            .Where(t => !t.IsDone
                        && !t.DueDateNotificationSent
                        && t.DueDate != null
                        && t.DueDate <= today)
            .ToListAsync(stoppingToken);

        foreach (var task in targetTasks)
        {
            var profile = await db.Profiles.FirstOrDefaultAsync(p => p.UserId == task.UserId, stoppingToken);
            if (profile?.Email is null)
            {
                // 通知先メールアドレスが未登録の場合は送信しようがないため、
                // 送信済み扱いにはせずスキップする（プロフィール登録後に再チェックで送れるようにする）。
                continue;
            }

            var subject = $"[project_december] タスクの期限が近づいています: {task.Title}";
            var body = $"""
                {task.Owner?.Username} 様

                登録しているタスクの期限が近づいています。

                タスク名: {task.Title}
                期限: {task.DueDate:yyyy-MM-dd}

                project_december
                """;

            var sent = await emailSender.TrySendAsync(profile.Email, subject, body);
            if (sent)
            {
                task.DueDateNotificationSent = true;
            }
        }

        if (targetTasks.Count > 0)
        {
            await db.SaveChangesAsync(stoppingToken);
        }
    }

    // 汎用リマインダー: 指定日時(NotifyAt)を過ぎていて未送信のものを探して送信する。
    private async System.Threading.Tasks.Task SendReminderNotificationsAsync(
        AppDbContext db, NotificationEmailSender emailSender, CancellationToken stoppingToken)
    {
        var now = DateTime.UtcNow;

        var targetReminders = await db.Reminders
            .Include(r => r.Owner)
            .Where(r => !r.IsSent && r.NotifyAt <= now)
            .ToListAsync(stoppingToken);

        foreach (var reminder in targetReminders)
        {
            var profile = await db.Profiles.FirstOrDefaultAsync(p => p.UserId == reminder.UserId, stoppingToken);
            if (profile?.Email is null)
            {
                continue;
            }

            var subject = $"[project_december] リマインダー: {reminder.Title}";
            var body = $"""
                {reminder.Owner?.Username} 様

                設定したリマインダーの時刻になりました。

                タイトル: {reminder.Title}
                メモ: {reminder.Memo}

                project_december
                """;

            var sent = await emailSender.TrySendAsync(profile.Email, subject, body);
            if (sent)
            {
                reminder.IsSent = true;
            }
        }

        if (targetReminders.Count > 0)
        {
            await db.SaveChangesAsync(stoppingToken);
        }
    }
}
