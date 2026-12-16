# 現在の状況（STATUS）

- project2（個人開発で進めていたプロジェクト）から、二人開発の土台として基礎機能のみを抜き出して作成したプロジェクト。
- 現在の実装範囲: ユーザー認証（登録・ログイン・ログアウト・アカウント削除）、タスクのCRUD（作成・一覧・編集・完了切替・削除）。
- ソート・並び替え、自作日付入力UI、期間入力などproject2で追加した機能は含めていない（docs/REQUIREMENTS.md 6章の拡張候補を参照）。これから機能拡張に着手するフェーズ。
- **2026-12-15、PythonからC#(ASP.NET Core 8)への全面書き換えを完了した。**
  - ソリューション: `ProjectDecember.sln`（ルート直下）。本体: `src/ProjectDecember.Api/`。テスト: `tests_dotnet/ProjectDecember.Api.Tests/`（xUnit, 18件全パス）。
  - `dotnet build ProjectDecember.sln` / `dotnet test ProjectDecember.sln` で確認済み。
  - Python関連ファイルは削除済み。
  - 移行時に発見したバグ（`Request.Body.Position = 0`がTestServer上で例外になる件）は修正済み。詳細は`docs/CLAUDE_MISTAKES.md`の項目7を参照。

## Git管理・リポジトリ構成（2026-12-15〜）

- **2026-12-15、GitHubにPublicリポジトリとして公開した: https://github.com/Oyama-Shinichi-code/project_december**
  - `main`ブランチ: 安定版。「確実に動くもの」だけを時々反映するメイン環境。
  - `dev`ブランチ: 日常の開発用。基本的にはこちらを更新する。現時点ではmain/devは同一内容。
  - ローカルの作業ブランチは`dev`。

## 二人開発への移行状況（進行中）

- もう一人の開発者（GitHubユーザー名: Koba-Asu、以後「新メンバー」）をCollaboratorとして招待済み。
- `SETUP.md`冒頭に、新メンバーがVS Code + Claude Codeに貼り付けるだけでclone〜環境構築まで進む
  「丸投げプロンプト」を用意済み（git/GitHub認証設定のステップも含む）。
- 新メンバーは実際にclone・ビルド・テストまでは成功したが、**会社支給PCのWindows「スマート アプリ コントロール」が
  未署名の開発用exe（`dotnet test`のtesthost、`dotnet run`のProjectDecember.Api.exe）の実行をブロック**しており、
  `dotnet test`と`dotnet run`がまだ動いていない。
  - 本人曰く「無効化は不可逆に近い」との情報があったが、実際にはWindowsセキュリティアプリの
    「アプリとブラウザー制御」からの通常操作でオフにできた（owner側で確認済み）。会社が本当に禁止したい
    設定なら変更自体をブロックしているはずで、そうなっていない以上はデフォルト状態の可能性が高いという話をした。
  - **次のアクション: 新メンバーに、Windowsセキュリティ側でスマート アプリ コントロールをオフにしてもらい、
    再度 `dotnet test` / `dotnet run` を試してもらう。** それでも無理なら社内IT部門に確認、またはWSL導入を検討。
- 二人体制での具体的なブランチ運用（PRを経由するか等）はまだ未確定。「大きな変更の前には事前に一声かける」
  ルールはCLAUDE.mdに明文化済み。「今誰が何を触っているか」はチャット等で口頭確認する運用でよいとの結論（gitログの
  内容とは別に状況共有の仕組みを追加する必要はない、との判断）。

## 既知の落とし穴（要注意）

- **`start_server.bat`は、VS Codeの統合ターミナル（UTF-8設定のPowerShell等）から`cmd /c`経由で実行すると文字化けし、
  コメント行がコマンドとして誤実行される。** 必ずエクスプローラーから直接ダブルクリックして実行すること
  （2026-12-16判明。詳細は`docs/CLAUDE_MISTAKES.md`項目4の追記部分、CLAUDE.md参照）。
- 新規ファイル作成時は、初心者にも分かるようファイル冒頭＋各処理に日本語コメントを入れる方針が
  CLAUDE.mdに恒久ルール化されている（2026-12-15）。

## 次にやろうとしていること

- 設定・環境周り（Git公開、新メンバー受け入れ準備、コメント方針）は一区切りつけた。
- **ここから機能拡張のフェーズに入る予定**（docs/REQUIREMENTS.md 6章の拡張候補が参考になる）。
  具体的にどの機能から着手するかは、次のセッションでユーザーと相談して決める。
