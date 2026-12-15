# 現在の状況（STATUS）

- project2（個人開発で進めていたプロジェクト）から、二人開発の土台として基礎機能のみを抜き出して作成したプロジェクト。
- 現在の実装範囲: ユーザー認証（登録・ログイン・ログアウト・アカウント削除）、タスクのCRUD（作成・一覧・編集・完了切替・削除）。
- ソート・並び替え、自作日付入力UI、期間入力などproject2で追加した機能は含めていない（docs/REQUIREMENTS.md 6章の拡張候補を参照）。
- まだGit管理（`git init`）していない。リモートリポジトリ構成も未定。
- **2026-12-15、PythonからC#(ASP.NET Core 8)への全面書き換えを完了した。**
  - ソリューション: `ProjectDecember.sln`（ルート直下）。本体: `src/ProjectDecember.Api/`。テスト: `tests_dotnet/ProjectDecember.Api.Tests/`（xUnit, 18件全パス）。
  - `dotnet build ProjectDecember.sln` / `dotnet test ProjectDecember.sln` で確認済み。
  - Python関連ファイル（`app/`, `tests/`, `requirements.txt`, `.venv/`, `app.db`, `.pytest_cache/`）は削除済み。
  - 移行時に発見したバグ（`Request.Body.Position = 0`がTestServer上で例外になる件）は修正済み。詳細は`docs/CLAUDE_MISTAKES.md`の項目7を参照。
  - `start_server.bat`は`dotnet run --project src/ProjectDecember.Api`で起動する内容に更新済み（cp932エンコード維持）。
