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
- **2026-12-16、管理者/メンバー機能(Step1)を追加。** `UserResponse`に`role`（0=Member, 1=Admin）が含まれるようになった。新規登録ユーザーは常にMember。固定の初期管理者アカウント(`master_admin`)は`DELETE /api/auth/me`で削除しようとすると403になる（詳細は下記「管理者機能」セクション参照）。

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
| `CompletedTasksSinkToBottomAndRestorePositionWhenUndone` | 完了（`is_done = true`）にしたタスクは一覧の末尾（完了済みグループ）に移動する。未完了（`is_done = false`）に戻すと、期限日順での元の位置に自然に戻る。 |
| `TitleExceedingDisplayWidthIsRejected` | タイトルの上限は表示幅30（全角=2, 半角=1換算。2026-12-16、単純な文字数制限から変更）。全角16文字（表示幅32）・半角31文字（表示幅31）は作成・更新（PATCH）とも422。全角15文字・半角30文字ちょうどは作成可能。 |
| `CreateTask_DefaultsToMediumPriority` | 優先度（`priority`）を指定せずに作成すると、デフォルトの`"Medium"`（中）になる（2026-12-17、優先度機能を追加）。 |
| `CreateTask_WithExplicitPriority` | 作成時に優先度（`"High"`/`"Medium"`/`"Low"`）を指定すると、その値がそのまま保存される。 |
| `UpdateTask_ChangesPriority` | 優先度をPATCHで変更できる。 |
| `UpdateTask_RejectsInvalidPriority` | `"high"`/`"medium"`/`"low"`以外の文字列を`priority`に送ると422エラーになる。 |
| `TasksAreListedInPriorityOrderWithinSameCompletionState` | 同じ完了状態の中では、優先度が高い順（高→中→低）に並ぶ。期限日より優先度ソートの方が優先される。 |
| `ListTasks_FilteredByPriority_ReturnsOnlyMatchingTasks` | `?priority=...`を指定すると、その優先度のタスクだけに絞り込まれる（2026-12-17、優先度での絞り込み機能を追加）。 |
| `ListTasks_FilteredBySearch_MatchesTitleOrDescription` | `?search=...`を指定すると、タイトル・詳細のどちらかに検索語を含むタスクだけに絞り込まれる（2026-12-17、キーワード検索機能を追加）。 |
| `ListTasks_FilteredBySearch_IsCaseInsensitive` | キーワード検索は大文字小文字を区別しない。 |
| `ListTasks_SearchCombinedWithPriorityFilter_AppliesBothConditions` | `search`と`priority`（`category_id`も同様）を同時に指定すると、すべての条件を満たすタスクだけが返る（AND条件）。 |

### テスト実装上の注意
- `AuthTests`/`TasksTests`はいずれも`IClassFixture<CustomWebApplicationFactory>`で同じインメモリDBを
  クラス内の全テストメソッドで共有する。そのため、テストメソッド間でユーザー名が衝突しないよう、
  各テストで一意なユーザー名（`taskuser1`, `taskuser2`...等）を使っている
  （Python版のpytest fixtureは「テストごとに新しいDB」を使う設計だったため、分離方式が異なる点に注意）。

### このコードから分かる仕様（補足）
- タスク一覧は常にログイン中ユーザー自身のものだけが返る（他ユーザーのタスクは混在しない）。
- タスクのタイトルは必須。上限は「表示幅」30（全角=2, 半角=1換算。全角だけなら15文字、半角を混ぜれば
  最大30文字まで入力可能。2026-12-16にユーザー指示で単純な文字数制限（15文字固定）から変更）。
  表示幅の判定ロジックは `Services/TextWidthHelper.cs`（サーバー側）と `wwwroot/js/tasks.js`（JS側、入力時のリアルタイム制御）に
  同じ基準で複製しているため、判定範囲を変える場合は両方を直す必要がある。
  詳細（description）と期限（due_date）は任意。詳細は複数行入力可能（改行OK）。
  表示側（一覧・カレンダー詳細モーダル共通）の折り返しは、2026-12-17以降は固定文字数ではなく
  CSS（`wwwroot/css/style.css`の`.task-description`、`white-space: pre-wrap`）に任せ、ユーザーが
  入力した改行だけ保持しつつ、残りは表示先の実際の幅に応じてブラウザが自動的に折り返す
  （以前は一覧表示の幅を基準にした固定文字数で折り返していたため、幅の異なるカレンダー詳細
  モーダルで表示すると意図しない位置で改行される不具合があった）。
- 優先度（`priority`）は`"High"`/`"Medium"`/`"Low"`の3段階（2026-12-17、ユーザー指示により追加）。
  指定しなければモデル側のデフォルト`"Medium"`になる。JSON上は数値ではなく文字列でやり取りする
  （`DTOs/TaskDtos.cs`の各`Priority`プロパティに付けた`[JsonConverter(typeof(JsonStringEnumConverter))]`
  属性による。ユーザーの権限区分`UserRole`は数値のままやり取りする前提で書かれた既存テストが
  あるため、Program.cs側でenumを一律文字列化するグローバル設定ではなく、Priorityプロパティ単体に
  付ける方式にしている）。
