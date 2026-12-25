using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ProjectDecember.Api.Services;

// === このファイルについて ===
// タスク期限通知・リマインダー通知のメールを実際に送信するサービス。
//
// 当初はGmailアカウントのSMTP（smtp.gmail.com, 587番ポート）に直接接続する実装にしていたが、
// Render（無料プラン）はアウトバウンドのSMTPポートをブロックしており、本番環境で
// 接続タイムアウトになり送信できないことが判明した（2026-12-25、実機デプロイで確認）。
// そのため、SMTP接続ではなくHTTPS経由のメール配送API（Resend、無料枠・クレジットカード登録不要）
// を使う方式に変更した。HTTPS（443番ポート）はブロックされないため、Renderの制約を回避できる。
//
// 無料枠には「検証済み独自ドメインを持たない場合、送信元は固定の onboarding@resend.dev しか
// 使えない」という制約があるため、送信元アドレスは固定でこれを使う（ユーザー指示により決定。
// プロフィール登録済みのGmailアドレス自体は変わらず、あくまで「どこから送られてくるか」の
// 表示だけがresend.devになる）。
//
// APIキー（Resendダッシュボードで発行）はRenderの環境変数 Notification__ResendApiKey から読み込む。
// appsettings.jsonには書かない（詳細はCLAUDE.md「依存関係・環境」セクション参照）。
public class NotificationEmailSender
{
    // Resendの無料枠で使える、検証不要の固定送信元アドレス。
    private const string FromAddress = "onboarding@resend.dev";

    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<NotificationEmailSender> _logger;

    public NotificationEmailSender(
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<NotificationEmailSender> logger)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// 指定した宛先に通知メールを1件送信する。
    /// 設定（Resend APIキー）が無い場合は何もせずfalseを返す
    /// （ローカル開発環境など、通知機能を使わない環境でもアプリ自体は動かせるようにするため）。
    /// </summary>
    public async System.Threading.Tasks.Task<bool> TrySendAsync(string toAddress, string subject, string body)
    {
        var apiKey = _configuration["Notification:ResendApiKey"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            // Resend APIキーが設定されていない環境（ローカル開発等）では送信自体をスキップする。
            // エラーにはしない（通知機能自体がオプション扱いのため）。
            _logger.LogInformation("通知メール送信をスキップしました（Notification:ResendApiKey が未設定）。");
            return false;
        }

        try
        {
            var httpClient = _httpClientFactory.CreateClient();
            httpClient.BaseAddress = new Uri("https://api.resend.com/");
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            var response = await httpClient.PostAsJsonAsync("emails", new
            {
                from = FromAddress,
                to = new[] { toAddress },
                subject = subject,
                // 本文は改行だけのプレーンテキストのため、HTMLタグとして壊れないようpreタグで囲む。
                html = $"<pre style=\"font-family: inherit;\">{System.Net.WebUtility.HtmlEncode(body)}</pre>",
            });

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                _logger.LogError(
                    "通知メールの送信に失敗しました。宛先: {ToAddress}, ステータス: {StatusCode}, 応答: {ErrorBody}",
                    toAddress, response.StatusCode, errorBody);
                return false;
            }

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
