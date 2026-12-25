// === このファイルについて ===
// バックエンドAPI（ASP.NET Core側のController群。/api/auth, /api/tasks）とやり取りする
// 処理をまとめた共通モジュール。
// 各画面のJS（login.js, register.js, tasks.js）はこのファイルの関数を呼び出して使う。

/**
 * APIにリクエストを送る共通関数。
 * fetch()をそのまま使うと毎回ヘッダーやエラー処理を書く必要があるため、ここで一元化する。
 *
 * @param {string} path - APIのパス（例: "/auth/login"）
 * @param {string} method - HTTPメソッド（"GET", "POST", "PATCH", "DELETE" など）
 * @param {object|null} body - リクエストボディ（JSONとして送る値。無ければnull）
 * @returns {Promise<{ok: boolean, status: number, data: any}>}
 *          ok: リクエストが成功したか（2xx系か）、status: HTTPステータスコード、data: レスポンスのJSON
 */
async function apiRequest(path, method, body = null) {
    const options = {
        method: method,
        headers: {
            "Content-Type": "application/json",
        },
        // credentials: "same-origin" を指定することで、セッションCookieが
        // リクエストに含まれるようにする（ログイン状態を維持するために必須）。
        credentials: "same-origin",
    };

    if (body !== null) {
        options.body = JSON.stringify(body);
    }

    const response = await fetch(path, options);

    // レスポンスボディが無い場合（204 No Contentなど）はJSONパースをスキップする。
    let data = null;
    const text = await response.text();
    if (text) {
        data = JSON.parse(text);
    }

    return { ok: response.ok, status: response.status, data: data };
}

