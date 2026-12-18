# project_december プロジェクトルール

（project2からの派生。機能を積み増す前の最小構成に戻し、二人開発の土台として作成した。）

## プロンプト記録
- **ユーザーからのメッセージを受け取ったら、他のどの作業よりも先に、そのメッセージを `prompt_logs/PROMPT_LOG.md` に追記すること。** これは「気づいたら行う」「最後にまとめて行う」ものではなく、**そのターンの最初のツール呼び出しとして毎回必ず実行する**。
  （2026-12-15時点でこのルールが守られておらず記録漏れが発生していたため、見落とされないよう明文化を強化した。）
- `prompt_logs/PROMPT_LOG.md` が存在しない場合は作成する（`prompt_logs/` フォルダ自体は存在していても、中のファイルがまだ無いことがある）。
- 追記形式: `## [YYYY-MM-DD HH:MM] ` の見出しの後にプロンプト本文をそのまま記載する。
- `/rewind` が使われて会話が巻き戻された場合、該当するログファイルからも巻き戻された時点以降のプロンプトを削除し、記録とログの状態を一致させること。
- 今後、作成機能別にログファイルを分割する可能性がある。分割した場合は `prompt_logs/` フォルダ内に機能別ファイルを追加し、本セクションにファイルの使い分けルールを追記すること。
- **この記録作業はユーザーと直接対話するメインセッションのみが行う。サブエージェント（Agentツールで起動されたタスク）は、自分が親から受け取った指示文（タスク依頼プロンプト）をユーザー発言と誤認して `PROMPT_LOG.md` に追記しないこと。** サブエージェントはこのファイルを変更しない。
- **`prompt_logs/` はローカルのみに置き、Gitでは追跡しない（`.gitignore`で除外、2026-11-28にユーザー指示で変更）。** GitHub上の過去コミットには以前コミットした分が残っているが、今後の変更は追跡対象外。

## 作業ログ（状況復帰用）
- `work_logs/` フォルダに、`/clear` 等でコンテキストが失われた後も素早く状況を理解し作業を継続できるようにするためのログを置く。
- `work_logs/STATUS.md`: 現在の状況のスナップショット。常に最新状態のみを保持し、上書きする（履歴は残さない）。新しいセッション開始時や `/clear` 直後は、まずこのファイルを読むこと。
- `work_logs/archive/`: セッション区切りの作業要約を `YYYY-MM-DD_連番_短い説明.md` の形式で保管する（履歴目的、追記・新規作成のみで過去分は変更しない）。
- **更新タイミング: ユーザーから明示的に指示があったときのみ更新する。** `/clear` 実行時の自動化は技術的制約（SessionEndフックのタイムアウト制限、/clear自体がフックを経由するか不確定）により見送った。`/clear` の実行タイミングはユーザー自身が管理し、クリア前に必要ならアーカイブ更新を指示する。

## カスタムSkills・サブエージェント・Hooks
- `.claude/skills/`: プロジェクト専用のカスタムスキルを置く。ひな型は `.claude/skills/_template/SKILL.md`。新規作成時はこのフォルダをコピーし、`name`/`description`（frontmatter）を実際の内容に合わせて書き換える。
- `.claude/agents/`: プロジェクト専用のサブエージェント定義を置く。ひな型は `.claude/agents/_template.md`。新規作成時はこのファイルをコピーし、`name`/`description`/`tools`（frontmatter）と本文を実際の役割に合わせて書き換える。
  - 汎用サブエージェント導入済み: `code-reviewer`, `test-writer`, `debugger`, `security-reviewer`, `doc-writer`, `changelog-writer`。プロジェクト固有のエージェントは必要になり次第追加する。
- `.claude/hooks/`: プロジェクト専用のHookスクリプトを置く。ひな型は `.claude/hooks/_template.sh`。新規作成時はこのファイルをコピーし、処理内容を書き換えた上で `.claude/settings.json`（`.claude/settings.json.example` を参考に作成）の `hooks` セクションに登録する。
  - 導入済み汎用Hook: `block_dangerous_commands.py`（危険コマンドの実行前ブロック）、`protect_secrets.py`（秘密情報ファイルの編集前チェック）、`format_and_lint.py`（.py編集後のblack/ruff/mypy、未インストールなら何もしない）、`load_status.py`（セッション開始時にSTATUS.mdを読み込む）、`inject_git_context.py`（プロンプト送信時にgitブランチ・変更有無を注入）。
- `_template` で始まるファイル/フォルダはひな型であり、スキル・エージェント・Hookとして直接は使用しない。

## プロジェクト概要
- 個人のタスク/生活管理を中心機能とする、ログイン制の多機能Webアプリ（ローカル実行のみ）。
- 要件定義書: [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md)

