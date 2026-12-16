// === このファイルについて ===
// タスク一覧画面（Pages/Tasks.cshtml）専用のロジック。本アプリのメイン画面を動かすスクリプト。
// タスクの作成・一覧表示・編集・削除・完了切替、およびログアウト・アカウント削除の処理を行う。

const errorMessageEl = document.getElementById("error-message");
const tasksCurrentUsernameEl = document.getElementById("tasks-current-username");
const logoutButton = document.getElementById("logout-button");
const taskCreateForm = document.getElementById("task-create-form");
const taskListEl = document.getElementById("task-list");
const taskItemTemplate = document.getElementById("task-item-template");

// カテゴリーまわりの要素。
const taskCategorySelect = document.getElementById("task-category-select");
const taskNewCategoryNameInput = document.getElementById("task-new-category-name");
const categoryFilterSelect = document.getElementById("category-filter-select");

// サーバーから取得したカテゴリー一覧（id, name）をキャッシュしておき、
// タスク一覧の再描画のたびに毎回問い合わせなくて済むようにする。
let categoriesCache = [];

// アカウント削除まわりの要素。
const deleteAccountButton = document.getElementById("delete-account-button");
const deleteAccountModal = document.getElementById("delete-account-modal");
const deleteAccountForm = document.getElementById("delete-account-form");
const deleteAccountPasswordInput = document.getElementById("delete-account-password");
const deleteAccountCancelButton = document.getElementById("delete-account-cancel-button");
const deleteAccountErrorEl = document.getElementById("delete-account-error");

// 画面上部のエラーメッセージ欄にメッセージを表示する。
function showError(message) {
    errorMessageEl.textContent = message;
    errorMessageEl.hidden = false;
}

/**
 * <select> 要素に、カテゴリー一覧をoptionとして追加する。
 * 固定の選択肢（「カテゴリーなし」「すべて」「新しいカテゴリーを作成」等）は
 * HTML側に既に書かれているので、それより後ろに既存カテゴリーのoptionだけを追加する。
 * 呼び出すたびに以前追加したoption（data-category-option属性付き）だけを削除してから作り直す。
 */
function populateCategoryOptions(selectEl, categories) {
    selectEl.querySelectorAll("option[data-category-option]").forEach((option) => option.remove());

    for (const category of categories) {
        const option = document.createElement("option");
        option.value = String(category.id);
        option.textContent = category.name;
        option.dataset.categoryOption = "true";
        selectEl.appendChild(option);
    }
}

/**
 * サーバーからカテゴリー一覧を取得し、キャッシュと各種<select>の選択肢を更新する。
 * タスク新規作成フォームの選択肢と、カテゴリー絞り込みドロップダウンの両方を更新する
 * （タスクごとの編集フォームの選択肢は、タスク一覧を描画するたびに個別に設定する）。
 */
async function loadCategories() {
    const result = await api.listCategories();
    if (!result.ok) {
        showError("カテゴリー一覧の取得に失敗しました");
        return;
    }

    categoriesCache = result.data;

    // task-category-select は「カテゴリーなし」「新しいカテゴリーを作成...」の間に既存カテゴリーを挟みたいので、
    // 「新しいカテゴリーを作成...」optionの直前に挿入する。
    const newCategoryOption = taskCategorySelect.querySelector('option[value="__new__"]');
    taskCategorySelect.querySelectorAll("option[data-category-option]").forEach((option) => option.remove());
    for (const category of categoriesCache) {
        const option = document.createElement("option");
        option.value = String(category.id);
        option.textContent = category.name;
        option.dataset.categoryOption = "true";
        taskCategorySelect.insertBefore(option, newCategoryOption);
    }

    populateCategoryOptions(categoryFilterSelect, categoriesCache);
}

// 「新しいカテゴリーを作成...」を選んだときだけ、カテゴリー名の入力欄を表示する。
taskCategorySelect.addEventListener("change", () => {
    taskNewCategoryNameInput.hidden = taskCategorySelect.value !== "__new__";
    if (taskCategorySelect.value !== "__new__") {
        taskNewCategoryNameInput.value = "";
    }
});

// カテゴリーで絞り込みが変更されたら、一覧を再取得する。
categoryFilterSelect.addEventListener("change", () => {
    loadTasks();
});

/**
 * タスク1件分のデータから、画面に表示するli要素を組み立てる。
 * HTML側の <template id="task-item-template"> をコピーして中身を埋める方式にしている。
 */
