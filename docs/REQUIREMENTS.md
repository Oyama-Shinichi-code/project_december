# project_december 要件定義書

## 1. 概要
- 個人のタスク/生活管理を中心機能とし、将来的にデータ/ファイル処理ツールなどを追加できる、ログイン制の多機能Webアプリ。
- サーバ公開は行わず、ローカル環境での実行のみを前提とする。
- 開発はテスト駆動開発（TDD）で進める。拡張性を重視し、機能追加が既存機能を壊さない構成にする。
- project2で先行実装していた機能のうち、ソート・並び替えや日付入力UIの自作化などは一旦外し、
  二人開発の出発点として最小構成（基礎機能のみ）に戻したもの。

## 2. 技術スタック
**2026-12-15、PythonからC#(ASP.NET Core)への全面書き換えを完了した。** 以下は現行（C#版）の構成。

| 項目 | 選定 | 理由 |
|---|---|---|
| バックエンド | C# / ASP.NET Core 8（Web API + Razor Pages） | 型付けが強く大規模化しても保守しやすい。二人開発にあたり型安全性を重視して移行 |
| フロントエンド | 素のHTML/JS（Razor Pagesから配信、`wwwroot/`配下） | Python版から構成を維持。機能が増えて管理が煩雑になった場合はReact等への移行を別途検討 |
| データ保存 | SQLite | ローカル実行のため無料。1ファイルで完結し追加インストール不要。将来の機能追加にも十分対応できる |
| ORM | Entity Framework Core（`Microsoft.EntityFrameworkCore.Sqlite`） | ASP.NET Coreとの組み合わせで標準的。テストでは`EntityFrameworkCore.InMemory`に差し替えてDBを分離する |
| 認証方式 | セッションCookie方式（パスワードは`BCrypt.Net-Next`でハッシュ化して保存） | 個人のローカルWebアプリにおける一般的で実装が素直な方式。Python版から方式自体は変更していない |
| テストフレームワーク | xUnit + `Microsoft.AspNetCore.Mvc.Testing`（`WebApplicationFactory`） | ASP.NET Coreアプリをインプロセス起動してHTTP経由で結合テストできる標準的な構成 |

（旧Python版: Python/FastAPI, SQLAlchemy, pytest。移行前の構成は参考情報として残す）

## 3. 開発方針
- **TDD**: 各機能について、先にテスト（xUnit、`tests_dotnet/ProjectDecember.Api.Tests/`）を書き、それが通るように実装する。
- **拡張性**: 機能ごとにController/Service/Modelを分割する（例: `Controllers/TasksController.cs`, `Controllers/AuthController.cs`, 将来追加するファイル機能用のControllerなど）。新機能追加時に既存クラスへの変更を最小限にする。
- **Git運用**: [CLAUDE.md](../CLAUDE.md) の構成に従う（リモート構成は未定、二人開発の詳細が固まり次第追記）。

## 4. 機能要件（MVP: TODOタスク管理）

### 4.1 ユーザー認証
- ユーザー登録（ユーザー名・パスワード）
- ログイン／ログアウト
- 未ログイン状態でタスク関連ページにアクセスした場合はログインページへリダイレクト
- アカウント削除（本人確認のためパスワード再入力必須。削除するとそのユーザーが持つタスクも全て削除される）

実装: `src/ProjectDecember.Api/Controllers/AuthController.cs`（エンドポイントは`/api/auth`配下）。

### 4.2 タスク管理
- タスクの新規作成（タイトル必須、詳細・期限は任意。期限は標準の`<input type="date">`で入力）
- タスク一覧表示（ログインユーザー自身のタスクのみ表示。完了状態→優先度→期限日の順に並ぶ。期限未設定のタスクは常に最後）
- 一覧表示／カレンダー表示の切り替え（2026-12-17追加）。カレンダー表示では月単位でタスクを確認でき、
  期限未設定のタスクはカレンダー本体の下に専用の一覧として表示する。日付セルの「＋」ボタンから、
  その日付を期限にした新規タスクをモーダルウィンドウ経由で追加できる。カレンダー上のタスクをクリックすると、
  一覧表示と同じ内容・機能（詳細表示、編集、削除、完了切替）を持つ詳細モーダルが開く。