## 言語・基本方針
- 対話は日本語（グローバル設定 `CLAUDE.md` の指示に準拠）。コード内のコメント・docstring・変数名は原則英語でよいが、設計意図など非自明な理由を書く場合は日本語でも構わない。
- **2026-12-15、PythonからC#(ASP.NET Core)への全面書き換えを完了した。** 以後の開発はC#で行う。
  技術スタックの詳細は「依存関係・環境」セクション参照。
- **`.bat`ファイルに日本語コメント等を書く場合は、文字コードをUTF-8ではなく Shift-JIS(cp932) で保存すること。**
  UTF-8のまま保存すると、Windowsの`cmd.exe`が日本語部分を正しく解釈できず、ダブルクリック実行時に一瞬でウィンドウが閉じて終了する（2026-11-27、`start_server.bat`で実際に発生し原因判明。C#移行後も`start_server.bat`は維持しているため引き続き有効）。
  **cp932で正しく保存していても、VS Codeの統合ターミナル等UTF-8設定のシェルから`cmd /c`経由で実行すると同じ文字化けが再発する（2026-12-16判明）。** `.bat`は必ずエクスプローラーから直接ダブルクリックして実行する運用とし、その旨をファイル内コメントにも明記する（詳細は[docs/CLAUDE_MISTAKES.md](docs/CLAUDE_MISTAKES.md)項目4参照）。

## 依存関係・環境
- **言語/フレームワーク: C# / ASP.NET Core 8 (.NET 8 SDK)。** Webアプリ本体は `src/ProjectDecember.Api/`（Controllers, Models, DTOs, Services, Pages, wwwroot）。
- ソリューションファイルは `ProjectDecember.sln`（プロジェクトルート直下）。`dotnet build` / `dotnet test` はこのsln、またはルートで実行する。
- DB: SQLite（`Microsoft.EntityFrameworkCore.Sqlite`）。接続文字列は `src/ProjectDecember.Api/appsettings.json` の `ConnectionStrings:DefaultConnection`。DBファイル本体はプロジェクトルート直下の `app.db`。
  - **2026-12-16、`EnsureCreated()`からEF Coreマイグレーション（`Migrate()`）方式に変更した。** `EnsureCreated()`は「DBファイルが存在しない場合のみ」スキーマを作る仕組みで、既存DBへのカラム追加等は反映されない（Roleカラム追加時に`table Users has no column named Role`エラーが発生し判明）。
  - マイグレーション実行には`dotnet-ef`ツールを使う。プロジェクトルートの`.config/dotnet-tools.json`にローカルツールとして登録済みなので、新メンバーは`dotnet tool restore`を一度実行すれば使えるようになる。
  - **モデル（`src/ProjectDecember.Api/Models/`配下）を変更したら、必ず`src/ProjectDecember.Api`配下で`dotnet tool run dotnet-ef migrations add <変更内容を表す名前> --output-dir Migrations`を実行し、生成された`Migrations/`配下のファイルもコミットすること。** Program.cs側のモデルを直すだけでは既存DBには反映されない。
  - テスト環境（`CustomWebApplicationFactory`）はSQLiteではなくInMemoryプロバイダーを使っており、InMemoryは`Migrate()`に対応していないため、Program.cs側で`db.Database.IsRelational()`を見て本番(SQLite)のときだけ`Migrate()`、それ以外（InMemory）は呼ばない分岐にしている。
- パスワードハッシュ: `BCrypt.Net-Next`。
- セッション認証: ASP.NET Coreの標準セッション機能（Cookieベース、`ISession`）。ユーザーIDをセッションに保存し、`CurrentUserAccessor`サービス経由でログイン中ユーザーを取得する。
- JSONのプロパティ名は、Python版(FastAPI)との互換性のため `snake_case`（`due_date`, `is_done`等）に統一している（`Program.cs`の`SnakeCaseNamingPolicy`）。新しいDTOを追加する際もこの命名規則に従う（フロントエンドのJSもsnake_case前提で書かれている）。
- 新しい依存関係（NuGetパッケージ）を追加する際は、理由をコミットメッセージまたはPRで簡潔に説明する。