- 更新APIは「指定したフィールドだけ」を変更する部分更新方式（PATCH）。
- タスク一覧の並び順は「未完了を上・完了済みを下」にグループ分けした上で、各グループ内はさらに
  優先度（高いものが先）→期限日の昇順で固定（期限未設定のタスクは各グループの最後）。
  並び順を手動で記憶しているわけではなく常にこの多段階ソートで計算し直すため、完了済みを未完了に
  戻すと優先度・期限日順での元の位置に自然に戻る。並び替え方法の切り替えは未実装（将来の拡張候補）。

---

## 管理者機能（`tests_dotnet/ProjectDecember.Api.Tests/AdminTests.cs`）

ベースURL: `/api/admin`

**2026-12-16導入。** 管理者がメンバーのプロフィール情報を閲覧し案件マッチングを行う、という将来構想のStep1として、
まず「管理者/メンバーの役割分離」と「管理者が常に1人以上存在することの保証」のみを実装した
（プロフィール登録・閲覧機能、案件マッチング機能自体はStep2以降で追加予定。詳細はCLAUDE.md参照）。

| テスト名 | 確認している仕様 |
|---|---|
| `InitialAdmin_CanLogin_AndHasAdminRole` | アプリ起動時に固定ユーザー名`master_admin`の管理者アカウントが自動作成（シード）されており、ログインすると`role`がAdmin(1)として返る。 |
| `NewlyRegisteredUser_HasMemberRole` | 新規登録（`POST /api/auth/register`）したユーザーは常に`role`がMember(0)になる。 |
| `ListUsers_AsNonAdmin_Returns403` | 一般メンバーが管理者用のユーザー一覧（`GET /api/admin/users`）を呼ぶと403エラーになる。 |
| `ListUsers_AsAdmin_ReturnsAllUsers` | 管理者としてログインすれば、登録済みの全ユーザー一覧が取得できる。 |
| `PromoteThenDemote_ChangesRole` | 管理者が他ユーザーを昇格（`POST /api/admin/users/{id}/promote`）するとAdminになり、降格（`POST /api/admin/users/{id}/demote`）するとMemberに戻る。 |
| `InitialAdmin_CannotBeDeleted` | 固定の初期管理者(`master_admin`)は、本人が正しいパスワードで`DELETE /api/auth/me`を呼んでも403になり削除されない。 |
| `InitialAdmin_CannotBeDemoted` | 固定の初期管理者(`master_admin`)に対して降格API（`POST /api/admin/users/{id}/demote`）を呼んでも403になりRoleが変わらない。 |
| `GetUserProfile_AsNonAdmin_Returns403` | 一般メンバーが他ユーザーのプロフィール閲覧API（`GET /api/admin/users/{id}/profile`）を呼ぶと403になる。 |
| `GetUserProfile_AsAdmin_ReturnsTargetUsersProfile` | 管理者としてログインすれば、対象ユーザーが保存したプロフィールの内容（`profile`）とユーザー名（`username`）が取得できる。 |

**2026-12-17追加: 管理者による他ユーザーのプロフィール閲覧機能（読み取り専用）。**
`/admin/users`画面のユーザー名リンクから`/profile?userId={id}`に遷移すると、`GET /api/admin/users/{id}/profile`
（管理者専用）を使ってそのユーザーのプロフィールを表示専用で閲覧できる。更新用APIは用意しておらず、
画面側（`js/profile.js`）でも「編集する」ボタン自体を表示しない（＝管理者が他人のプロフィールを書き換える手段が無い）。

### このコードから分かる仕様（補足）
- 初期管理者のユーザー名は`master_admin`固定（`Models/User.cs`の`InitialAdminUsername`定数）。乱数生成はしておらず、チーム全員の環境で同じユーザー名の管理者が必ず存在する。
- 初期管理者の初期パスワードは`appsettings.json`の`InitialAdmin:Password`で設定する（開発環境のデフォルト値が入っているため、本番運用時は環境ごとに変更すること）。
- 管理者かどうかの判定は`AdminController`内の`EnsureAdminAsync`で一元化しており、`CurrentUserAccessor`による認証チェックと同じ考え方で実装している。
- 初期管理者(`master_admin`)は「削除」「降格」のどちらの操作からも保護されている（常に管理者が1人以上存在する状態を保証するため）。それ以外の管理者（昇格で後から追加した分）には同様の保護はない。

---

## カテゴリー機能（`tests_dotnet/ProjectDecember.Api.Tests/CategoryTests.cs`）

ベースURL: `/api/categories`（カテゴリー自体のCRUD）、`/api/tasks`（タスクへの紐付け・絞り込み）

2026-12-16、タスクをカテゴリーで分類できるようにする機能を追加した。タスク作成時に既存カテゴリーを選ぶか、
新規カテゴリーを作成してから紐付けることができ、タスク一覧はカテゴリーで絞り込み表示できる。

