# 現在の状況（STATUS）

- project2（個人開発で進めていたプロジェクト）から、二人開発の土台として基礎機能のみを抜き出して作成したプロジェクト。
- C#(ASP.NET Core 8)で実装。ソリューション: `ProjectDecember.sln`（ルート直下）。本体: `src/ProjectDecember.Api/`。
  テスト: `tests_dotnet/ProjectDecember.Api.Tests/`（xUnit, 2026-12-21時点で107件全パス、お知らせ関連は10件）。
- `dotnet build ProjectDecember.sln` / `dotnet test ProjectDecember.sln` で確認済み。
- DBはSQLite、EF Coreマイグレーション方式（`Migrate()`）。モデル変更時は必ずマイグレーション追加（CLAUDE.md参照）。
- ローカルの開発サーバーは`src/ProjectDecember.Api`配下で`dotnet run`を実行して起動する
  （`http://localhost:5216`）。`.bat`経由の起動はターミナルからは行わない方針
  （CLAUDE.md「.batはエクスプローラーから直接ダブルクリックで実行すること」参照）。

## Git管理・リポジトリ構成

- GitHub（Public）: https://github.com/Oyama-Shinichi-code/project_december
  - `main`ブランチ: 安定版。`dev`ブランチ: 日常の開発用（基本こちらを更新）。
  - ローカルの作業ブランチは`dev`。もう一人の開発者（GitHubユーザー名: Koba-Asu）と二人体制で稼働中。
  - **2026-12-24セッション終了時点、`dev`は`origin/dev`(`1e680e7`)と同一コミットまで反映済みだが、
    その後実装した「お知らせ管理機能」一式とその修正がまだ未コミットのまま残っている。**
    次回セッション開始時、ユーザーから指示があればコミット→pushすること（このセッションでは
    コミットの指示がまだ出ていない）。
  - 次回セッション開始時にまずやること: 本STATUS.mdを読む→`git status`で未コミット分を確認→
    必要ならユーザーに確認の上コミット→`git pull`（相方の変更が無いか確認）。

## 実装済みの主な機能

1. **ユーザー認証**: 登録・ログイン・ログアウト・アカウント削除。
2. **タスク管理（相方実装分）**: CRUD一式、カテゴリー分け、優先度、カレンダー表示、キーワード検索等。
3. **管理者/メンバー区分**: 固定の初期管理者`master_admin`（削除・降格不可）、`/admin/users`でメンバー一覧・昇格/降格。
4. **プロフィール（スキルシート）機能＋Excel出力機能**: `/profile`。詳細は`work_logs/archive/`または`docs/REQUIREMENTS.md`参照。
5. **案件管理・社員アサイン機能**: `/projects`。管理者のみ閲覧・操作可能。
6. **社内設備・備品管理機能**: `/equipment`。
7. **社内ナレッジ管理・Wiki（`/wiki`）**: SharePointへのリンク集を静的HTMLで手動管理。
   誤リンク修正、見出しインデントの統一(`wiki-indent-head-N`等)、キーワード検索ボックス、
   リンクのピン留め（localStorage）機能を実装済み。
   - 2026-12-24、検索ボックス(`.wiki-search-input`)の`max-width`を480px→700pxに拡大
     （プレースホルダー文字列が長く途中で切れていたため）。
8. **社内お知らせ管理機能（`/announcements`、2026-12-21新規実装、★未コミット★）**:
   - ヘッダーのタブに「お知らせ」リンクを追加。閲覧はログイン中の全ユーザー、
     投稿・編集・削除は管理者(Admin)のみ（EquipmentControllerと同じ権限方針）。
   - リッチテキストエディタ（ブラウザ標準の`document.execCommand`を利用、外部ライブラリ不要）で、
     太字・文字色・文字サイズ・**リンク挿入**（2026-12-24追加）をしながら本文を書ける。
     本文中のリンクは表示時に必ず`target="_blank" rel="noopener noreferrer"`が付く
     （タブナビング対策。サーバー側はtarget/rel属性自体を許可していないため保存時に落ちる）。
   - 保存前にサーバー側で`HtmlSanitizer`ライブラリ（NuGet, v11.0.90。脆弱性のある旧バージョン
     8.1.870は使わないよう注意）により、`<script>`等の危険なHTMLを除去し、許可した書式
     （太字・色・サイズ・`<a href>`）だけを残すサニタイズ処理を実施（`Controllers/AnnouncementController.cs`）。
   - 関連ファイル: `Models/Announcement.cs`, `DTOs/AnnouncementDtos.cs`,
     `Controllers/AnnouncementController.cs`, `Pages/Announcements.cshtml`,
     `wwwroot/js/announcements.js`, マイグレーション`20261221064453_AddAnnouncements`,
     テスト`tests_dotnet/ProjectDecember.Api.Tests/AnnouncementTests.cs`（10件）。
   - **ツールバーの見た目不具合は2026-12-24セッションで解決済み**（詳細は
     `work_logs/archive/2026-12-24_01_announcement_fixes_and_session.md`参照）。
     根本原因は(1)「文字色」「文字サイズ」ラベルと「太文字」ボタンの箱の高さの違い、
     (2)`form label`の汎用CSSルール（margin-top: 12px）がラベルにも効いていたこと、の2つ。
   - 編集モードに入ると本文の行間が非常に広く見える不具合も修正済み（`.announcement-body-editor`
     内の`div`/`p`に`margin: 0`を追加。表示モード側には既に同様の対策があったが入力欄側に無かった）。