## コーディング規約
- 既存のコードスタイルに合わせる。インデント・命名規則はファイル内で統一する。
- **コメントは、後で誰が読み返しても処理内容が分かるように、細かめに記載する**（一般的な「自明なことは書かない」方針より優先。ユーザー指示により2026-11-24に決定）。
  - これはClaude Codeが初心者である開発メンバーも含めて読むプロジェクトという前提のための方針であり、新規作成するファイルにも毎回適用すること（既存ファイルへの一括適用は2026-12-15に実施済み。ユーザー指示によりこの方針を恒久ルール化）。
  - **ファイル冒頭**に「このファイルが何のためのものか」を説明する`// === このファイルについて ===`（C#/JS/Python）や`<!-- -->`（cshtmlのHTML部分）等のコメントブロックを置く。処理の中心となるファイル（Controllers、Program.cs、Services、複雑なJS関数など）では特に、このプロジェクト固有の文脈（例: なぜこの設計にしたか、他のファイルとの関係）も含める。
  - **各処理のまとまり（メソッド・関数・重要な行）**には、「何をしているか」を日本語コメントで添える。特に初心者がつまずきやすい概念（DI、ORM、DTO、非同期処理、JSONシリアライズ設定など）が出てくる箇所は、用語の意味も軽く補足する。
  - **重要度で濃淡をつけてよい**: Controllers/Program.cs/Servicesなど処理の中心は詳細に、単純なDTO/Model（プロパティの羅列のみ等）や設定ファイル（JSON等、コメント構文が無いものは対象外）は要点のみで十分（ユーザー指示により2026-12-15に決定）。
  - cshtmlファイルはC#式には`@* *@`（Razorコメント）、HTML構造には`<!-- -->`を使い分ける。
  - 既存のコメントが既に十分な場合は重複させず、無い部分だけ補う。
- **YAGNI方針は撤廃。** 今後段階的に機能を追加していく前提のプロジェクトのため、将来の拡張（新機能追加）を見据えた設計・抽象化を積極的に行ってよい（ユーザー指示により2026-11-24に決定）。
- **`hidden`属性で要素を隠す場合、その要素（または祖先）のクラスに`display: flex`等の`display`指定があると、`hidden`より優先されて表示されたままになることがある。**
  必ず `.クラス名[hidden] { display: none; }` のルールをCSSに追加し、hidden属性が常に優先されるようにすること。
  **これは新しく`display`付きクラスを書くときだけでなく、既存の`display`付きクラスを新しい要素に
  `hidden`属性付きで流用（使い回し）するときも同様にチェックすること。** 既存クラスに
  `[hidden] { display: none; }`の上書きルールが既に用意されているか確認し、無ければ追加する。
  （2026-11-27にタスク編集フォーム、2026-11-28にアカウント削除確認モーダル、2026-12-18に
  社内設備・備品管理画面の登録フォーム（既存の`.task-create-form`クラスを流用した際に発生）で、
  同じ原因のバグが3回発生したため明文化）。
- **CSS/JSの静的ファイルは `?v=@StaticVersion.GetVersion("css/style.css")` のようにファイル更新時刻をクエリパラメータとして付与している（`src/ProjectDecember.Api/Services/StaticFileVersionProvider.cs`の`StaticVersion`。C#移行前はPython版`app/views.py`の`static_version`関数だった）。**
  ブラウザが古いCSS/JSをキャッシュしたまま変更に気づかず、修正したはずの不具合が直らないように見える事象が複数回発生したための対策。
  新しいCSS/JSファイルをcshtmlで読み込む際は、このバージョン付与を必ず行うこと。

## テスト
- **テストフレームワークは xUnit + `Microsoft.AspNetCore.Mvc.Testing`（`WebApplicationFactory<Program>`）を使用。** テストプロジェクトは `tests_dotnet/ProjectDecember.Api.Tests/`。TDDで開発する（先にテストを書き、それが通るように実装する）。
- DB分離には `Microsoft.EntityFrameworkCore.InMemory` を使い、`CustomWebApplicationFactory`で本番用SQLite接続を差し替えている（テストが本物の`app.db`に触れないようにするため）。
- テスト実行コマンド: プロジェクトルートで `dotnet test ProjectDecember.sln`（または `dotnet test` をsln/csprojがある場所で実行）。
- 新規関数・バグ修正には対応するテストを追加する。
- **テストを追加・変更したら、必ず [docs/TEST_SPEC.md](docs/TEST_SPEC.md) にも対応する項目を追記・更新する。**
  テストコードを読まなくても「このアプリの仕様」が分かるようにするための一覧ドキュメント（2026-11-27にユーザー指示で導入）。

## Git運用
- **2026-12-15、GitHubにPublicリポジトリとして公開した: https://github.com/Oyama-Shinichi-code/project_december**
  - `main`ブランチ: 安定版。「確実に動くもの」だけを時々反映するメイン環境。
  - `dev`ブランチ: 日常の開発用。基本的にはこちらを更新し、ある程度まとまった時点でmainに反映する。
  - まだユーザー一人での開発だが、もう一人の開発者と二人体制での共同開発に移行する予定（両者ともdevをcloneして作業し、ある程度まとまった時点でそれぞれGitに上げてマージする運用を想定。詳細なブランチ運用ルール（PRを経由するか等）は固まり次第このセクションに追記する）。