| テスト名 | 確認している仕様 |
|---|---|
| `CreateCategory_RequiresLogin` | 未ログイン状態でカテゴリーを作成（`POST /api/categories`）しようとすると401エラーになる。 |
| `CreateAndListCategory` | カテゴリーを作成すると、名前が保存され、一覧取得（`GET /api/categories`）に反映される。 |
| `CreateCategory_DuplicateNameForSameUser_Fails` | 同じユーザー内で同名のカテゴリーを重複登録しようとすると400エラーになる。 |
| `CreateTask_WithCategoryId_AttachesCategory` | タスク作成時に既存のカテゴリーID（`category_id`）を指定すると、そのカテゴリーに紐づき、レスポンスに`category_id`・`category_name`が含まれる。 |
| `CreateTask_WithOtherUsersCategoryId_Fails` | 他ユーザーが作成したカテゴリーIDを指定してタスクを作ろうとすると422エラーになる（他人のカテゴリーに勝手に紐付けられないようにする保護）。 |
| `ListTasks_FilteredByCategoryId_ReturnsOnlyMatchingTasks` | タスク一覧取得時に `?category_id=...` を指定すると、そのカテゴリーのタスクだけに絞り込まれる。指定しない場合は全件返る。 |
| `UpdateTask_CategoryIdNull_UnsetsCategory` | タスク更新（`PATCH /api/tasks/{id}`）で `category_id` に明示的に `null` を送ると、タスクが未分類に戻る。 |
| `DeleteCategory_UnsetsCategoryOnTasksInsteadOfDeletingThem` | カテゴリーを削除（`DELETE /api/categories/{id}`）しても、そのカテゴリーに属していたタスク自体は消えず「未分類」（`category_id = null`）に戻る。 |

### このコードから分かる仕様（補足）
- カテゴリーはユーザーごとに独立して管理される（ユーザーをまたいだ同名カテゴリーは許可するが、同一ユーザー内での重複は不可）。
- タスクとカテゴリーの紐付けは任意（`category_id`を指定しなければ「未分類」のタスクになる）。
- カテゴリー削除時、EF CoreのSQLite上では`ON DELETE SET NULL`の外部キー制約で未分類に戻るが、
  テストで使うInMemoryプロバイダーはこの挙動を保証しないため、`CategoriesController.DeleteCategory`側で
  明示的に該当タスクの`category_id`をnullにしてから削除している（プロバイダーに依存せず動作を保証するため）。

---

## プロフィール（スキルシート）機能（`tests_dotnet/ProjectDecember.Api.Tests/ProfileTests.cs`）

ベースURL: `/api/profile`

2026-12-16、旧来Excelで管理していた「スキルシート」をこのアプリで扱えるようにするため追加した。
ログイン中ユーザー自身のプロフィール（基本情報・自己PR・スキル・資格・作業経歴）を取得・更新できる。
1ユーザーにつき1件のみ持ち、スキル・資格・作業経歴は件数が可変のため別テーブルで管理している
（詳細はModels/Profile.cs, ProfileSkill.cs, ProfileCertification.cs, ProfileWorkHistory.cs参照）。
更新APIは部分更新ではなく「全項目まとめて上書き」方式（スキル等は一旦全削除して作り直す）。

2026-12-17、学歴（入学・卒業等の年月＋学校名＋区分）・職歴（会社単位の入退社履歴）を
複数件登録できる「学歴・職歴」タブを追加した（`ProfileEducation`, `ProfileEmployment`）。
いずれも案件単位の実績を記録する既存の「作業経歴」（`ProfileWorkHistory`）とは別管理。
同日、学歴に「学部・学科」（`ProfileEducation.Department`、任意項目）を追加した。
また、基本情報に「最寄駅までの時間（分）」（`Profile.MinutesFromNearestStation`、任意項目）を追加した。
さらに、運転免許の有無（`Profile.HasDrivingLicense`、真偽値）・車の所持/通勤利用可否
（`Profile.CarOwnershipStatus`、"なし"/"所持（通勤利用可）"/"所持（通勤利用不可）"の固定選択肢）を追加した。

| テスト名 | 確認している仕様 |
|---|---|
| `GetProfile_RequiresLogin` | 未ログイン状態でプロフィールを取得（`GET /api/profile`）しようとすると401エラーになる。 |
| `GetProfile_BeforeAnySave_ReturnsEmptyProfile` | 一度も保存していないユーザーでも、全項目が空のプロフィールが200で返る（DBにはまだレコードが無い状態）。 |
| `UpdateProfile_ThenGet_ReturnsSavedValues` | 基本情報・スキル・資格・作業経歴を保存（`PUT /api/profile`）すると、取得結果に反映される。生年月日から年齢が計算されて返る。 |
| `UpdateProfile_Twice_ReplacesSkillsEntirely` | 2回目の更新では、1回目に登録したスキルが残らず完全に置き換わる（「全件まとめて上書き」方式の検証）。 |
| `Profile_IsIsolatedPerUser` | 他人が保存したプロフィールの内容が見えない（ユーザーごとに独立している）。 |
| `UpdateProfile_SelfPrOver1000Chars_Returns400WithFieldName` | 自己PRが上限（1000文字）を超えると400になり、`errors.self_pr`にどの項目が原因か分かるメッセージが入って返る。 |
| `UpdateProfile_SelfPrExactly1000Chars_Succeeds` | ちょうど1000文字（上限値）は保存できる（境界値）。 |
| `ExportExcel_RequiresLogin` | 未ログイン状態でExcel出力（`GET /api/profile/export/excel`）しようとすると401になる。 |
| `ExportExcel_ReturnsXlsxContainingProfileDataButNotRequestFields` | 保存済みプロフィールをExcel出力すると、氏名・自己PR・スキル等は含まれるが、本人希望記入欄（自社管理者向けの参考情報）は含まれない。 |
| `ExportExcel_ForOtherUser_RequiresAdmin` | 一般メンバーが他ユーザーのExcel出力API（`GET /api/admin/users/{id}/profile/export/excel`）を呼ぶと403になる。 |

