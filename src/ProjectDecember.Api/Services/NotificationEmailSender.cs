using System.Net;
using System.Net.Mail;

namespace ProjectDecember.Api.Services;

// === このファイルについて ===
// タスク期限通知・リマインダー通知のメールを実際に送信するサービス。
// 送信元は、通知専用に用意したGmailアカウント（送信元アドレス・アプリパスワードは
// Renderの環境変数 Notification__Email / Notification__AppPassword から読み込む。
// appsettings.jsonには書かない。詳細はCLAUDE.md「依存関係・環境」セクション参照）。
// GmailのSMTP（smtp.gmail.com, 587番ポート, STARTTLS）経由で送信する。
// 外部の配送代行サービス（SendGrid等）は使わず、.NET標準の System.Net.Mail のみで完結させる方針
// （2026-12-25、ユーザー指示により「ほかのサービスは使わない」と明言されたため）。
public class NotificationEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<NotificationEmailSender> _logger;

    public NotificationEmailSender(IConfiguration configuration, ILogger<NotificationEmailSender> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// 指定した宛先に通知メールを1件送信する。
    /// 設定（送信元メールアドレス・アプリパスワード）が無い場合は何もせずfalseを返す
    /// （ローカル開発環境など、通知機能を使わない環境でもアプリ自体は動かせるようにするため）。
    /// </summary>
    public async System.Threading.Tasks.Task<bool> TrySendAsync(string toAddress, string subject, string body)
    {
        var fromAddress = _configuration["Notification:Email"];
        var appPassword = _configuration["Notification:AppPassword"];

        if (string.IsNullOrWhiteSpace(fromAddress) || string.IsNullOrWhiteSpace(appPassword))
        {
            // 通知用のメールアドレス・アプリパスワードが設定されていない環境（ローカル開発等）では
            // 送信自体をスキップする。エラーにはしない（通知機能自体がオプション扱いのため）。
            _logger.LogInformation("通知メール送信をスキップしました（Notification:Email / Notification:AppPassword が未設定）。");
            return false;
        }

        try
        {
            using var smtpClient = new SmtpClient("smtp.gmail.com", 587)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(fromAddress, appPassword),
            };

            using var mailMessage = new MailMessage(fromAddress, toAddress, subject, body);

            await smtpClient.SendMailAsync(mailMessage);
            return true;
        }
        catch (Exception ex)
        {
            // 送信に失敗しても、定期処理全体を止めないようログに残すだけにする
            // （次回の定期実行で再試行される設計にしている呼び出し元もあるため）。
            _logger.LogError(ex, "通知メールの送信に失敗しました。宛先: {ToAddress}", toAddress);
            return false;
        }
    }
}