- タスクの完了／未完了の切り替え
- タスクの編集（タイトル・詳細・期限・優先度・カテゴリー）
- タスクの削除
- タスクの優先度設定（4.5参照）
- タスクのカテゴリー分け（4.4参照）。タスク一覧はカテゴリーで絞り込み表示できる。
- タスクのキーワード検索（4.6参照）。タイトル・詳細を対象に自由入力で絞り込み表示できる。

実装: `src/ProjectDecember.Api/Controllers/TasksController.cs`（エンドポイントは`/api/tasks`配下）、
`src/ProjectDecember.Api/Pages/Tasks.cshtml`・`wwwroot/js/tasks.js`（カレンダー表示・各種モーダル）。

### 4.3 データモデル
- `User`（`src/ProjectDecember.Api/Models/User.cs`）: Id, Username, HashedPassword, CreatedAt, Tasks（ナビゲーションプロパティ）, Categories（ナビゲーションプロパティ）
- `Task`（`src/ProjectDecember.Api/Models/Task.cs`）: Id, UserId (FK), Title, Description, DueDate, IsDone, Priority, CreatedAt, UpdatedAt, CategoryId (FK, 任意)
- `Category`（`src/ProjectDecember.Api/Models/Category.cs`）: Id, UserId (FK), Name
- `TaskPriority`（`src/ProjectDecember.Api/Models/TaskPriority.cs`）: Low / Medium / High の列挙型（4.5参照）
- JSONでのやり取りは`snake_case`（`due_date`, `is_done`, `category_id`等）に統一している（詳細はCLAUDE.md参照）。
  `priority`のみ値自体は`"High"`/`"Medium"`/`"Low"`という文字列（PascalCase）で返す
  （既存の`UserRole`列挙型が数値のままやり取りする前提で実装済みのため、優先度だけJSON変換方法を変えている。理由は4.5参照）。

### 4.4 カテゴリー機能
- タスクを分類するカテゴリーを、ユーザーごとに作成・一覧取得・削除できる。
- タスク作成・編集時に、既存のカテゴリーから選ぶか、新しいカテゴリー名を指定してその場で作成し、紐付けることができる（画面側では新規作成→作成されたIDをタスクに指定、という2段階のAPI呼び出しで実現）。
- カテゴリーは同一ユーザー内では重複登録できない（ユーザーをまたいだ同名カテゴリーは許可）。
- カテゴリーを削除しても、紐づいていたタスク自体は削除されず「未分類」に戻る。
- タスク一覧は `category_id` クエリパラメータでカテゴリー絞り込み表示ができる。

実装: `src/ProjectDecember.Api/Controllers/CategoriesController.cs`（エンドポイントは`/api/categories`配下）、
`TasksController.cs`のタスク作成・一覧取得・更新処理（カテゴリー紐付け・絞り込み部分）。
2026-12-16追加（旧6章「将来の拡張候補」に記載していたカテゴリ分け・タグ機能のうち、カテゴリー分けを実装したもの）。

### 4.5 優先度機能
- タスクに優先度（高/中/低、`TaskPriority`列挙型）を設定できる。新規作成フォーム・編集フォームとも
  プルダウンで選択する。指定しなければデフォルトの「中」（`Medium`）になる。
- 一覧表示・カレンダー詳細モーダルでは、タイトル行の下に優先度バッジ（高=赤系、中=橙系、低=灰系の色分け）を表示する。
  カレンダーの日付セル内の簡易表示では、文字を増やさず左側のボーダー色だけで優先度を示す。
- タスク一覧の並び順は、完了状態の次に優先度（高いものが先）を見るようになった（4.2参照）。
- タスク一覧は `priority` クエリパラメータで優先度絞り込み表示ができる（カテゴリー絞り込みと併用可）。

実装: `src/ProjectDecember.Api/Models/TaskPriority.cs`、`Controllers/TasksController.cs`（作成時のデフォルト値・
PATCH時の更新・並び替え）、`DTOs/TaskDtos.cs`（各DTOの`Priority`プロパティ）、
`wwwroot/js/tasks.js`（`PRIORITY_LABELS`/`PRIORITY_BADGE_CLASSES`）。2026-12-17追加（ユーザー指示）。

### 4.6 キーワード検索機能
- タスク一覧画面の絞り込みエリアに、自由入力のキーワード検索欄を設ける。
- 検索対象はタイトル・詳細のどちらか（大文字小文字は区別しない）。どちらかに検索語を含むタスクが
  ヒットする。