`UpdateProfile_ThenGet_ReturnsSavedValues`では、学歴（`educations`）・職歴（`employments`）を
含めて保存すると、学校名・会社名・区分（入学/卒業、入社/退社）が取得結果に反映されることも確認している。

**2026-12-17追加: 自由記述系項目の文字数制限とエラー表示の改善。**
以前は`ProfileUpdateRequest`（DTO）側に`[MaxLength]`が無く、サーバー側では事実上無制限に長い文字列を
保存できてしまい、かつ`Models/Profile.cs`側の`[MaxLength]`もSQLiteでは強制されないため、
「大量に入力しても保存はできるが、表示が横に伸びて見た目が崩れる」状態になっていた
（長文入力時に稀に保存自体が失敗することもあったが、原因が画面に表示されず分からなかった）。
対応として、自己PR・趣味特技・本人希望記入欄5項目に`[MaxLength(1000)]`、資格名・学校名・会社名等の
既存項目にもモデル側と同じ上限をDTO側（`ProfileUpdateRequest`, `ProfileCertificationItem`等）に追加し、
`[ApiController]`の自動バリデーションで400エラーになった際、画面側（`js/profile.js`）で
「〇〇は1000文字以内で入力してください」のような具体的なメッセージを表示するようにした。
あわせて`<textarea>`に`maxlength`属性を追加し、入力時点で上限を超えられないようにした。
また、長文・改行を含むテキストが横に伸び続けないよう、`profile-field-view`・`profile-list-table`の
セルに`white-space: pre-wrap`/`overflow-wrap: break-word`等の折り返しスタイルを追加した（`wwwroot/css/style.css`）。

**2026-12-21追加: 案件提案先企業に送るためのExcel出力機能。**
`GET /api/profile/export/excel`（自分用）と`GET /api/admin/users/{id}/profile/export/excel`（管理者が
他ユーザーのプロフィールを出力、管理者専用）で、プロフィールの内容を`.xlsx`形式でダウンロードできる。
変換処理は`Services/ProfileExcelExporter.cs`に共通化している。出力項目は、本人希望記入欄
（勤務形態/通勤時間/業務内容/使用環境/自由記述。自社管理者が案件マッチングを検討する際の参考情報）
を除き、自己PR・趣味特技を含む旧来のExcelスキルシートの項目をすべて出力する（ユーザー指示）。
「スキルシート」シート（基本情報〜学歴・職歴）と「作業経歴」シート（列数が多いため分離）の2枚構成。
ClosedXML（MITライセンス、完全無料）を使用。PDF化しても見た目が崩れないよう、A4縦・印刷範囲1ページ幅・
余白を明示的に指定している。

### このコードから分かる仕様（補足）
- プロフィールはUserIdを主キーとして共有する1:1の関係（`Profile.UserId`がEF Core上の主キー兼外部キー）。
- スキルは固定マスタ項目（環境/開発言語/DB/ツール/その他/言語、`wwwroot/js/profile.js`の`PROFILE_SKILL_CATEGORIES`参照）を
  チェックボックスで選ぶ方式と、マスタに無い技術を自由入力する方式を両方サポートする。DB上はどちらも同じ`ProfileSkill`テーブルに保存される。
- `ProfileController.UpdateMyProfile`の引数名を`request`にすると、`ProfileUpdateRequest.Request`プロパティ
  （JSON上は`request`キー）とASP.NET Coreのモデルバインダーが混同し、正しくバインドできない不具合が実機確認で見つかったため、
  引数名は`body`にしている（詳細はdocs/CLAUDE_MISTAKES.md参照）。

---

## タスク統計機能（`tests_dotnet/ProjectDecember.Api.Tests/StatsTests.cs`）

ベースURL: `/api/stats`

2026-12-17、新しいページ「タスク統計」（URL `/stats`）向けに追加した。ログイン中ユーザー自身の
タスクについて、合計/完了/未完了数、優先度別内訳、直近8週間の「週ごとの完了数」を集計して返す
（`GET /api/stats/summary`）。

