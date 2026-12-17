# 現在の状況（STATUS）

- project2（個人開発で進めていたプロジェクト）から、二人開発の土台として基礎機能のみを抜き出して作成したプロジェクト。
- **2026-12-15、PythonからC#(ASP.NET Core 8)への全面書き換えを完了した。**
  - ソリューション: `ProjectDecember.sln`（ルート直下）。本体: `src/ProjectDecember.Api/`。テスト: `tests_dotnet/ProjectDecember.Api.Tests/`（xUnit, 2026-12-17時点で35件全パス）。
  - `dotnet build ProjectDecember.sln` / `dotnet test ProjectDecember.sln` で確認済み。

## Git管理・リポジトリ構成

- GitHub Publicリポジトリ: https://github.com/Oyama-Shinichi-code/project_december
  - `main`: 安定版。`dev`: 日常の開発用（現在の作業ブランチ）。
- 二人開発体制が稼働中（新メンバー: GitHubユーザー名 `Koba-Asu`、ローカルPCは `小林 明日香` のユーザーフォルダ配下で作業）。
- `origin/dev` の最新コミットは `dab3d9d`（admin-users.jsの定数名衝突バグ修正）。ローカルはこれにfast-forward済み。
- **2026-12-17時点、以下のファイルが未コミット（`git status`でModified/Untracked）。次回セッション開始時、コミットするかどうかユーザーに確認すること:**
  - `docs/TEST_SPEC.md`, `src/ProjectDecember.Api/Controllers/TasksController.cs`,
    `src/ProjectDecember.Api/DTOs/TaskDtos.cs`, `src/ProjectDecember.Api/Pages/Tasks.cshtml`,
    `src/ProjectDecember.Api/wwwroot/css/style.css`, `src/ProjectDecember.Api/wwwroot/js/tasks.js`,
    `tests_dotnet/ProjectDecember.Api.Tests/TasksTests.cs`, `work_logs/STATUS.md`（このファイル自体）
  - 新規ファイル: `src/ProjectDecember.Api/Services/TextWidthHelper.cs`

## 2026-12-17に実施した主な作業（Tasks画面の細かいUI調整＋カレンダー表示の追加）

1. **タスク詳細欄を複数行入力対応に変更**: 作成・編集フォームの詳細欄を`<input>`→`<textarea>`に変更。
   一覧表示側は改行を保持しつつ指定幅で折り返す（`renderWrappedText`関数、tasks.js）。
2. **タイトル・詳細の文字数制限を「表示幅」基準に変更**（全角=2, 半角=1換算。単純な文字数制限だと
   半角だけのときに不公平という指摘への対応）:
   - 新設 `Services/TextWidthHelper.cs`（サーバー側）。`Controllers/TasksController.cs`の
     `TitleMaxDisplayWidth`（=30, 全角15文字相当）で作成・更新時にタイトル長を検証（違反時422）。
   - `wwwroot/js/tasks.js`に同じ判定ロジック（`isWideCodePoint`/`getDisplayWidth`/`clampToDisplayWidth`）を
     複製し、タイトル入力中にリアルタイムで切り詰め。**判定基準を変える場合は両方を直す必要がある**（要注意）。
   - 詳細欄の一覧表示折り返し幅は`TASK_DESCRIPTION_WRAP_DISPLAY_WIDTH`（tasks.js）。紆余曲折の末、
     最終的に**半角31文字を優先した表示幅31**（全角のみなら端数切り捨てで15文字相当）に決定。
   - タイトルDTO側は`[MaxLength]`属性を外し、表示幅チェックはコントローラー側の手動判定に統一。
3. **完了/未完了ボタンの見た目を改善**: ラベルを状態に応じて「完了にする」/「完了済み」に変更
   （どちらの状態でも「完了」のままで分かりづらいという指摘）。幅80pxで固定し、文字数が変わっても
   ボタンサイズが揃うようにした。
4. **タスク完了時の並び順を変更**: `TasksController.ListTasks`で`IsDone`を最優先のソートキーにし、
   未完了を上・完了済みを下にグループ分け。各グループ内は従来通り期限日順（並び順を手動管理せず、
   常にこの2段階ソートで計算し直すため、未完了に戻すと元の位置に自然に戻る）。
   フロント側も完了切替後に`loadTasks()`で再取得・再描画するよう変更。
5. **カレンダー表示を新規追加**（既存の/tasksページ内で「一覧/カレンダー」を切り替え方式。別ページにはしていない）:
   - `tasksCache`（JS側）を新設し、一覧表示・カレンダー表示の両方で同じ取得結果を使い回す。
   - カレンダー本体（月グリッド、前月/次月ボタン）、期限未設定タスク専用の一覧（カレンダー本体の下部。一覧表示の
     「期限未設定は常に最後」という扱いと揃えるため、ユーザー指示によりカレンダー本体の下に配置）を追加。
   - カレンダーの日付セルはタイトル+カテゴリーバッジ+完了状態の簡易表示（クリックで完了/未完了切替のみ、
     編集・削除は一覧表示側で行う想定）。期限未設定一覧の方は既存のフル機能li要素をそのまま流用。
   - カテゴリー絞り込みは一覧・カレンダー両方に自動的に反映される（同じ`tasksCache`参照のため）。
6. テスト2件追加（`CompletedTasksSinkToBottomAndRestorePositionWhenUndone`,
   `TitleExceedingDisplayWidthIsRejected`）。カレンダー表示自体はJSのみの機能でDotNetテスト対象外。
   `docs/TEST_SPEC.md`を都度更新済み。35件全てパス確認済み（2026-12-17時点）。

## 既知の落とし穴（要注意）

- **`start_server.bat`は、VS Codeの統合ターミナル（UTF-8設定のPowerShell等）から`cmd /c`経由で実行すると文字化けし、
  コメント行がコマンドとして誤実行される。** 必ずエクスプローラーから直接ダブルクリックして実行すること
  （詳細は`docs/CLAUDE_MISTAKES.md`項目4の追記部分、CLAUDE.md参照）。
- Windows Smart App Control (SAC) が未署名の新規ビルドexeを稀にブロックすることがあるが、再試行で解消する（無効化はしない方針）。
- PowerShellツール呼び出しは環境変数PATHの変更を引き継がないため、git/gh/dotnetインストール直後は`$env:PATH`を手動再構築する必要がある。
- **バックグラウンドで`dotnet run`を起動したままビルドし直すと、exe/DLLがロックされてビルド失敗する。** 再ビルド前に
  該当プロセス（`ProjectDecember.Api`）を`Stop-Process`等で停止すること（2026-12-17セッション中に複数回発生）。
- タイトル・詳細の文字数制限ロジック（表示幅ベース）は、サーバー側（`Services/TextWidthHelper.cs`）と
  JS側（`wwwroot/js/tasks.js`の`isWideCodePoint`等）に同じ判定を**複製**している。片方だけ直すとズレるので注意。

## 次にやろうとしていること

- 2026-12-17の変更（表示幅ベースの文字数制限、カレンダー表示等）は動作確認済みだが**未コミット**。
  次回セッション開始時、まずユーザーにコミットしてよいか確認すること。
- 次の機能拡張は次回セッションでユーザーと相談して決める（`docs/REQUIREMENTS.md` 6章の拡張候補を参照）。
- 現在バックグラウンドでアプリが起動中（`http://127.0.0.1:8040`）。次セッション開始時に生きているか確認すること
  （このセッション中、日付変更やコンテキストクリア等でサーバーが落ちていることが何度かあった）。
