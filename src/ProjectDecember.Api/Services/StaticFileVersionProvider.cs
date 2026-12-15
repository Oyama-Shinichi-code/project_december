namespace ProjectDecember.Api.Services;

/// <summary>
/// wwwroot以下の静的ファイル（CSS/JS）の最終更新時刻を取得し、キャッシュ回避用の
/// バージョン値として使うためのクラス（Python版の app/views.py の _static_file_version に相当）。
/// CSS/JSを編集しても、ブラウザがキャッシュした古いファイルを使い続けてしまう問題を防ぐため、
/// Razor側で "/css/style.css?v=..." のようにクエリを付与する。
/// ファイルを更新するたびにこの値が変わるので、ブラウザは「別のURL」と判断し再取得してくれる。
/// </summary>
public class StaticFileVersionProvider
{
    private readonly IWebHostEnvironment _env;

    public StaticFileVersionProvider(IWebHostEnvironment env)
    {
        _env = env;
    }

    /// <param name="relativePath">wwwrootからの相対パス（例: "css/style.css"）</param>
    public long GetVersion(string relativePath)
    {
        var fullPath = Path.Combine(_env.WebRootPath, relativePath);
        var lastWriteTimeUtc = File.GetLastWriteTimeUtc(fullPath);
        return new DateTimeOffset(lastWriteTimeUtc).ToUnixTimeSeconds();
    }
}