| テスト名 | 確認している仕様 |
|---|---|
| `GetSummary_RequiresLogin` | 未ログイン状態で統計を取得しようとすると401エラーになる。 |
| `GetSummary_ReturnsTotalsAndPriorityBreakdown` | 合計/完了/未完了数と、優先度（高/中/低）ごとの内訳が正しく集計される。 |
| `GetSummary_WeeklyCompletions_HasEightWeeksAndCountsTodaysCompletion` | `weekly_completions`は常に8週間分（当該週を含む）返り、今日完了にしたタスクは「今週」の件数にカウントされる。 |
| `GetSummary_UndoingCompletion_RemovesItFromWeeklyCount` | 完了にしたタスクを未完了に戻すと（`CompletedAt`がnullに戻るため）、週ごとの完了数・`completed_tasks`からも除外される。 |
| `GetSummary_OnlyIncludesOwnTasks` | 他ユーザーのタスクは統計に混ざらない（アクセス制御の確認）。 |
| `GetSummary_DeadlineBreakdown_ClassifiesTasksByDaysUntilDue` | 未完了タスクが、期限までの日数に応じて「超過/本日/3日以内/1週間以内/それ以降」の5段階に正しく分類される（2026-12-17、締め切り状況の集計機能を追加）。期限未設定のタスクは「それ以降」に含まれる。 |
| `GetSummary_DeadlineBreakdown_OverdueAndTodayListsIncludeTaskTitles` | 「超過」「本日」の2区分だけは、件数に加えて具体的なタスク名（`overdue_tasks`/`today_tasks`）も一覧として返る。 |
| `GetSummary_DeadlineBreakdown_ExcludesCompletedTasks` | 完了済みタスクは、期限が過ぎていても締め切り状況の集計対象外になる。 |

### このコードから分かる仕様（補足）
- 「完了にした日」は`Task.CompletedAt`（完了にした瞬間の日時）を基準にする。`UpdatedAt`はタイトル編集
  等でも更新されてしまうため使っていない（`UpdateTask`で`is_done`がfalse→trueに変わった瞬間だけ
  `CompletedAt`をセットし、true→falseに戻すとnullに戻す）。
- 週は日曜始まり（本アプリのカレンダー表示の曜日並びに合わせている）。UTCの日付を基準に週を区切る。
- データが無い週も0件として必ず8週間分返す（グラフ描画時に週が歯抜けにならないようにするため）。
- 優先度別内訳は完了・未完了を問わず、ログイン中ユーザーの全タスクが対象。
- 締め切り状況（`deadline_breakdown`）は未完了タスクのみが対象。期限までの日数が「0日未満=超過」
  「0日=本日」「1〜3日=3日以内」「4〜7日=1週間以内」「8日以上、または期限未設定=それ以降」。

---

## 繰り返しタスク機能（`tests_dotnet/ProjectDecember.Api.Tests/RecurringTasksTests.cs`）

ベースURL: `/api/recurring-tasks`

2026-12-17、ユーザー指示により追加。毎日/毎週（曜日指定）/毎月（日付指定）の間隔で、
「開始日〜終了日」（両方必須）の期間内に該当する日付のタスクを一括生成する機能。
作成した繰り返し設定（`RecurringTask`）自体は別テーブルで管理し、生成された各タスクは
通常のタスクと全く同じ操作（完了切替・編集・削除、`TasksController`）が個別にできる。

| テスト名 | 確認している仕様 |
|---|---|
| `CreateRecurringTask_RequiresLogin` | 未ログイン状態で作成しようとすると401エラーになる。 |
| `CreateDailyRecurringTask_GeneratesOneTaskPerDay` | 毎日(`Daily`)は、開始日〜終了日の日数分だけタスクが生成される。 |
| `CreateWeeklyRecurringTask_GeneratesOnlyMatchingWeekdays` | 毎週(`Weekly`)は、`days_of_week`で指定した曜日に該当する日だけタスクが生成される。 |
| `CreateMonthlyRecurringTask_GeneratesOnlyMatchingDayOfMonth` | 毎月(`Monthly`)は、`day_of_month`で指定した日付の月だけ生成され、その日付が存在しない月（例: 31日指定で2月）はスキップされる。 |
| `CreateRecurringTask_EndDateBeforeStartDate_Fails` | 終了日が開始日より前だと422エラーになる。 |
| `CreateWeeklyRecurringTask_WithoutDaysOfWeek_Fails` | 毎週を選んだのに曜日を1つも指定しないと422エラーになる（必須項目）。 |
| `DeleteRecurringTask_CascadeDeletesGeneratedTasks` | 繰り返し設定を削除すると、そこから生成された個々のタスクもまとめて削除される（カスケード削除）。 |
| `ListRecurringTasks_OnlyReturnsOwnEntries` | 他ユーザーが作成した繰り返し設定は一覧に出てこない（アクセス制御の確認）。 |

### このコードから分かる仕様（補足）
- 開始日・終了日は両方必須。「無期限の繰り返し」は対象外とし、必ず「ある期間」を指定する設計にしている。
- 該当日付の計算は`Services/RecurrenceDateCalculator.cs`が担当し、`days_of_week`は
  `System.DayOfWeek`の数値（0=日曜〜6=土曜）の配列で指定する。
- 生成された各タスクは`RecurringTaskId`で元の繰り返し設定を辿れる（`TaskResponse.recurring_task_id`）。
- 繰り返し設定の削除は、生成済みタスクの完了/未完了を問わず全てカスケード削除する（個別に残す運用は想定していない）。

