# テスト仕様一覧

このドキュメントは、`tests_dotnet/ProjectDecember.Api.Tests/` に書かれている自動テストの内容を、
プログラムを読まなくても把握できるように一覧化したものです。「このアプリは何ができて、
何をエラーにするのか」という仕様書としての役割を持ちます。

**運用ルール**: 新しい機能を追加してテストを書いたら、必ずこのファイルにも対応する項目を追記する。
テストの内容を変更した場合は、このファイルの該当箇所も合わせて更新する。

**2026-12-15、PythonからC#(ASP.NET Core)への全面書き換えに伴い、テストもpytestからxUnitへ
移植した。** 各テストの仕様（確認内容）自体は移行前のPython版（`tests/test_auth.py`,
`tests/test_tasks.py`、計18件）と1対1で対応しており、意図的な仕様変更は行っていない。

テストを実行するには、プロジェクトルート（`project_december/`）で以下を実行する。

```
dotnet test ProjectDecember.sln
```

---

## 認証機能（`tests_dotnet/ProjectDecember.Api.Tests/AuthTests.cs`）

ベースURL: `/api/auth`

| テスト名 | 確認している仕様 |
|---|---|
| `Register_NewUser_Succeeds` | 新規ユーザー登録（`POST /api/auth/register`）が成功すると、201とユーザー情報（id・username）が返る。レスポンスに平文パスワード・ハッシュ化パスワードのどちらも含まれない。 |
| `Register_DuplicateUsername_Fails` | 既に存在するユーザー名で登録しようとすると400エラーになる（ユーザー名は一意）。 |
| `Login_WithCorrectCredentials_Succeeds` | 登録済みのユーザー名・パスワードでログイン（`POST /api/auth/login`）すると200とユーザー情報が返る。 |
| `Login_WithWrongPassword_Fails` | パスワードが間違っている場合は401エラーになる。 |
| `Me_WithoutLogin_Returns401` | ログインしていない状態で現在のユーザー情報取得（`GET /api/auth/me`）を呼ぶと401エラーになる。 |
| `Me_AfterLogin_ReturnsCurrentUser` | ログイン後に `GET /api/auth/me` を呼ぶと、ログイン中の自分自身のユーザー情報が返る。 |
| `Logout_ThenMe_Returns401` | ログアウト（`POST /api/auth/logout`）後は、再び `GET /api/auth/me` が401エラーになる（セッションが無効化される）。 |
| `DeleteAccount_RequiresLogin` | 未ログイン状態でアカウント削除（`DELETE /api/auth/me`）を呼ぶと401エラーになる。 |
| `DeleteAccount_WithWrongPassword_Fails` | 本人確認用パスワードが間違っている場合は403エラーになり、アカウントは削除されない（削除後も `GET /api/auth/me` が成功することで確認）。 |
| `DeleteAccount_WithCorrectPassword_Succeeds` | 正しいパスワードでアカウント削除すると204が返り、以降 `GET /api/auth/me` は401になる（セッションも無効化される）。削除後は同じユーザー名で再登録できる（完全に削除されたことの確認）。 |
| `DeleteAccount_AlsoDeletesOwnTasks` | アカウント削除時に、そのユーザーが作成したタスクも一緒に削除される（同名での再登録後、タスク一覧が空であることで確認）。 |

### このコードから分かる仕様（補足）
- ログイン状態はセッションCookieで管理する。ログインするとCookieが発行され、以降のリクエストはそのCookieで本人確認される。
- ユーザー名・パスワードが違う場合と、ユーザー名自体が存在しない場合は、同じ401エラーメッセージを返す（ユーザー名の存在を外部に推測されないようにするため）。
- アカウント削除は誤操作・第三者による削除を防ぐため、本人確認としてパスワードの再入力を必須とする（画面上は確認モーダルでパスワード入力を求める）。

---

## タスク管理機能（`tests_dotnet/ProjectDecember.Api.Tests/TasksTests.cs`）

ベースURL: `/api/tasks`

| テスト名 | 確認している仕様 |
|---|---|
| `CreateTask_RequiresLogin` | 未ログイン状態でタスクを作成（`POST /api/tasks`）しようとすると401エラーになる。 |
| `CreateAndListTask` | タスクを作成すると、タイトル・詳細が保存され、`is_done` は初期値 `false` になる。作成したタスクは一覧取得（`GET /api/tasks`）に反映される。 |
| `UpdateTask_MarksAsDone` | タスクの完了フラグ（`is_done`）を部分更新（`PATCH /api/tasks/{id}`）できる。更新リクエストに含めなかった項目（タイトル等）は変化しない。 |
| `UpdateTask_EditsTitleDescriptionAndDueDate` | タイトル・詳細・期限を編集（`PATCH /api/tasks/{id}`）すると、その内容がそのまま反映される。 |
| `DeleteTask` | タスクを削除（`DELETE /api/tasks/{id}`）すると、一覧から消える。 |
| `UserCannotAccessOtherUsersTask` | 他ユーザーが作成したタスクは、一覧に出てこない。IDを直接指定して更新・削除しようとしても404エラーになる（存在自体を教えない）。**アクセス制御の中核となる最重要テスト。** |
| `TasksAreListedInDueDateOrderWithUnsetDatesLast` | タスク一覧は期限日の昇順に並び、期限未設定のタスクは常に最後に表示される。 |

### テスト実装上の注意
- `AuthTests`/`TasksTests`はいずれも`IClassFixture<CustomWebApplicationFactory>`で同じインメモリDBを
  クラス内の全テストメソッドで共有する。そのため、テストメソッド間でユーザー名が衝突しないよう、
  各テストで一意なユーザー名（`taskuser1`, `taskuser2`...等）を使っている
  （Python版のpytest fixtureは「テストごとに新しいDB」を使う設計だったため、分離方式が異なる点に注意）。

### このコードから分かる仕様（補足）
- タスク一覧は常にログイン中ユーザー自身のものだけが返る（他ユーザーのタスクは混在しない）。
- タスクのタイトルは必須、詳細（description）と期限（due_date）は任意。
- 更新APIは「指定したフィールドだけ」を変更する部分更新方式（PATCH）。
- タスク一覧の並び順は期限日の昇順で固定（期限未設定のタスクは常に最後）。並び替え方法の切り替えは未実装（将来の拡張候補）。

---

## 未カバーの観点（今後追加検討）
- タスクのタイトルが空文字・201文字以上の場合の挙動（バリデーションエラーになるはずだが、現時点でテスト未作成）。
- パスワードが8文字未満での新規登録時の挙動確認。
- 同時に複数のタスクを作成した際の並び順（作成日時の降順）の確認。
