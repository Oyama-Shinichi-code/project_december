# セットアップ手順（新規参加者・新しいClaude Codeセッション向け）

このドキュメントは、project_december に新しく参加する人（または新しいマシンでこのプロジェクトを
開く Claude Code セッション）が、迷わず環境構築を完了できるようにするための手順書です。

**Claude Codeへの指示例**:
> 「project_december の SETUP.md を見て、必要な環境構築を一通りやって」

と伝えれば、このファイルを読んで以下の手順を自動的に実行できます。

## まだリポジトリをcloneしていない新メンバー向け「丸投げプロンプト」

VS Code + Claude Code拡張を使っていて、まだこのリポジトリを一度もcloneしていない人は、
適当な空フォルダをVS Codeで開いた状態で、以下をそのままClaude Codeに貼り付ければ
clone〜環境構築〜動作確認まで自動的に進む（2026-12-15作成。リポジトリURLやブランチ運用が
変わった場合はこのプロンプトも更新すること）。

```
project_december というプロジェクトに新しく参加しました。まだこのPCにはリポジトリをcloneしていません。
以下の手順で、私がすぐに開発を始められる状態にしてください。

0. まず、このPCにgit用のユーザー情報が設定されているか確認してください。
   `git config --global user.name` と `git config --global user.email` を実行し、
   何も表示されない（未設定の）場合は、私の名前とメールアドレスを尋ねたうえで
   `git config --global user.name "名前"` / `git config --global user.email "メールアドレス"` を実行してください。
   （これを設定しないと、私がコミットした変更の作者が正しく記録されません。）

   次に、GitHubへの認証状態を確認してください。`gh auth status` を実行し、
   ログインしていない場合は `gh auth login` を実行して、表示される手順に従って
   ブラウザ経由でログインするよう私に案内してください（ブラウザでのログイン操作自体は私が行います）。
   このプロジェクトのリポジトリはowner（Oyama-Shinichi-code）からCollaborator招待を
   受け取っているはずなので、招待メール（またはGitHubの通知）を確認し、
   承諾してからログインするよう案内してください。認証が完了するまで次のステップに進まないでください。

1. 次のリポジトリを、今開いているフォルダの中に `project_december` という名前でclone してください。
   https://github.com/Oyama-Shinichi-code/project_december.git

2. clone したら、作業ブランチを `dev` に切り替えてください（`main` は安定版用で、日常の開発は `dev` で行う運用です）。

3. clone した project_december フォルダの中にある `SETUP.md` を読み、そこに書かれた手順
   （.NET SDKの確認・インストール、依存パッケージの復元、ビルド確認、テスト実行、起動確認）を
   順番に実行してください。.NET SDKが未インストール、またはバージョンが合わない場合はインストールまで行ってください。

4. 最後に、このプロジェクトのルールが書かれた `CLAUDE.md` を読み込んでおいてください
   （以後の作業はこのルールに従って進めてもらいたいです）。

5. 一通り終わったら、
   - git/GitHubの認証設定が完了したか
   - ビルド・テストが成功したか
   - アプリが実際に起動してアクセスできたか
   - 何か手動対応が必要だった点（SDKインストールなど）があったか
   を簡潔に報告してください。

   （注意: pushは実際に動作確認ができてから、私が明示的に指示するまでは行わないでください。）
```

---

## 1. 前提環境

| 項目 | 必要なバージョン | 確認コマンド |
|---|---|---|
| .NET SDK | 8.0.x（開発時点: 8.0.428） | `dotnet --version` |
| Git | 任意の比較的新しいバージョン | `git --version` |
| OS | Windows / macOS / Linux（.NET 8はクロスプラットフォーム対応） | - |

エディタは Visual Studio / VS Code / Rider など、C#開発に対応していればどれでも可。
本プロジェクトは VS Code + Claude Code 拡張での開発を想定しているが必須ではない。

## 2. .NET SDK のインストール