---

## 社内設備・備品管理機能（`tests_dotnet/ProjectDecember.Api.Tests/EquipmentTests.cs`）

ベースURL: `/api/equipment`

2026-12-17、ユーザー指示により追加。備品を「共用設備（`IsRentable=false`。例: 冷蔵庫、電子レンジ）」
「個人貸与備品（`IsRentable=true`。例: サブモニター、袖机、パソコン）」の2種類に分けて登録する。
追加・編集・削除は管理者のみ、閲覧はログイン中の全ユーザー、「借りる/返却する」は本人のみ行える。

| テスト名 | 確認している仕様 |
|---|---|
| `CreateEquipment_RequiresLogin` | 未ログイン状態で追加しようとすると401エラーになる。 |
| `CreateEquipment_AsNonAdmin_Fails` | 一般メンバーが追加しようとすると403エラーになる。 |
| `CreateEquipment_AsAdmin_Succeeds` | 管理者は備品を追加できる。共用設備(`is_rentable=false`)のデフォルトの状態は「使用中(`InUse`)」（2026-12-17、ユーザー指示により決定）。 |
| `CreateEquipment_RentableWithoutStatus_DefaultsToUnused` | 個人貸与備品(`is_rentable=true`)のデフォルトの状態は「未使用(`Unused`)」（共用設備とはデフォルトが異なる。2026-12-17、ユーザー指示により追加）。 |
| `ListEquipment_VisibleToNonAdminUsers` | 一覧の閲覧は一般メンバーでも可能（管理者専用ではない）。 |
| `BorrowAndReturnRentableEquipment_Succeeds` | 個人貸与備品は、一般メンバーが自分で「借りる/返却する」操作ができる。 |
| `BorrowEquipment_AlreadyBorrowedByOther_Fails` | 既に誰かが借りている備品を別のユーザーが借りようとすると422エラーになる。 |
| `BorrowSharedEquipment_Fails` | 共用設備（`IsRentable=false`）は「借りる」操作自体ができない（422エラー）。 |
| `ReturnEquipment_ByNonBorrower_Fails` | 自分が借りていない備品は返却できない（422エラー。他人の貸出を勝手に解除できないようにするための保護）。 |
| `UpdateEquipment_Status_AsAdmin_Succeeds` | 管理者は備品の状態（故障中等）を更新できる。 |
| `UpdateEquipment_AsNonAdmin_Fails` | 一般メンバーは備品情報を更新しようとすると403エラーになる。 |
| `DeleteEquipment_AsAdmin_Succeeds` | 管理者は備品を削除できる。 |
| `DeleteEquipment_AsNonAdmin_Fails` | 一般メンバーは備品を削除しようとすると403エラーになる。 |
| `UpdateEquipment_ChangeToSharedWhileBorrowed_ClearsBorrower` | レンタル品を共用設備に変更すると、借りている人がいても現在の貸与者が自動的に解消される。 |
| `BorrowEquipment_AutomaticallySwitchesStatusToInUse` | 「未使用」状態の備品を借りると、状態が自動的に「使用中(`InUse`)」に切り替わる（2026-12-17、ユーザー指示により追加）。 |

### このコードから分かる仕様（補足）
- 貸出の履歴は持たず、「現在の貸与者（`CurrentBorrowerId`）のみ」を管理するシンプルな設計にしている
  （ユーザー指示により決定）。
- 状態（`EquipmentStatus`）は「未使用(`Unused`)/使用中(`InUse`)/故障中(`Broken`)/修理中(`UnderRepair`)/
  廃棄予定(`ScheduledForDisposal`)」の5段階（2026-12-17、ユーザー指示により「未使用」を追加し、
  表示順もこの並びに変更。なお、既存DBの値（整数で保存）を壊さないため、C#側の列挙型自体の
  内部値（`InUse=0`等）は変更せず、画面上の並び順（`Equipment.cshtml`のセレクト要素の順序）と
  JS側の対応表（`equipment.js`の`STATUS_LABELS`等）の記載順だけを変更している）。
  デフォルトは共用設備(`IsRentable=false`)と個人貸与備品(`IsRentable=true`)で異なる
  （2026-12-17、ユーザー指示により決定。`EquipmentController.CreateEquipment`参照）。
    - 共用設備: 「使用中」（登録した時点で既にみんなが使っている状態のため）。
    - 個人貸与備品: 「未使用」（まだ誰も借りていない状態のため）。
  （クライアント側がリクエストで`status`を明示的に指定した場合は、そちらが優先される。）
  個人貸与備品を「借りる」操作すると、それまでの状態に関わらず自動的に「使用中」に
  切り替わる（`EquipmentController.BorrowEquipment`参照）。
  「未使用」への切り替えは管理者が手動で行う想定（返却時に自動で「未使用」に戻すことはしていない）。
- 設置場所（`Location`）は任意項目。共用設備・個人貸与備品のどちらにも設定できる。
- 備品の所有者（`CurrentBorrower`）となっていたユーザーが削除された場合、備品自体は消さず
  「誰も借りていない」状態に戻すだけにする（`User:Equipment`の関係は`DeleteBehavior.SetNull`）。