function buildTaskElement(task) {
    // templateの中身（content）をディープコピーして、元のtemplateを汚さないようにする。
    const fragment = taskItemTemplate.content.cloneNode(true);
    const li = fragment.querySelector(".task-item");

    // data-task-id属性に紐づけておくことで、後から「どのタスクの行か」を特定できるようにする。
    li.dataset.taskId = task.id;
    if (task.is_done) {
        li.classList.add("is-done");
    }

    // 完了/未完了を切り替える「完了」ボタン。チェックボックスではなくボタンの見た目（is-active）で状態を表す。
    const doneButton = li.querySelector(".task-done-button");
    doneButton.classList.toggle("is-active", task.is_done);

    // 表示モード側の要素（通常時に見えている部分）。
    const viewEl = li.querySelector(".task-view");
    const titleEl = li.querySelector(".task-title");
    const descriptionEl = li.querySelector(".task-description");
    const dueDateEl = li.querySelector(".task-due-date");
    const categoryBadgeEl = li.querySelector(".task-category-badge");

    // 編集モード側の要素（編集ボタンを押したときだけ見える部分）。
    const editForm = li.querySelector(".task-edit-form");
    const editTitleInput = li.querySelector(".task-edit-title");
    const editDescriptionInput = li.querySelector(".task-edit-description");
    const editDueDateInput = li.querySelector(".task-edit-due-date");
    const editCategorySelect = li.querySelector(".task-edit-category-select");
    const editButton = li.querySelector(".task-edit-button");
    const cancelButton = li.querySelector(".task-edit-cancel-button");

    /**
     * 画面表示用の文字列を、現在のtaskオブジェクトの内容で更新する。
     * 作成時・編集保存時の両方から呼び出す共通処理。
     */
    function renderView(currentTask) {
        titleEl.textContent = currentTask.title;
        descriptionEl.textContent = currentTask.description || "";
        dueDateEl.textContent = currentTask.due_date ? `期限: ${currentTask.due_date}` : "";
        categoryBadgeEl.textContent = currentTask.category_name || "";
    }

    renderView(task);

    // 「完了」ボタンが押されたら、現在と逆の完了状態をAPIに送る。
    doneButton.addEventListener("click", async () => {
        const newIsDone = !task.is_done;
        const result = await api.updateTask(task.id, { is_done: newIsDone });
        if (result.ok) {
            task.is_done = newIsDone;
            doneButton.classList.toggle("is-active", newIsDone);
            li.classList.toggle("is-done", newIsDone);
        } else {
            // 失敗した場合は何も変えず、ユーザーに分かるようにする。
            showError("タスクの更新に失敗しました");
        }
    });

    // 削除ボタンが押されたら、APIで削除してから画面上の要素も取り除く。
    const deleteButton = li.querySelector(".task-delete-button");
    deleteButton.addEventListener("click", async () => {
        const result = await api.deleteTask(task.id);
        if (result.ok) {
            li.remove();
        } else {
            showError("タスクの削除に失敗しました");
        }
    });

    // 編集ボタンが押されたら、表示モードを隠して編集モード（フォーム）を表示する。
    // その際、現在の値をフォームの入力欄に流し込んでおく（何もしていない状態からの編集を防ぐ）。
    editButton.addEventListener("click", () => {
        editTitleInput.value = task.title;
        editDescriptionInput.value = task.description || "";
        editDueDateInput.value = task.due_date || "";

        // 編集フォームのカテゴリー選択肢を、現在のカテゴリー一覧で作り直してから、
        // このタスクの現在のカテゴリーを選択済みにする。
        populateCategoryOptions(editCategorySelect, categoriesCache);
        editCategorySelect.value = task.category_id ? String(task.category_id) : "";

        viewEl.hidden = true;
        editForm.hidden = false;
    });

    // キャンセルボタンが押されたら、入力内容を保存せずに表示モードへ戻す。
    cancelButton.addEventListener("click", () => {
        editForm.hidden = true;
        viewEl.hidden = false;
    });

    // 編集フォームの送信（保存ボタン）処理。
    editForm.addEventListener("submit", async (event) => {
        event.preventDefault();

        const result = await api.updateTask(task.id, {
            title: editTitleInput.value,
            description: editDescriptionInput.value || null,
            due_date: editDueDateInput.value || null,
            // 選択肢が空（「カテゴリーなし」）ならnullを送って未分類に戻す。
            category_id: editCategorySelect.value ? Number(editCategorySelect.value) : null,
        });

        if (result.ok) {
            // サーバーから返ってきた最新の内容でtaskオブジェクト自体も更新しておく
            // （再度編集ボタンを押したときに古い値が出ないようにするため）。
            task.title = result.data.title;
            task.description = result.data.description;
            task.due_date = result.data.due_date;
            task.category_id = result.data.category_id;
            task.category_name = result.data.category_name;

            renderView(task);
            editForm.hidden = true;
            viewEl.hidden = false;
        } else {
            showError("タスクの編集に失敗しました");
        }
    });

    return li;
}

