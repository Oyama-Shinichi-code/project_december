@echo off
REM === このファイルについて ===
REM project_decemberのサーバー（C#/ASP.NET Core版）を起動し、ブラウザでログイン画面を
REM 自動的に開くショートカット用スクリプト。ダブルクリックするだけで使える。
REM 文字コードに関する注意: 日本語コメントを含むため、UTF-8ではなくcp932(Shift-JIS)で
REM 保存している。UTF-8のままだとWindowsのcmd.exeが日本語部分を正しく解釈できず、
REM ダブルクリック実行時に一瞬でウィンドウが閉じてしまう（詳細はCLAUDE.md参照）。
REM
REM 【実行方法の注意】必ずエクスプローラーからこのファイルを直接ダブルクリックして実行すること。
REM VS Codeの統合ターミナル等（PowerShell等、コードページがUTF-8(65001)の環境）から
REM "cmd /c start_server.bat"のように呼び出すと、cmd.exeがこのファイルをUTF-8として
REM 誤解釈し、日本語コメント行が文字化けしてコマンドとして誤実行されてしまう
REM （chcp 932をファイル内に書いても、ファイル読み込み自体が先に化けるため無効だった）。
REM 詳細はdocs/CLAUDE_MISTAKES.mdの該当項目を参照。

REM カレントディレクトリをこのバッチファイル自身がある場所（プロジェクトルート）に移動する。
REM %~dp0 はこのバッチファイル自身のフルパス(ドライブ+ディレクトリ部分)を表す特殊変数。
cd /d "%~dp0"

REM .NET SDKがインストールされているか確認する。無ければエラー内容を表示して一時停止する。
where dotnet >nul 2>nul
if errorlevel 1 (
    echo [エラー] dotnetコマンドが見つかりません。
    echo .NET 8 SDKをインストールしてから再度実行してください（SETUP.md参照）。
    pause
    exit /b 1
)

REM ブラウザでログイン画面を開く（サーバー起動を数秒待ってから開く。dotnet runはビルドに時間がかかるため）。
start "" cmd /c "timeout /t 5 /nobreak >nul && start http://127.0.0.1:5000/login"

REM ASP.NET Coreサーバーを起動する（このウィンドウを閉じるとサーバーも止まる）。
REM --project でプロジェクトファイル(.csproj)の場所を指定する。
dotnet run --project src/ProjectDecember.Api

REM サーバーが異常終了した場合に、ウィンドウがすぐ閉じてエラーが読めなくなるのを防ぐ。
echo.
echo サーバーが終了しました。何かキーを押すとウィンドウを閉じます。
pause >nul