---

## 案件管理機能（`tests_dotnet/ProjectDecember.Api.Tests/ProjectTests.cs`）

ベースURL: `/api/projects`

2026-12-21、ユーザー指示により「案件管理・社員マッチングシステム」の第一段階として追加。
「案件情報の登録・編集」「必要スキルの設定」「案件への社員アサイン」を実装し、
2026-12-23に「社員とのマッチング率算出」を追加した。「稼働状況管理」は今後の段階で追加していく。
閲覧・追加・編集・削除のすべてを管理者のみに限定する（Equipmentと異なり閲覧も管理者限定）。

| テスト名 | 確認している仕様 |
|---|---|
| `CreateProject_RequiresLogin` | 未ログイン状態で追加しようとすると401エラーになる。 |
| `CreateProject_AsNonAdmin_Fails` | 一般メンバーが追加しようとすると403エラーになる。 |
| `ListProjects_AsNonAdmin_Fails` | 一覧の閲覧も一般メンバーには開放しない（403エラー。Equipmentの一覧閲覧とは異なる方針）。 |
| `CreateProject_AsAdmin_Succeeds` | 管理者は案件を必要スキル付きで追加できる。ステータス未指定時のデフォルトは「募集中(`Recruiting`)」。 |
| `UpdateProject_ReplacesRequiredSkills` | 必要スキル(`required_skills`)を送って更新すると、既存の必要スキルが全件入れ替わる（個別の追加・削除APIは持たない）。 |
| `DeleteProject_AsAdmin_Succeeds` | 管理者は案件を削除できる。削除後は該当IDの取得が404になる。 |
| `CreateAssignment_AsAdmin_Succeeds` | 管理者はメンバーを案件にアサインできる（`user_id`・任意の稼働開始日/終了予定日を指定）。レスポンスの`assignments`に反映される。 |
| `CreateAssignment_AsNonAdmin_Fails` | 一般メンバーがアサインしようとすると403エラーになる。 |
| `DeleteAssignment_AsAdmin_RemovesIt` | 管理者はアサインを解除できる。解除後は案件の`assignments`からも消える。 |
| `GetProjectMatches_RequiresLogin` | マッチング度一覧(`GET /api/projects/{id}/matches`)も未ログインなら401エラーになる。 |
| `GetProjectMatches_AsNonAdmin_Fails` | 一般メンバーが取得しようとすると403エラーになる。 |
| `GetProjectMatches_UnknownProject_ReturnsNotFound` | 存在しない案件IDを指定すると404エラーになる。 |
| `GetProjectMatches_ReturnsPercentagePerUser_SortedDescending` | 全社員分のマッチング度(`user_id`・`username`・`match_percentage`)がマッチング度の降順で返る。 |
| `GetProjectMatches_ProjectWithNoRequiredSkills_Returns100ForEveryone` | 案件に必要スキルが1件も無い場合、全社員のマッチング度が100%になる。 |

### マッチング度算出ロジックの単体テスト（`tests_dotnet/ProjectDecember.Api.Tests/ProjectMatchCalculatorTests.cs`）

2026-12-23、ユーザー指示により「案件管理のマッチング度を出したい」という要望を受けて追加。
算出ロジック本体は`Services/ProjectMatchCalculator.cs`にAPIから独立した静的クラスとして実装し、
HTTP経由のテスト（上記`ProjectTests.cs`）とは別に、計算の境界値を細かく検証する。

**アルゴリズムの方針（ユーザーと相談のうえ決定）**:
- スキルレベルはA(4点) > B(3点) > C(2点) > D(1点)、未保有は0点として数値化する。
- 案件の必要スキル1件ごとに「達成度 = 保有レベルの点数 ÷ 必要レベルの点数」（上限100%）を計算する
  （レベル不足でも0/100の二択ではなく部分点を与える方式。例: 必要B・保有Dなら1/3≒33%）。
  必要レベルが指定されていない（レベル不問）スキルは、保有してさえいれば100%とする。
- 案件全体のマッチング度は、必要スキルごとの達成度の単純平均（スキルの重要度による重み付けは
  現時点では行わない。将来的に重要度を追加するならこのクラスを拡張する想定）。
- 案件に必要スキルが1件も無い場合は、スキル面で誰とでもマッチするとみなし常に100%とする。

| テスト名 | 確認している仕様 |
|---|---|
| `NoRequiredSkills_ReturnsFullMatch` | 必要スキルが0件なら100%を返す。 |
| `RequiredSkillNotOwned_ReturnsZero` | 必要スキルを全く保有していなければ0%を返す。 |
| `OwnedLevelExactlyMeetsRequiredLevel_ReturnsFullMatch` | 保有レベルが必要レベルとちょうど同じなら100%。 |
| `OwnedLevelExceedsRequiredLevel_DoesNotExceed100Percent` | 必要レベルを上回っていても100%を超えない（超過分は加点しない）。 |
| `OwnedLevelBelowRequiredLevel_ReturnsPartialScore` | レベル不足の場合、点数比に応じた部分点になる（必要B・保有Dで33%）。 |
| `RequiredLevelIsNull_OwningSkillAtAnyLevelGivesFullMatch` | 必要レベル不問のスキルは、保有していればレベルを問わず100%。 |
| `SkillNameComparison_IsCaseInsensitive` | スキル名の一致判定は大文字小文字を区別しない。 |
| `MultipleRequiredSkills_AveragesAchievementAcrossAll` | 複数の必要スキルがある場合、各スキルの達成度の単純平均になる。 |
| `UnrelatedOwnedSkills_AreIgnored` | 案件に不要な保有スキルはマッチング度に影響しない。 |