- コミットは意味のある単位に分割する。
- コミットメッセージは「なぜ」を中心に簡潔に記載する。
- push・pull 等のリモート操作を行う前は `git status` で作業ツリーの状態を確認する。
- destructive な操作（force push, reset --hard 等）はユーザーの明示的な許可があるまで実行しない。

### 大規模な仕様変更の事前確認（二人開発のマージ事故防止）
- **二人開発では、大規模な仕様変更がもう一人の作業とコンフリクトし、マージが困難になるリスクがある。** そのため、以下に該当する変更に着手する前は、
  実装を始める前に必ずユーザーに一声かけて確認すること（AskUserQuestion等を用いてよい。ユーザー指示により2026-12-15に決定）。
  - DBスキーマ・モデル（`src/ProjectDecember.Api/Models/` 配下のプロパティ追加・削除・型変更、テーブル構造の変更など）
  - 既存ファイル・ディレクトリ構成の大規模な変更（大量リネーム・移動、フォルダ構成の組み替えなど。git上でdiffが読みにくくなりコンフリクトしやすい）
  - 共通基盤（認証、ルーティング、`CurrentUserAccessor`、`Program.cs`の設定など、他の機能が広く依存する部分）の変更
  - 命名規則・コーディング規約自体の変更（プロジェクト全体に影響するルール変更）
- 確認が不要な小〜中規模の変更（個別機能の追加・バグ修正・既存ファイル内の調整など）は通常通り進めてよい。迷う場合は確認する側に倒す。
- 将来的にはマージ作業やコンフリクト解消もClaude Codeが手伝う想定（2026-12-15時点ではまだリモート運用の詳細は未確定のため、具体的な手順は固まり次第このセクションに追記する）。

### pull後に必須の作業（2026-12-16、EF Coreマイグレーション導入時に追加）
- **このdevブランチをpullした後、以下の対応をしないとアプリが正常に動かない（起動時エラーになる）。** もう一人の開発者側のClaude Codeも、pull直後にこのセクションを確認し、該当する場合は本人に一声かけてから対応すること。
  1. **`dotnet tool restore`をプロジェクトルートで実行する。** `.config/dotnet-tools.json`でEF Coreのマイグレーションコマンド(`dotnet-ef`)をローカルツールとして管理しているため、これを実行しないと `dotnet tool run dotnet-ef migrations add ...` が使えない（モデル変更時に必要）。
  2. **手元に古い`app.db`（このマイグレーション導入より前に一度でもアプリを起動して作られたファイル）が残っている場合は削除すること。** 旧`app.db`はEF Coreのマイグレーション履歴テーブル(`__EFMigrationsHistory`)を持たないため、新しいコードで起動すると「テーブルが既に存在します」エラーで起動に失敗する。削除すればアプリ起動時に最新スキーマで自動的に作り直される（ローカル専用アプリのためこの運用で問題ない。詳細は[docs/CLAUDE_MISTAKES.md](docs/CLAUDE_MISTAKES.md)項目10参照）。
  3. 以後、`src/ProjectDecember.Api/Models/`配下のモデルを変更したときは、必ず`src/ProjectDecember.Api`配下で`dotnet tool run dotnet-ef migrations add <変更内容を表す名前> --output-dir Migrations`を実行し、生成された`Migrations/`配下のファイルもコミットに含めること（詳細は「依存関係・環境」セクション参照）。
- このセクションの内容は、EF Coreマイグレーション導入という一度きりの移行に伴う注意喚起であり、今後の同種の変更（新しいローカルツール追加、DB初期化方式の変更等）があれば、同じ形式でこのセクションに追記していく。

## セキュリティ
- 秘密情報（APIキー、パスワード等）はコードやコミットに含めない。`.env` 等は `.gitignore` で除外する。
- 外部入力を扱う処理（Webアプリのリクエスト処理等）はインジェクション対策・入力検証を徹底する。

## ドキュメント
- 本プロジェクトに関する意思決定や方針変更は、このファイルに追記して最新状態を保つ。
- README.md がプロジェクトルートに必要になった時点で作成し、セットアップ手順・実行方法を記載する。
- **Claude Codeが実際に起こした不具合・ミスの傾向は [docs/CLAUDE_MISTAKES.md](docs/CLAUDE_MISTAKES.md) にまとめている。**
  これはユーザーがプロンプトを書く際に先回りで注意点を伝えるための資料であり、
  **Claude Code（自分）はユーザーから明示的に「見ておいて」等の指示がない限り、
  このファイルを自発的に読みに行ってはならない。**
  一方で、何らかの不具合を特定・解決したときは、毎回このファイルに追記すること
  （原因・対策・今後の指示例のセットで記載する。書式は既存の項目を参照）。