## 全体に関わる根本修正（2026-12-21、★未コミット★）

- **DateTimeがUTCとして正しく扱われない不具合を修正**: SQLiteはDateTimeのKind（UTC/Local/Unspecified）
  情報を保持しないため、DBから読み込むとKind=Unspecifiedになり、JSON化した際にUTCを示す"Z"サフィックスが
  付かず、フロントエンドのJavaScriptが時刻を9時間早く誤解釈する不具合があった（お知らせの投稿日時表示で発覚）。
  `src/ProjectDecember.Api/Data/AppDbContext.cs`の`ConfigureConventions`で、全DateTime/DateTime?
  プロパティに対し読み込み時にKind=Utcを強制する変換ルールを追加して解決（お知らせに限らず、
  タスクや備品等、アプリ全体のDateTimeプロパティに及ぶ修正）。

## 既知の落とし穴（要注意、詳細はdocs/CLAUDE_MISTAKES.md参照）

- `.bat`ファイルはエクスプローラーから直接ダブルクリックで実行すること（統合ターミナル経由だと文字化けする）。
- 新規ファイルは冒頭＋各処理に日本語コメントを入れる方針（CLAUDE.md恒久ルール）。
- `hidden`属性は`display`指定があるCSSクラスだと効かないことがあるので、`[hidden] { display: none; }`を明示する
  （既存クラスを流用する場面でも同じ確認が必要。項目17で3回目の再発）。
- **既存クラスを流用した要素のCSS修正が効かないときは、詳細度(specificity)を疑う**
  （項目18、2026-12-21判明。`.task-create-form button`(クラス+要素)が`.announcement-toolbar-button`
  (クラスのみ)より詳細度が高く、paddingの上書きが効いていなかった。クラス2つの組み合わせ
  `.announcement-toolbar .announcement-toolbar-link`にして解決）。
- **フォーム内の見た目のズレは、要素自身のCSSだけでなく、`form label`のような汎用CSSルールも疑う**
  （2026-12-24判明。「文字色」「文字サイズ」ラベルの余白は`form label { margin-top: 12px; }`という
  全フォーム共通ルールが原因で、ラベル自身のクラスには何も書かれていなかった）。
- 複数の`.js`ファイルで同名の`const`/`let`をトップレベル宣言すると、後から読み込んだ方がSyntaxErrorで
  全体無効化される（項目11、項目16で2回目の再発。新しい`.js`を書く前にgrepで重複確認する）。
- `[FromBody]`で受け取るDTOのプロパティ名（JSON変換後のキー名）とコントローラー引数名が同じ文字列になると
  モデルバインドが壊れる（項目12）。
- Windows Smart App Control (SAC) が未署名の新規ビルドexeを稀にブロックすることがあるが、再試行で解消する（無効化はしない方針）。
- **バックグラウンドで`dotnet run`を起動したままビルドし直すと、exe/DLLがロックされてビルド失敗する。** 再ビルド前に
  該当プロセスを停止すること（PowerShellの`Stop-Process -Id <プロセスID> -Force`等）。
- NuGetパッケージ追加時は`dotnet add package`実行時の脆弱性警告（NU1903/NU1902）を見落とさない。
  HtmlSanitizerは8.1.870に高深刻度の脆弱性があったため、最新の11.0.90を明示指定して回避した。

## 次にやろうとしていること

- お知らせ機能一式（Controller/Model/DTO/Page/JS/マイグレーション/テスト、CSS・JSのWiki関連修正含む）の
  コミット・push（ユーザーからの指示を待って実行する）。
- 次の機能拡張候補（ユーザー発言ベース）: 勤怠・勤務時間管理システム、社内スケジュール・アンケート・
  掲示板機能（お知らせの次の段階として想定されていた関連機能）。詳細は`docs/REQUIREMENTS.md`参照。
- 次回セッション開始時にまずやること: 本STATUS.mdを読む→`git status`で未コミット分を確認→
  ユーザーと相談の上コミット/pull。サーバーが起動していなければ`src/ProjectDecember.Api`配下で
  `dotnet run`を実行する。