### このコードから分かる仕様（補足）
- 案件に必要なスキルは`ProjectRequiredSkill`（名前＋必要習熟レベルA〜D、レベル不問ならnull）で持ち、
  社員の保有スキル`ProfileSkill`と同じ形式にしている。これは今後のマッチング率算出で、両者を
  スキル名で突き合わせる処理を単純化するため（ユーザー指示により決定）。
- 進行状況（`ProjectStatus`）は「募集中(`Recruiting`)/進行中(`InProgress`)/終了(`Finished`)」の3段階。
- 案件へのアサイン(`ProjectAssignment`)は、案件×ユーザーの多対多の中間テーブル。1人のメンバーが
  同じ案件に複数回アサインされること（稼働期間をずらして複数回参加する等）も許可しており、
  一意制約は設けていない（ユーザー指示により決定）。
- アサインごとに稼働開始日・終了予定日を持てる（案件全体の期間`Project.StartDate/EndDate`とは別。
  例: 案件全体は4月〜12月だが、特定のメンバーは6月からの途中参加、等を表現できる）。
- アサインの編集APIはどのメンバーかという点(`UserId`)自体の変更は想定しておらず、稼働期間のみ
  変更できる（割り当て先を変えたい場合は一度削除して登録し直す運用）。
- 案件を削除すると紐づくアサインも自動的にカスケード削除される。ユーザーを削除した場合も同様に、
  そのユーザーのアサイン記録はカスケード削除される（Equipmentの貸与者と異なり、記録を残す必要が
  無いと判断したため）。
- 案件を削除すると紐づく必要スキルも自動的にカスケード削除される（`Project:ProjectRequiredSkill`）。
- `/projects`画面自体はログイン中ユーザー全員に表示されうるが、一覧取得APIが管理者以外を
  401/403で拒否するため、一般メンバーがアクセスすると自動的に`/tasks`へ戻される
  （`wwwroot/js/projects.js`の`loadProjectList`参照）。

## 通知メール機能（ReminderTests.cs、2026-12-25追加、onlineブランチのみ）
- タスクの期限通知（`Models/Task.cs`の`DueDateNotificationSent`、`Services/NotificationBackgroundService.cs`）と、
  ユーザーが自由な日時を指定できる汎用リマインダー(`/api/reminders`、`RemindersController`)の2系統がある。
- 汎用リマインダーのCRUD（作成・一覧・削除）とアクセス制御（未ログイン401、他人のリマインダー削除は404）を
  `ReminderTests.cs`でテストしている。
- **通知メールの実送信自体（`Services/NotificationEmailSender.cs`、Gmail SMTP経由）はテスト対象外。**
  外部のGmailサーバーに実際に接続する処理のため、自動テストでは検証していない（設定値
  `Notification:Email`/`Notification:AppPassword`が無い環境では送信自体をスキップする設計のため、
  テスト環境（InMemory、これらの設定値なし）では送信処理そのものが実行されず、テストに影響しない）。
- タスクの期限通知が「期日当日の0時」「登録時点で既に期日を過ぎている/当日の場合は次回チェック時に送信」
  という判定ロジック自体（`NotificationBackgroundService.SendDueTaskNotificationsAsync`）も、
  バックグラウンド処理の起動タイミングに依存するため自動テストでは未検証（手動確認のみ）。

---

## 未カバーの観点（今後追加検討）
- タスクのタイトルが空文字・16文字以上の場合の挙動（バリデーションエラーになるはずだが、現時点でテスト未作成）。
- パスワードが8文字未満での新規登録時の挙動確認。
- 同時に複数のタスクを作成した際の並び順（作成日時の降順）の確認。
- 繰り返しタスク・社内設備管理のフロント側UI（Pages/Tasks.cshtml、Pages/Equipment.cshtml等）は
  バックエンドAPIの動作確認（curlでの手動確認）のみ行い、ブラウザ上での実際の操作確認はまだ行っていない
  （2026-12-17時点、Claude Code実行環境でブラウザ操作ツールが使えなかったため）。
- 社内ナレッジ管理・Wiki画面（Pages/Wiki.cshtml）は、API呼び出しやDBアクセスを伴わない
  静的なリンク集のため、対応する自動テスト（xUnit）は作成していない（テスト対象となる
  バックエンドロジックが無いため）。`/wiki`がHTTP 200を返すこと、リンク一覧・ナビゲーションの
  タブリンクが表示されることはcurlでの手動確認のみ行った（2026-12-18）。