/**
 * サーバーから最新のタスク一覧を取得し、画面に描画し直す。
 * カテゴリー絞り込みドロップダウンで選択中の値があれば、そのカテゴリーだけに絞り込む。
 */
async function loadTasks() {
    const selectedCategoryId = categoryFilterSelect.value || null;
    const result = await api.listTasks(selectedCategoryId);

    if (!result.ok) {
        showError("タスク一覧の取得に失敗しました");
        return;
    }

    // 一覧を描画し直す前に、既存の表示内容をすべて空にする。
    taskListEl.innerHTML = "";

    for (const task of result.data) {
        taskListEl.appendChild(buildTaskElement(task));
    }
}

/**
 * ログイン状態を確認する。
 * 未ログインの場合はログイン画面にリダイレクトする
 * （このページは本来ログイン必須だが、直接URLを叩かれた場合の保険として行う）。
 * 役割バッジ等の表示自体はヘッダー共通スクリプト（js/header.js）が担当するが、
 * ログアウトボタンの隣の「◯◯さん」表示はこのページ固有の見た目のためここで行う。
 */
async function requireLogin() {
    const result = await api.me();

    if (!result.ok) {
        window.location.href = "/login";
        return;
    }

    tasksCurrentUsernameEl.textContent = `${result.data.username}さん`;
}

// タスク新規作成フォームの送信処理。
taskCreateForm.addEventListener("submit", async (event) => {
    event.preventDefault();

    const titleInput = document.getElementById("task-title");
    const descriptionInput = document.getElementById("task-description");
    const dueDateInput = document.getElementById("task-due-date");

    // カテゴリーの指定方法は3通り: 「カテゴリーなし」(空文字)、既存カテゴリーのID、
    // 「新しいカテゴリーを作成」(__new__、入力欄に名前を入れてもらう)。
    let categoryId = null;
    if (taskCategorySelect.value === "__new__") {
        const newName = taskNewCategoryNameInput.value.trim();
        if (!newName) {
            showError("新しいカテゴリー名を入力してください");
            return;
        }
        const createCategoryResult = await api.createCategory(newName);
        if (!createCategoryResult.ok) {
            const detail = createCategoryResult.data && createCategoryResult.data.detail
                ? createCategoryResult.data.detail
                : "カテゴリーの作成に失敗しました";
            showError(detail);
            return;
        }
        categoryId = createCategoryResult.data.id;
        // 新しく作ったカテゴリーを選択肢（フォーム・絞り込み双方）にも反映しておく。
        await loadCategories();
    } else if (taskCategorySelect.value) {
        categoryId = Number(taskCategorySelect.value);
    }

    const result = await api.createTask(
        titleInput.value,
        descriptionInput.value,
        dueDateInput.value,
        categoryId
    );

    if (result.ok) {
        // 作成に成功したらフォームを空にして、一覧を再読み込みする。
        taskCreateForm.reset();
        taskNewCategoryNameInput.hidden = true;
        await loadTasks();
    } else {
        showError("タスクの作成に失敗しました");
    }
});

// ログアウトボタンの処理。
logoutButton.addEventListener("click", async () => {
    await api.logout();
    window.location.href = "/login";
});

// 「アカウント削除」ボタンを押したら確認モーダルを表示する。
deleteAccountButton.addEventListener("click", () => {
    deleteAccountPasswordInput.value = "";
    deleteAccountErrorEl.hidden = true;
    deleteAccountModal.hidden = false;
});

// モーダルの「キャンセル」ボタンでモーダルを閉じる。
deleteAccountCancelButton.addEventListener("click", () => {
    deleteAccountModal.hidden = true;
});

// モーダルの確認フォーム（パスワード入力→削除する）の送信処理。
deleteAccountForm.addEventListener("submit", async (event) => {
    event.preventDefault();

    const result = await api.deleteAccount(deleteAccountPasswordInput.value);

    if (result.ok) {
        // アカウント削除が成功したら、ログイン画面に戻す。
        window.location.href = "/login";
    } else {
        // パスワードが違う場合（403）など、モーダル内にエラーを表示する
        // （画面全体のエラー欄ではなく、モーダル内の専用エラー欄を使う）。
        const detail = result.data && result.data.detail ? result.data.detail : "アカウントの削除に失敗しました";
        deleteAccountErrorEl.textContent = detail;
        deleteAccountErrorEl.hidden = false;
    }
});

// ページが読み込まれたタイミングで、ユーザー情報・カテゴリー一覧・タスク一覧を取得する。
// カテゴリー一覧はタスク一覧の描画（カテゴリーバッジ表示）より先に揃えておく必要があるため、
// loadTasks() より前に完了させる。
(async () => {
    await requireLogin();
    await loadCategories();
    await loadTasks();
})();