`dotnet --version` を実行してエラーになる、またはバージョンが8系でない場合はインストールが必要。

### Windows の場合
```powershell
winget install Microsoft.DotNet.SDK.8 --accept-source-agreements --accept-package-agreements
```
インストール後、**ターミナル（PowerShell/ターミナルアプリ）を開き直す**こと。
同じウィンドウのままだとPATHが反映されず `dotnet` コマンドが見つからない。
VS Code上で作業している場合は、ウィンドウの再読み込み（コマンドパレットから
「Developer: Reload Window」）が必要になることがある。

### macOS の場合
```bash
brew install --cask dotnet-sdk
```
または https://dotnet.microsoft.com/download/dotnet/8.0 から直接インストーラーを取得。

### Linux の場合
配布元の公式手順に従う: https://learn.microsoft.com/dotnet/core/install/linux

## 3. リポジトリの取得

```bash
git clone https://github.com/Oyama-Shinichi-code/project_december.git
cd project_december
git checkout dev
```

- `main`ブランチ: 安定版（「確実に動くもの」だけを時々反映）。
- `dev`ブランチ: 日常の開発用。**基本的にはこちらで作業する。**
- clone直後のデフォルトブランチは`main`なので、作業前に必ず`git checkout dev`で切り替えること。

## 4. 依存パッケージの復元

NuGetパッケージ（BCrypt.Net-Next, EntityFrameworkCore.Sqlite, xunit 等）は
プロジェクトファイル（.csproj）にバージョン指定済みで記載されているため、
手動でのインストール作業は不要。以下のコマンド一発で自動的に復元される。

```bash
dotnet restore ProjectDecember.sln
```

## 5. ビルド確認

```bash
dotnet build ProjectDecember.sln
```
「ビルドに成功しました」と表示され、エラー0件になることを確認する。

## 6. テスト実行

```bash
dotnet test ProjectDecember.sln
```
18件のテスト（認証11件＋タスク管理7件）が全てパスすることを確認する。
テストはインメモリDBを使うため、本番用のSQLiteファイル（app.db）には影響しない。

## 7. アプリの起動

```bash
cd src/ProjectDecember.Api
dotnet run
```
起動ログに `Now listening on: http://127.0.0.1:xxxx` と表示されたら起動成功。
ブラウザで表示されたURL + `/login` にアクセスする（例: `http://127.0.0.1:5000/login`）。

初回起動時、SQLiteのDBファイル（`app.db`）とテーブルが自動生成される
（Entity Framework Core のマイグレーション機能による）。既存の `app.db` がある場合は
それを引き継いで起動する。

### 既にポートが使用中の場合
別のポートを明示的に指定して起動できる。
```bash
dotnet run --urls http://127.0.0.1:8040
```

## 8. エディタの拡張機能（VS Code使用時）

C#開発を快適にするため、以下の拡張機能の導入を推奨する。
- C# Dev Kit（Microsoft公式）
- SQLite Viewer（`app.db` の中身をGUIで確認したい場合）

拡張機能のインストール直後は「ウィンドウの再読み込み」を求められることがある
（.NET SDKの認識のため）。その場合は再読み込みして問題ない。

## 9. 困ったときに読むドキュメント

- [CLAUDE.md](CLAUDE.md): プロジェクト全体の運用ルール（コーディング規約、Git運用、ドキュメント管理など）
- [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md): 要件定義書（何を作るか）
- [docs/TEST_SPEC.md](docs/TEST_SPEC.md): テスト仕様一覧（何を保証しているか）
- [docs/CLAUDE_MISTAKES.md](docs/CLAUDE_MISTAKES.md): 過去にClaude Codeが起こした不具合の傾向
  （指示に含めると同じ不具合の再発を防げる。ただしClaude Code自身は明示指示がない限り自発的に読まない方針）
- [work_logs/STATUS.md](work_logs/STATUS.md): 現在の開発状況のスナップショット