// 各APIエンドポイントに対応する、呼び出しやすい形の関数をまとめて用意する。
// （画面側のJSは fetch や apiRequest を直接呼ばず、常にこの api.〇〇() 経由でAPIを呼ぶ）
const api = {
    // 新規ユーザー登録。AuthController.Register に対応。
    register: (username, password) =>
        apiRequest("/api/auth/register", "POST", { username, password }),

    // ログイン。成功するとサーバー側でセッションCookieが発行される。AuthController.Login に対応。
    login: (username, password) =>
        apiRequest("/api/auth/login", "POST", { username, password }),

    // ログアウト。AuthController.Logout に対応。
    logout: () => apiRequest("/api/auth/logout", "POST"),

    // ログイン中のユーザー情報を取得する。未ログインなら401が返る。AuthController.Me に対応。
    me: () => apiRequest("/api/auth/me", "GET"),

    // アカウント削除（本人確認のためパスワードが必要）。AuthController.DeleteAccount に対応。
    deleteAccount: (password) => apiRequest("/api/auth/me", "DELETE", { password }),

    // ログイン中ユーザー自身のタスク一覧を取得する。TasksController.ListTasks に対応。
    // categoryId を指定すると、そのカテゴリーのタスクだけに絞り込める（未指定なら全件）。
    // priority（"High"/"Medium"/"Low"）を指定すると、その優先度のタスクだけに絞り込める
    // （2026-12-17、ユーザー指示により追加）。
    // search を指定すると、タイトル・詳細のどちらかに検索語を含むタスクだけに絞り込める
    // （2026-12-17、ユーザー指示によりキーワード検索機能を追加）。
    listTasks: (categoryId, priority, search) => {
        const params = new URLSearchParams();
        if (categoryId) {
            params.set("category_id", categoryId);
        }
        if (priority) {
            params.set("priority", priority);
        }
        if (search) {
            params.set("search", search);
        }
        const query = params.toString();
        return apiRequest(query ? `/api/tasks?${query}` : "/api/tasks", "GET");
    },

    // タスクを新規作成する。TasksController.CreateTask に対応。
    // priority は "High"/"Medium"/"Low" の文字列（2026-12-17、ユーザー指示により追加。
    // 省略するとサーバー側モデルのデフォルト「Medium」になる）。
    createTask: (title, description, dueDate, categoryId, priority) =>
        apiRequest("/api/tasks", "POST", {
            title: title,
            description: description || null,
            due_date: dueDate || null,
            category_id: categoryId || null,
            priority: priority || undefined,
        }),

    // タスクを部分更新する（fieldsに渡したキーだけが更新される）。TasksController.UpdateTask に対応。
    updateTask: (taskId, fields) => apiRequest(`/api/tasks/${taskId}`, "PATCH", fields),

    // タスクを削除する。TasksController.DeleteTask に対応。
    deleteTask: (taskId) => apiRequest(`/api/tasks/${taskId}`, "DELETE"),

    // 全ユーザーの一覧を取得する（管理者専用）。AdminController.ListUsers に対応。
    listUsers: () => apiRequest("/api/admin/users", "GET"),

    // 指定ユーザーを管理者に昇格させる（管理者専用）。AdminController.PromoteToAdmin に対応。
    promoteUser: (userId) => apiRequest(`/api/admin/users/${userId}/promote`, "POST"),

    // 指定ユーザーを一般メンバーに降格させる（管理者専用）。AdminController.DemoteToMember に対応。
    demoteUser: (userId) => apiRequest(`/api/admin/users/${userId}/demote`, "POST"),

    // 指定ユーザーのプロフィール（スキルシート）を閲覧する（管理者専用、読み取り専用）。
    // AdminController.GetUserProfile に対応。
    getUserProfile: (userId) => apiRequest(`/api/admin/users/${userId}/profile`, "GET"),

    // ログイン中ユーザー自身のカテゴリー一覧を取得する。CategoriesController.ListCategories に対応。
    listCategories: () => apiRequest("/api/categories", "GET"),

    // 新しいカテゴリーを作成する。CategoriesController.CreateCategory に対応。
    createCategory: (name) => apiRequest("/api/categories", "POST", { name }),

    // ログイン中ユーザー自身のプロフィール（スキルシート）を取得する。ProfileController.GetMyProfile に対応。
    getProfile: () => apiRequest("/api/profile", "GET"),

    // ログイン中ユーザー自身のプロフィールを更新する（全項目まとめて上書き）。ProfileController.UpdateMyProfile に対応。
    updateProfile: (profile) => apiRequest("/api/profile", "PUT", profile),

    // タスク統計（合計/完了/未完了数、優先度別内訳、週ごとの完了数）を取得する。
    // StatsController.GetSummary に対応（2026-12-17、ユーザー指示により追加）。
    getStatsSummary: () => apiRequest("/api/stats/summary", "GET"),

    // 新しい繰り返しタスクを作成する（毎日/毎週/毎月の間隔・期間を指定し、
    // 該当する日付の数だけ通常のタスクが一括生成される）。
    // RecurringTasksController.CreateRecurringTask に対応（2026-12-17、ユーザー指示により追加）。
    // daysOfWeek（毎週のときのみ必須）は 0=日曜〜6=土曜 の数値の配列。
    // dayOfMonth（毎月のときのみ必須）は1〜31の日付。
    createRecurringTask: (fields) => apiRequest("/api/recurring-tasks", "POST", fields),

    // 社内設備・備品の一覧を取得する（ログイン中の全ユーザーが閲覧可能）。
    // EquipmentController.ListEquipment に対応（2026-12-17、ユーザー指示により追加）。
    listEquipment: () => apiRequest("/api/equipment", "GET"),

    // 新しい備品を登録する（管理者専用）。EquipmentController.CreateEquipment に対応。
    // isRentableがtrueなら「個人貸与備品」、falseなら「共用設備」として登録される。
    createEquipment: (name, isRentable, location) =>
        apiRequest("/api/equipment", "POST", {
            name: name,
            is_rentable: isRentable,
            location: location || null,
        }),

    // 備品情報を部分更新する（管理者専用。fieldsに渡したキーだけが更新される）。
    // EquipmentController.UpdateEquipment に対応。
    updateEquipment: (equipmentId, fields) => apiRequest(`/api/equipment/${equipmentId}`, "PATCH", fields),

    // 備品を削除する（管理者専用）。EquipmentController.DeleteEquipment に対応。
    deleteEquipment: (equipmentId) => apiRequest(`/api/equipment/${equipmentId}`, "DELETE"),

    // ログイン中ユーザー自身が備品を借りる（個人貸与備品のみ）。EquipmentController.BorrowEquipment に対応。
    borrowEquipment: (equipmentId) => apiRequest(`/api/equipment/${equipmentId}/borrow`, "POST"),

    // ログイン中ユーザー自身が、自分が借りている備品を返却する。EquipmentController.ReturnEquipment に対応。
    returnEquipment: (equipmentId) => apiRequest(`/api/equipment/${equipmentId}/return`, "POST"),

    // 案件の一覧を取得する（管理者専用）。ProjectController.ListProjects に対応
    // （2026-12-21、ユーザー指示により案件管理・社員マッチング機能を追加した際に追加）。
    listProjects: () => apiRequest("/api/projects", "GET"),

    // 案件を新規登録する（管理者専用）。ProjectController.CreateProject に対応。
    // requiredSkillsは [{ name: "C#", required_level: "A" }, ...] の形の配列。
    createProject: (fields) => apiRequest("/api/projects", "POST", fields),

    // 案件情報を部分更新する（管理者専用。fieldsに渡したキーだけが更新される）。
    // ProjectController.UpdateProject に対応。
    updateProject: (projectId, fields) => apiRequest(`/api/projects/${projectId}`, "PATCH", fields),

    // 案件を削除する（管理者専用）。ProjectController.DeleteProject に対応。
    deleteProject: (projectId) => apiRequest(`/api/projects/${projectId}`, "DELETE"),

    // 案件にメンバーをアサインする（管理者専用）。ProjectController.CreateAssignment に対応
    // （2026-12-21、ユーザー指示により「案件への社員アサイン」機能を追加した際に追加）。
    createAssignment: (projectId, fields) => apiRequest(`/api/projects/${projectId}/assignments`, "POST", fields),

    // アサインの稼働期間を編集する（管理者専用）。ProjectController.UpdateAssignment に対応。
    updateAssignment: (projectId, assignmentId, fields) =>
        apiRequest(`/api/projects/${projectId}/assignments/${assignmentId}`, "PATCH", fields),

    // アサインを解除する（管理者専用）。ProjectController.DeleteAssignment に対応。
    deleteAssignment: (projectId, assignmentId) =>
        apiRequest(`/api/projects/${projectId}/assignments/${assignmentId}`, "DELETE"),

    // 案件の必要スキルに対する、全社員のマッチング度一覧を取得する（管理者専用）。
    // ProjectController.GetProjectMatches に対応（2026-12-23、ユーザー指示によりマッチング度
    // 算出機能を追加した際に追加）。マッチング度の高い順に並んだ配列が返る。
    getProjectMatches: (projectId) => apiRequest(`/api/projects/${projectId}/matches`, "GET"),

    // ログイン中ユーザー自身の汎用リマインダー一覧を取得する。RemindersController.ListReminders に対応
    // （2026-12-25、ユーザー指示により通知メール機能を追加した際に追加）。
    listReminders: () => apiRequest("/api/reminders", "GET"),

    // 新しいリマインダーを作成する。notifyAtはISO形式の日時文字列（<input type="datetime-local">の値）。
    // RemindersController.CreateReminder に対応。
    createReminder: (title, memo, notifyAt) =>
        apiRequest("/api/reminders", "POST", {
            title: title,
            memo: memo || null,
            notify_at: notifyAt,
        }),

    // リマインダーを削除する。RemindersController.DeleteReminder に対応。
    deleteReminder: (reminderId) => apiRequest(`/api/reminders/${reminderId}`, "DELETE"),
};