- カテゴリー・優先度の絞り込みと同時に指定した場合は、すべての条件を満たすタスクだけを表示する
  （AND条件）。
- 入力のたびにリアルタイムで絞り込む（入力が止まってから300ms後に実行するデバウンス処理）。

実装: `Controllers/TasksController.cs`（`ListTasks`の`search`クエリパラメータ、`ToLower().Contains()`による
部分一致）、`wwwroot/js/api.js`（`listTasks`の第3引数）、`wwwroot/js/tasks.js`（検索欄のデバウンス処理）。
2026-12-17追加（ユーザー指示。旧6章「将来の拡張候補」に記載していたキーワード検索・絞り込みを実装したもの）。

### 4.7 タスク統計機能
- URL `/stats`（画面名「タスク統計」）の新しいページ。ヘッダーナビゲーションの「タスク管理」と
  「プロフィール」の間に配置する。
- ログイン中ユーザー自身のタスクを対象に、以下を表示する。
  - 合計タスク数／完了済み数／未完了数
  - 優先度（高/中/低）ごとの件数内訳（完了・未完了を問わず全タスクが対象。横棒グラフ）
  - 直近8週間（当該週を含む）の「週ごとの完了数」（縦棒グラフ）。週は日曜始まり
    （カレンダー表示の曜日並びに合わせている）。データが無い週も0件としてグラフに含める。
  - 未完了タスクの締め切り状況（横棒グラフ）。期限までの日数で「超過」「本日」「3日以内」
    「1週間以内」「それ以降（期限なし含む）」の5段階に分類する。完了済みタスクは対象外
    （2026-12-17、ユーザー指示により追加）。「超過」「本日」の2区分だけは、件数に加えて
    具体的なタスク名の一覧も表示し、「何をすべきか」が一目で分かるようにする。
- 「完了にした日」は`Task.CompletedAt`（完了にした瞬間の日時）を基準にする。`UpdatedAt`は
  タイトル編集等でも更新されてしまい「完了にした日」としては不正確なため、専用の列を新設した
  （2026-12-17、ユーザー指示によりDBスキーマ変更について確認の上、追加）。
  未完了に戻すと`CompletedAt`はnullに戻り、再度完了にすると新しい日時で上書きされる。

実装: `Models/Task.cs`（`CompletedAt`列。マイグレーション`AddCompletedAtToTasks`）、
`Controllers/TasksController.cs`（`UpdateTask`で`is_done`変更時に`CompletedAt`を更新）、
`Controllers/StatsController.cs`（`GET /api/stats/summary`での集計。`BuildDeadlineBreakdown`が
締め切り状況の分類を担当）、`DTOs/StatsDtos.cs`、`Pages/Stats.cshtml`、`wwwroot/js/stats.js`、
`wwwroot/js/api.js`（`getStatsSummary`）、`Pages/Shared/_Layout.cshtml`（ナビゲーションリンク）。
2026-12-17追加（ユーザー指示。旧6章「将来の拡張候補」に記載していた統計ダッシュボードと、
期限切れ・今日期限タスクの強調表示を実装したもの）。

## 5. 非機能要件
- ローカル実行のみ。外部ネットワークへの公開は行わない。
- パスワードは平文で保存・ログ出力しない。
- 他ユーザーのタスクは参照・操作できないようにアクセス制御する。
- テストカバレッジ: 主要なAPIエンドポイント（認証・タスクCRUD）は全てテストで担保する。

## 6. 将来の拡張候補（スコープ外・検討事項）
- タスクの並び替え（日付順・タスク名順・手動順）、ドラッグ&ドロップでの並び替え（優先度順は4.2/4.5で実装済み）
- 日付入力UIの改善（自作コンポーネント化等）
- 期限の期間入力（開始日〜終了日）
- メールアドレス登録＋リマインド送信
- 繰り返しタスク（毎日・毎週など）
- データ/ファイル処理ツール機能の追加（CSV集計など）
- 習慣化トラッカーなど、タスク管理以外の生活管理機能
- フロントエンドのReact等への移行（画面数が増え、素のHTML/JS管理が煩雑になった場合）
- タスクのタグ機能（カテゴリー分けは4.4で実装済み。タグは1タスクに複数付けられる分類で、カテゴリーとは別に検討）

## 7. 未決定事項
- Gitリモートリポジトリの構成（二人開発に向けて別途決定する）。
- 今後の機能追加時に本書を更新する。
