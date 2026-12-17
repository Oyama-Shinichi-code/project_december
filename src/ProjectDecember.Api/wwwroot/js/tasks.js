// === このファイルについて ===
// タスク一覧画面（Pages/Tasks.cshtml）専用のロジック。本アプリのメイン画面を動かすスクリプト。
// タスクの作成・一覧表示・編集・削除・完了切替、およびログアウト・アカウント削除の処理を行う。

const errorMessageEl = document.getElementById("error-message");
const tasksCurrentUsernameEl = document.getElementById("tasks-current-username");
const logoutButton = document.getElementById("logout-button");
const taskCreateForm = document.getElementById("task-create-form");
const taskTitleInput = document.getElementById("task-title");
const taskListEl = document.getElementById("task-list");
const taskItemTemplate = document.getElementById("task-item-template");

// カテゴリーまわりの要素。
const taskCategorySelect = document.getElementById("task-category-select");
const taskNewCategoryNameInput = document.getElementById("task-new-category-name");
const categoryFilterSelect = document.getElementById("category-filter-select");
const priorityFilterSelect = document.getElementById("priority-filter-select");
// キーワード検索欄（タイトル・詳細が対象。2026-12-17、ユーザー指示により追加）。
const searchFilterInput = document.getElementById("search-filter-input");

// 優先度（高/中/低）まわりの要素（2026-12-17、ユーザー指示により追加）。
const taskPrioritySelect = document.getElementById("task-priority-select");

// 繰り返しタスクまわりの要素（2026-12-17、ユーザー指示により追加）。
// チェックボックスON/OFFで.task-recurring-panelの表示を切り替え、間隔(毎日/毎週/毎月)に
// 応じて曜日チェックボックス欄・日付指定欄の表示も切り替える（RecurringTasksController参照）。
const taskRecurringCheckbox = document.getElementById("task-recurring-checkbox");
const taskRecurringPanel = document.getElementById("task-recurring-panel");
const taskRecurringTypeSelect = document.getElementById("task-recurring-type-select");
const taskRecurringWeekdayField = document.getElementById("task-recurring-weekday-field");
const taskRecurringWeekdayCheckboxes = document.querySelectorAll(".task-recurring-weekday-checkbox");
const taskRecurringDayOfMonthField = document.getElementById("task-recurring-day-of-month-field");
const taskRecurringDayOfMonthInput = document.getElementById("task-recurring-day-of-month-input");
const taskRecurringStartDateInput = document.getElementById("task-recurring-start-date-input");
const taskRecurringEndDateInput = document.getElementById("task-recurring-end-date-input");
const taskDueDateInput = document.getElementById("task-due-date");

// 優先度の値（サーバーとやり取りするJSON上の値"High"/"Medium"/"Low"）と、
// 画面表示用の日本語ラベル・色分け用CSSクラスの対応表。一覧・カレンダー・編集フォームなど
// 複数箇所で同じ対応関係を使うため、ここに1箇所だけ定義する。
const PRIORITY_LABELS = { High: "高", Medium: "中", Low: "低" };
const PRIORITY_BADGE_CLASSES = {
    High: "is-priority-high",
    Medium: "is-priority-medium",
    Low: "is-priority-low",
};

// 一覧/カレンダー表示切り替えまわりの要素（2026-12-17、ユーザー指示によりカレンダー表示を追加）。
const viewListButton = document.getElementById("view-list-button");
const viewCalendarButton = document.getElementById("view-calendar-button");
const listViewEl = document.getElementById("list-view");
const calendarViewEl = document.getElementById("calendar-view");
const calendarNoDueListEl = document.getElementById("calendar-no-due-list");
const calendarPrevButton = document.getElementById("calendar-prev-button");
const calendarNextButton = document.getElementById("calendar-next-button");
const calendarMonthLabelEl = document.getElementById("calendar-month-label");
const calendarGridEl = document.getElementById("calendar-grid");

// カレンダー上のタスクをクリックしたときに出す詳細モーダルまわりの要素
// （2026-12-17、ユーザー指示により追加。中身（calendar-task-modal-body）は空のままにしておき、
// JS側で一覧表示と同じbuildTaskElement()の戻り値をそのまま差し込む。そうすることで、
// 一覧表示で見えていた内容・機能（詳細・期限・カテゴリー・編集・削除・完了切替）を
// モーダル側だけ実装し忘れて表示が食い違う、ということが起きないようにする）。
const calendarTaskModal = document.getElementById("calendar-task-modal");
const calendarTaskModalBodyEl = document.getElementById("calendar-task-modal-body");
const calendarTaskModalCloseButton = document.getElementById("calendar-task-modal-close-button");

// カレンダーの日付セルの「＋」ボタンから新規タスクを作成するモーダルまわりの要素
// （2026-12-17、ユーザー指示により追加）。
const calendarCreateTaskModal = document.getElementById("calendar-create-task-modal");
const calendarCreateTaskErrorEl = document.getElementById("calendar-create-task-error");
const calendarCreateTaskForm = document.getElementById("calendar-create-task-form");
const calendarCreateTaskTitleInput = document.getElementById("calendar-create-task-title");
const calendarCreateTaskDescriptionInput = document.getElementById("calendar-create-task-description");
const calendarCreateTaskDueDateInput = document.getElementById("calendar-create-task-due-date");
const calendarCreateTaskPrioritySelect = document.getElementById("calendar-create-task-priority-select");
const calendarCreateTaskCategorySelect = document.getElementById("calendar-create-task-category-select");
const calendarCreateTaskNewCategoryNameInput = document.getElementById("calendar-create-task-new-category-name");
const calendarCreateTaskCancelButton = document.getElementById("calendar-create-task-cancel-button");

// 現在どちらの表示を選んでいるか（"list" または "calendar"）。
let currentView = "list";

// カレンダーに表示中の年・月（monthは0始まり、JSのDateに合わせる）。初期値は今日の年月。
const today = new Date();
let calendarYear = today.getFullYear();
let calendarMonth = today.getMonth();

// サーバーから取得したカテゴリー一覧（id, name）をキャッシュしておき、
// タスク一覧の再描画のたびに毎回問い合わせなくて済むようにする。
let categoriesCache = [];

// サーバーから取得した最新のタスク一覧をキャッシュしておく。
// 一覧表示とカレンダー表示の両方がこのキャッシュを参照するため、
// 月を移動するだけ（タスクの内容は変わらない）ならAPIを呼び直さずに再描画できる。
let tasksCache = [];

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
 * タスク新規作成フォームでのカテゴリー指定（「カテゴリーなし」/既存カテゴリー/新規作成）を解決し、
 * 作成すべきcategoryId（未分類ならnull）を返す。画面上部の新規作成フォームと、カレンダーの
 * 「＋」ボタンから開く新規作成モーダルの両方で同じ処理が必要なため共通化した
 * （2026-12-17、ユーザー指示によりカレンダーからの新規作成に対応した際に抽出）。
 * 「新しいカテゴリーを作成」を選んでいる場合は実際にAPIへカテゴリー作成を依頼し、
 * 失敗したらshowErrorFn（呼び出し元のエラー表示欄に合わせたコールバック）でエラーを出して
 * { ok: false } を返す。
 */
async function resolveCategoryIdForNewTask(selectEl, newNameInputEl, showErrorFn) {
    if (selectEl.value === "__new__") {
        const newName = newNameInputEl.value.trim();
        if (!newName) {
            showErrorFn("新しいカテゴリー名を入力してください");
            return { ok: false };
        }
        const createCategoryResult = await api.createCategory(newName);
        if (!createCategoryResult.ok) {
            const detail = createCategoryResult.data && createCategoryResult.data.detail
                ? createCategoryResult.data.detail
                : "カテゴリーの作成に失敗しました";
            showErrorFn(detail);
            return { ok: false };
        }
        // 新しく作ったカテゴリーを選択肢（新規作成フォーム・絞り込み双方）にも反映しておく。
        await loadCategories();
        return { ok: true, categoryId: createCategoryResult.data.id };
    }

    if (selectEl.value) {
        return { ok: true, categoryId: Number(selectEl.value) };
    }

    return { ok: true, categoryId: null };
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
 * 「カテゴリーなし」「新しいカテゴリーを作成...」の間に既存カテゴリーを挟みたい<select>
 * （タスク新規作成フォーム、カレンダーの「＋」ボタンから開く新規作成モーダル）向けに、
 * 「新しいカテゴリーを作成...」optionの直前へ既存カテゴリーのoptionを挿入し直す。
 */
function populateCategoryOptionsBeforeNewOption(selectEl, categories) {
    const newCategoryOption = selectEl.querySelector('option[value="__new__"]');
    selectEl.querySelectorAll("option[data-category-option]").forEach((option) => option.remove());
    for (const category of categories) {
        const option = document.createElement("option");
        option.value = String(category.id);
        option.textContent = category.name;
        option.dataset.categoryOption = "true";
        selectEl.insertBefore(option, newCategoryOption);
    }
}

/**
 * サーバーからカテゴリー一覧を取得し、キャッシュと各種<select>の選択肢を更新する。
 * タスク新規作成フォーム（画面上部・カレンダーの「＋」ボタン双方）の選択肢と、
 * カテゴリー絞り込みドロップダウンを更新する
 * （タスクごとの編集フォームの選択肢は、タスク一覧を描画するたびに個別に設定する）。
 */
async function loadCategories() {
    const result = await api.listCategories();
    if (!result.ok) {
        showError("カテゴリー一覧の取得に失敗しました");
        return;
    }

    categoriesCache = result.data;

    populateCategoryOptionsBeforeNewOption(taskCategorySelect, categoriesCache);
    populateCategoryOptionsBeforeNewOption(calendarCreateTaskCategorySelect, categoriesCache);
    populateCategoryOptions(categoryFilterSelect, categoriesCache);
}

// 「新しいカテゴリーを作成...」を選んだときだけ、カテゴリー名の入力欄を表示する。
taskCategorySelect.addEventListener("change", () => {
    taskNewCategoryNameInput.hidden = taskCategorySelect.value !== "__new__";
    if (taskCategorySelect.value !== "__new__") {
        taskNewCategoryNameInput.value = "";
    }
});

// カレンダーの「＋」ボタンから開く新規作成モーダルでも同様に切り替える。
calendarCreateTaskCategorySelect.addEventListener("change", () => {
    calendarCreateTaskNewCategoryNameInput.hidden = calendarCreateTaskCategorySelect.value !== "__new__";
    if (calendarCreateTaskCategorySelect.value !== "__new__") {
        calendarCreateTaskNewCategoryNameInput.value = "";
    }
});

// カテゴリー・優先度の絞り込みが変更されたら、一覧を再取得する。
categoryFilterSelect.addEventListener("change", () => {
    loadTasks();
});

priorityFilterSelect.addEventListener("change", () => {
    loadTasks();
});

// キーワード検索は入力のたびにリアルタイムで絞り込む。ただし1文字ごとに即APIを叩くと
// 入力中に何度もリクエストが発生してしまうため、入力が止まってから300ms後に実行する
// （デバウンス処理。連続して呼ばれたときは直前のタイマーを取り消して最後の1回だけ実行する）。
let searchDebounceTimerId = null;
searchFilterInput.addEventListener("input", () => {
    if (searchDebounceTimerId !== null) {
        clearTimeout(searchDebounceTimerId);
    }
    searchDebounceTimerId = setTimeout(() => {
        searchDebounceTimerId = null;
        loadTasks();
    }, 300);
});

// === 文字の「表示幅」計算（全角=2, 半角=1） ===
// タイトルの文字数制限・詳細欄の折り返し幅を、単純な文字数ではなく見た目の幅で揃えるための
// ロジック（2026-12-16、ユーザー指示により導入。全角だけなら従来通りの文字数、半角を混ぜれば
// その分多く入力・表示できるようにする）。
// サーバー側 Services/TextWidthHelper.cs と同じ判定基準で実装している（複製のため、
// 判定範囲を変える場合は両方を同時に直すこと）。

/** 指定したUnicodeコードポイントが全角（表示幅2）に該当するかどうかを判定する。 */
function isWideCodePoint(codePoint) {
    return (codePoint >= 0x1100 && codePoint <= 0x115F) // ハングル字母
        || codePoint === 0x2329 || codePoint === 0x232A
        || (codePoint >= 0x2E80 && codePoint <= 0xA4CF && codePoint !== 0x303F) // CJK部首・ひらがな・カタカナ・漢字 等
        || (codePoint >= 0xAC00 && codePoint <= 0xD7A3) // ハングル音節
        || (codePoint >= 0xF900 && codePoint <= 0xFAFF) // CJK互換漢字
        || (codePoint >= 0xFE30 && codePoint <= 0xFE6F) // CJK互換形
        || (codePoint >= 0xFF00 && codePoint <= 0xFF60) // 全角英数字・全角記号（半角カナは含まない）
        || (codePoint >= 0xFFE0 && codePoint <= 0xFFE6) // 全角通貨記号等
        || (codePoint >= 0x20000 && codePoint <= 0x3FFFD); // CJK拡張漢字等
}

/** 文字列全体の表示幅（全角=2, 半角=1の合計）を計算する。 */
function getDisplayWidth(text) {
    let width = 0;
    for (const ch of text) {
        // for...ofはサロゲートペア（絵文字等）も1つの文字として正しく扱ってくれる。
        width += isWideCodePoint(ch.codePointAt(0)) ? 2 : 1;
    }
    return width;
}

/**
 * 文字列を、表示幅が指定値を超えない範囲まで切り詰める。
 * タイトル入力欄で、上限を超えた分の入力を直接反映させないために使う。
 */
function clampToDisplayWidth(text, maxWidth) {
    let width = 0;
    let result = "";
    for (const ch of text) {
        const charWidth = isWideCodePoint(ch.codePointAt(0)) ? 2 : 1;
        if (width + charWidth > maxWidth) {
            break;
        }
        width += charWidth;
        result += ch;
    }
    return result;
}

// タスクのタイトルの表示幅上限。全角=2, 半角=1換算で30、つまり全角15文字相当
// （サーバー側 Controllers/TasksController.cs の TitleMaxDisplayWidth と合わせること）。
const TASK_TITLE_MAX_DISPLAY_WIDTH = 30;

// 詳細欄の折り返しは、以前は文字数（表示幅）を数えてJS側で<br>を挿入していたが、
// 一覧表示の幅を基準にした固定文字数だったため、幅の異なるカレンダー詳細モーダルで
// 表示すると意図しない位置で改行されてしまっていた（2026-12-17、ユーザー指摘により撤廃）。
// 現在はCSS（style.cssの.task-description、white-space: pre-wrap）に任せ、
// ユーザーが入力した改行だけtextContentでそのまま保持し、残りは表示先の要素の実際の幅に
// 応じてブラウザが自動的に折り返す。そのため、表示先ごとに折り返し幅を気にする必要がない。

// === カレンダー表示（2026-12-17、ユーザー指示により追加） ===
// 一覧表示のli（buildTaskElement）とは別に、カレンダーの日付セルに入れる
// 簡易表示（タイトル＋カテゴリーバッジ＋完了状態）を組み立てる。クリックすると
// 詳細モーダル（openCalendarTaskModal）を開き、そこですべての項目の確認と完了切り替えができる。
// 編集・削除はカレンダー上では行わず、一覧表示に切り替えてもらう想定（表示を単純に保つため）。

/** DateOnly型のJSON表現("yyyy-MM-dd")に合わせて、年月日から同じ形式の文字列を作る。 */
function formatDateOnly(year, month, day) {
    const mm = String(month + 1).padStart(2, "0");
    const dd = String(day).padStart(2, "0");
    return `${year}-${mm}-${dd}`;
}

/** カレンダーの日付セル・期限なし一覧の両方で使う、タスク1件分の簡易表示を組み立てる。 */
function buildCalendarTaskItem(task) {
    const item = document.createElement("div");
    item.className = "calendar-task-item";
    item.classList.toggle("is-done", task.is_done);
    // 優先度は、小さな表示の中でもひと目で分かるよう、左側のボーダー色で示す
    // （2026-12-17、ユーザー指示により優先度機能を追加した際に、テキストを増やさず
    // 表示できる方法として採用。色の対応はCSS側のis-priority-*クラス参照）。
    if (PRIORITY_BADGE_CLASSES[task.priority]) {
        item.classList.add(PRIORITY_BADGE_CLASSES[task.priority]);
    }
    item.textContent = task.title;

    if (task.category_name) {
        const badge = document.createElement("span");
        badge.className = "calendar-task-category-badge";
        badge.textContent = task.category_name;
        item.appendChild(badge);
    }

    // クリックすると詳細モーダルを開く（2026-12-17、ユーザー指示により、それまでの
    // 「クリックで即座に完了/未完了を切り替える」挙動から変更。カレンダーの小さな表示では
    // タイトルしか見えないため、詳細・期限・カテゴリー等の全項目をモーダルで確認できるようにする）。
    item.addEventListener("click", () => {
        openCalendarTaskModal(task);
    });

    return item;
}

/**
 * カレンダー上のタスクをクリックしたときに、詳細モーダルへそのタスクの内容を流し込んで表示する。
 * 一覧表示の行と全く同じ要素（buildTaskElementの戻り値）を使うため、詳細・期限・カテゴリーの表示に加えて、
 * 編集・削除・完了切替もモーダル上でそのまま行える
 * （2026-12-17、ユーザー指示により、モーダル専用の簡易表示から変更）。
 */
function openCalendarTaskModal(task) {
    calendarTaskModalBodyEl.innerHTML = "";
    const taskElement = buildTaskElement(task, { closeModalAfterAction: true });
    calendarTaskModalBodyEl.appendChild(taskElement);
    calendarTaskModal.hidden = false;
}

// モーダルの「閉じる」ボタンでモーダルを閉じる。
calendarTaskModalCloseButton.addEventListener("click", () => {
    calendarTaskModal.hidden = true;
});

/**
 * カレンダーの日付セルの「＋」ボタンが押されたときに、新規タスク作成モーダルを開く。
 * dueDateStr（"yyyy-MM-dd"）をそのまま期限入力欄に入れておく
 * （2026-12-17、ユーザー指示により追加。画面上部の新規作成フォームと中身はほぼ同じだが、
 * 期限はこのボタンが押された日付セルの日付であらかじめ埋めておく）。
 */
function openCalendarCreateTaskModal(dueDateStr) {
    calendarCreateTaskForm.reset();
    calendarCreateTaskErrorEl.hidden = true;
    calendarCreateTaskNewCategoryNameInput.hidden = true;
    calendarCreateTaskDueDateInput.value = dueDateStr;
    calendarCreateTaskModal.hidden = false;
}

// モーダルの「キャンセル」ボタンで、入力内容を保存せずにモーダルを閉じる。
calendarCreateTaskCancelButton.addEventListener("click", () => {
    calendarCreateTaskModal.hidden = true;
});

// 新規作成フォーム（画面上部）のタイトル欄と同じ表示幅上限で、入力を切り詰める。
calendarCreateTaskTitleInput.addEventListener("input", () => {
    const clamped = clampToDisplayWidth(calendarCreateTaskTitleInput.value, TASK_TITLE_MAX_DISPLAY_WIDTH);
    if (clamped !== calendarCreateTaskTitleInput.value) {
        calendarCreateTaskTitleInput.value = clamped;
    }
});

// カレンダーの「＋」ボタンから開いた新規作成モーダルの送信処理。
// 画面上部の新規作成フォームとほぼ同じ処理だが、成功後はモーダルを閉じ、
// エラーはモーダル専用のエラー欄（calendar-create-task-error）に表示する。
calendarCreateTaskForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    calendarCreateTaskErrorEl.hidden = true;

    const showModalError = (message) => {
        calendarCreateTaskErrorEl.textContent = message;
        calendarCreateTaskErrorEl.hidden = false;
    };

    const categoryResult = await resolveCategoryIdForNewTask(
        calendarCreateTaskCategorySelect,
        calendarCreateTaskNewCategoryNameInput,
        showModalError
    );
    if (!categoryResult.ok) {
        return;
    }

    const result = await api.createTask(
        calendarCreateTaskTitleInput.value,
        calendarCreateTaskDescriptionInput.value,
        calendarCreateTaskDueDateInput.value,
        categoryResult.categoryId,
        calendarCreateTaskPrioritySelect.value
    );

    if (result.ok) {
        calendarCreateTaskModal.hidden = true;
        await loadTasks();
    } else {
        showModalError("タスクの作成に失敗しました");
    }
});

/**
 * 期限未設定のタスクを、カレンダー画面上部の専用一覧に描画する。
 * 一覧表示と同じ並び順（is_done→期限日順。期限なしなので実質is_done→作成順）で
 * tasksCacheに入っているので、そのままの順序で並べればよい。
 */
function renderCalendarNoDueList() {
    calendarNoDueListEl.innerHTML = "";
    const noDueTasks = tasksCache.filter((task) => !task.due_date);

    if (noDueTasks.length === 0) {
        const emptyItem = document.createElement("li");
        emptyItem.textContent = "期限未設定のタスクはありません";
        emptyItem.style.color = "#999";
        emptyItem.style.fontSize = "13px";
        emptyItem.style.listStyle = "none";
        calendarNoDueListEl.appendChild(emptyItem);
        return;
    }

    for (const task of noDueTasks) {
        // 一覧表示と同じフル機能（編集・削除・完了切替）のli要素をそのまま使う。
        calendarNoDueListEl.appendChild(buildTaskElement(task));
    }
}

/**
 * calendarYear・calendarMonthで指定された月のカレンダー本体（曜日ヘッダー＋日付セル）を描画する。
 * 月の最初の曜日に合わせて前方に空白セルを置き、最後の週が7マス埋まるよう後方にも空白セルを置く
 * （グリッドの形を常に長方形に保つため。空白セルには何も表示しない）。
 */
function renderCalendarGrid() {
    calendarMonthLabelEl.textContent = `${calendarYear}年${calendarMonth + 1}月`;
    calendarGridEl.innerHTML = "";

    const weekdayNames = ["日", "月", "火", "水", "木", "金", "土"];
    weekdayNames.forEach((name, index) => {
        const header = document.createElement("div");
        header.className = "calendar-weekday-header";
        if (index === 0) {
            header.classList.add("is-sunday");
        } else if (index === 6) {
            header.classList.add("is-saturday");
        }
        header.textContent = name;
        calendarGridEl.appendChild(header);
    });

    // due_dateごとにタスクをまとめておき、日付セルを作るたびに検索し直さなくて済むようにする。
    const tasksByDate = {};
    for (const task of tasksCache) {
        if (!task.due_date) {
            continue;
        }
        if (!tasksByDate[task.due_date]) {
            tasksByDate[task.due_date] = [];
        }
        tasksByDate[task.due_date].push(task);
    }

    const firstDayOfMonth = new Date(calendarYear, calendarMonth, 1);
    const daysInMonth = new Date(calendarYear, calendarMonth + 1, 0).getDate();
    const leadingBlankCount = firstDayOfMonth.getDay(); // 0(日)〜6(土)
    const totalCellCount = leadingBlankCount + daysInMonth;
    const trailingBlankCount = (7 - (totalCellCount % 7)) % 7;

    const now = new Date();
    const isCurrentRealMonth = now.getFullYear() === calendarYear && now.getMonth() === calendarMonth;

    for (let i = 0; i < leadingBlankCount; i++) {
        const blankCell = document.createElement("div");
        blankCell.className = "calendar-day-cell is-padding";
        calendarGridEl.appendChild(blankCell);
    }

    for (let day = 1; day <= daysInMonth; day++) {
        const cell = document.createElement("div");
        cell.className = "calendar-day-cell";
        if (isCurrentRealMonth && now.getDate() === day) {
            cell.classList.add("is-today");
        }

        const dateStr = formatDateOnly(calendarYear, calendarMonth, day);

        // 日付番号と「＋」ボタン（この日付を期限にしたタスクを新規作成するボタン）を
        // 同じ行に並べる（2026-12-17、ユーザー指示により追加）。
        const dayHeaderEl = document.createElement("div");
        dayHeaderEl.className = "calendar-day-header";

        const dayNumberEl = document.createElement("div");
        dayNumberEl.className = "calendar-day-number";
        dayNumberEl.textContent = String(day);
        dayHeaderEl.appendChild(dayNumberEl);

        const addTaskButton = document.createElement("button");
        addTaskButton.type = "button";
        addTaskButton.className = "calendar-add-task-button";
        addTaskButton.textContent = "+";
        addTaskButton.setAttribute("aria-label", `${dateStr}のタスクを追加`);
        addTaskButton.addEventListener("click", () => {
            openCalendarCreateTaskModal(dateStr);
        });
        dayHeaderEl.appendChild(addTaskButton);

        cell.appendChild(dayHeaderEl);

        const tasksForDay = tasksByDate[dateStr] || [];
        for (const task of tasksForDay) {
            cell.appendChild(buildCalendarTaskItem(task));
        }

        calendarGridEl.appendChild(cell);
    }

    for (let i = 0; i < trailingBlankCount; i++) {
        const blankCell = document.createElement("div");
        blankCell.className = "calendar-day-cell is-padding";
        calendarGridEl.appendChild(blankCell);
    }
}

/** カレンダー表示（期限なし一覧＋カレンダー本体）をまとめて再描画する。 */
function renderCalendarView() {
    renderCalendarNoDueList();
    renderCalendarGrid();
}

/**
 * タスク1件分のデータから、画面に表示するli要素を組み立てる。
 * HTML側の <template id="task-item-template"> をコピーして中身を埋める方式にしている。
 * 一覧表示の行としても、カレンダー詳細モーダルの中身としても、このli要素をそのまま使い回す
 * （2026-12-17、ユーザー指示によりモーダルにも一覧と同じ内容・機能を持たせるため）。
 * options.closeModalAfterAction を true にすると、完了切替・削除が成功したときに
 * カレンダー詳細モーダルを自動的に閉じる（モーダル用の呼び出しであることを示すフラグ）。
 */
function buildTaskElement(task, options = {}) {
    const closeModalAfterAction = options.closeModalAfterAction === true;

    // templateの中身（content）をディープコピーして、元のtemplateを汚さないようにする。
    const fragment = taskItemTemplate.content.cloneNode(true);
    const li = fragment.querySelector(".task-item");

    // data-task-id属性に紐づけておくことで、後から「どのタスクの行か」を特定できるようにする。
    li.dataset.taskId = task.id;
    if (task.is_done) {
        li.classList.add("is-done");
    }

    // 完了/未完了を切り替えるボタン。チェックボックスではなくボタンの見た目（is-active）で状態を表す。
    // ラベルは状態に応じて「完了にする」（未完了時）/「完了済み」（完了時）に切り替える
    // （2026-12-16、どちらの状態でも「完了」のままで分かりづらいという指摘への対応）。
    const doneButton = li.querySelector(".task-done-button");
    doneButton.classList.toggle("is-active", task.is_done);
    doneButton.textContent = task.is_done ? "完了済み" : "完了にする";

    // 表示モード側の要素（通常時に見えている部分）。
    const viewEl = li.querySelector(".task-view");
    const titleEl = li.querySelector(".task-title");
    const descriptionEl = li.querySelector(".task-description");
    const dueDateEl = li.querySelector(".task-due-date");
    const priorityBadgeEl = li.querySelector(".task-priority-badge");
    const categoryBadgeEl = li.querySelector(".task-category-badge");

    // 編集モード側の要素（編集ボタンを押したときだけ見える部分）。
    const editForm = li.querySelector(".task-edit-form");
    const editTitleInput = li.querySelector(".task-edit-title");
    const editDescriptionInput = li.querySelector(".task-edit-description");
    const editDueDateInput = li.querySelector(".task-edit-due-date");
    const editPrioritySelect = li.querySelector(".task-edit-priority-select");
    const editCategorySelect = li.querySelector(".task-edit-category-select");
    const editButton = li.querySelector(".task-edit-button");
    const cancelButton = li.querySelector(".task-edit-cancel-button");

    // 編集フォームのタイトル欄も、新規作成フォームと同じ表示幅上限で入力を切り詰める。
    editTitleInput.addEventListener("input", () => {
        const clamped = clampToDisplayWidth(editTitleInput.value, TASK_TITLE_MAX_DISPLAY_WIDTH);
        if (clamped !== editTitleInput.value) {
            editTitleInput.value = clamped;
        }
    });

    /**
     * 画面表示用の文字列を、現在のtaskオブジェクトの内容で更新する。
     * 作成時・編集保存時の両方から呼び出す共通処理。
     */
    function renderView(currentTask) {
        titleEl.textContent = currentTask.title;
        // 改行の保持・自動折り返しはCSS側（.task-description、white-space: pre-wrap）に任せるため、
        // ここではtextContentに生の文字列を設定するだけでよい。
        descriptionEl.textContent = currentTask.description || "";
        dueDateEl.textContent = currentTask.due_date ? `期限: ${currentTask.due_date}` : "";

        // 優先度バッジ。色分け用クラス（is-priority-high等）は毎回いったん全て外してから、
        // 現在の優先度に対応するクラスだけ付け直す（前回のクラスが残らないようにするため）。
        priorityBadgeEl.textContent = PRIORITY_LABELS[currentTask.priority]
            ? `優先度: ${PRIORITY_LABELS[currentTask.priority]}`
            : "";
        Object.values(PRIORITY_BADGE_CLASSES).forEach((className) => priorityBadgeEl.classList.remove(className));
        if (PRIORITY_BADGE_CLASSES[currentTask.priority]) {
            priorityBadgeEl.classList.add(PRIORITY_BADGE_CLASSES[currentTask.priority]);
        }

        categoryBadgeEl.textContent = currentTask.category_name || "";
    }

    renderView(task);

    // 完了/未完了切り替えボタンが押されたら、現在と逆の完了状態をAPIに送る。
    // サーバー側は完了状態を最優先の並び替えキーにしているため（未完了が上・完了済みが下に集まる）、
    // 更新後に一覧を再取得・再描画して、その並び順を画面にも反映する。
    doneButton.addEventListener("click", async () => {
        const newIsDone = !task.is_done;
        const result = await api.updateTask(task.id, { is_done: newIsDone });
        if (result.ok) {
            await loadTasks();
            // カレンダー詳細モーダルからの操作であれば、完了状態の変更後は閉じる
            // （この要素自体がloadTasks()で作り直されたDOMとは別物になるため、開いたままにしない）。
            if (closeModalAfterAction) {
                calendarTaskModal.hidden = true;
            }
        } else {
            // 失敗した場合は何も変えず、ユーザーに分かるようにする。
            showError("タスクの更新に失敗しました");
        }
    });

    // 削除ボタンが押されたら、APIで削除してから一覧・カレンダーの両方を再取得し直す
    // （2026-12-17、以前は画面上の要素を取り除くだけでカレンダー側のキャッシュが更新されなかったため、
    // 一覧表示とカレンダー表示のどちらで削除しても両方に反映されるよう修正）。
    const deleteButton = li.querySelector(".task-delete-button");
    deleteButton.addEventListener("click", async () => {
        const result = await api.deleteTask(task.id);
        if (result.ok) {
            li.remove();
            await loadTasks();
            if (closeModalAfterAction) {
                calendarTaskModal.hidden = true;
            }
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
        editPrioritySelect.value = task.priority || "Medium";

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
            priority: editPrioritySelect.value,
            // 選択肢が空（「カテゴリーなし」）ならnullを送って未分類に戻す。
            category_id: editCategorySelect.value ? Number(editCategorySelect.value) : null,
        });

        if (result.ok) {
            // サーバーから返ってきた最新の内容でtaskオブジェクト自体も更新しておく
            // （再度編集ボタンを押したときに古い値が出ないようにするため）。
            task.title = result.data.title;
            task.description = result.data.description;
            task.due_date = result.data.due_date;
            task.priority = result.data.priority;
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
 * カテゴリー・優先度の絞り込みドロップダウン、キーワード検索欄に入力中の値があれば、
 * それらすべての条件を満たすタスクだけに絞り込む（AND条件。2026-12-17、ユーザー指示により
 * 優先度での絞り込み・キーワード検索を追加）。
 */
async function loadTasks() {
    const selectedCategoryId = categoryFilterSelect.value || null;
    const selectedPriority = priorityFilterSelect.value || null;
    const searchKeyword = searchFilterInput.value.trim() || null;
    const result = await api.listTasks(selectedCategoryId, selectedPriority, searchKeyword);

    if (!result.ok) {
        showError("タスク一覧の取得に失敗しました");
        return;
    }

    // カレンダー表示（期限なし一覧・月移動）でも同じデータを使い回せるようキャッシュしておく。
    tasksCache = result.data;

    // 一覧を描画し直す前に、既存の表示内容をすべて空にする。
    taskListEl.innerHTML = "";

    for (const task of tasksCache) {
        taskListEl.appendChild(buildTaskElement(task));
    }

    // 現在カレンダー表示中であれば、こちらも最新のtasksCacheで再描画する
    // （完了切り替え・カテゴリー絞り込み変更等、loadTasks()を呼ぶあらゆる操作に追従させるため）。
    if (currentView === "calendar") {
        renderCalendarView();
    }
}

// 「一覧」ボタンが押されたら一覧表示に切り替える。
viewListButton.addEventListener("click", () => {
    currentView = "list";
    viewListButton.classList.add("is-active");
    viewCalendarButton.classList.remove("is-active");
    listViewEl.hidden = false;
    calendarViewEl.hidden = true;
});

// 「カレンダー」ボタンが押されたらカレンダー表示に切り替える。
// タスクの再取得は不要（tasksCacheをそのまま使う）だが、表示を切り替えるたびに描画し直す。
viewCalendarButton.addEventListener("click", () => {
    currentView = "calendar";
    viewCalendarButton.classList.add("is-active");
    viewListButton.classList.remove("is-active");
    listViewEl.hidden = true;
    calendarViewEl.hidden = false;
    renderCalendarView();
});

// 前月・次月ボタン。月をまたいで0や11を超えたら年を繰り上げ/繰り下げる。
calendarPrevButton.addEventListener("click", () => {
    calendarMonth -= 1;
    if (calendarMonth < 0) {
        calendarMonth = 11;
        calendarYear -= 1;
    }
    renderCalendarGrid();
});

calendarNextButton.addEventListener("click", () => {
    calendarMonth += 1;
    if (calendarMonth > 11) {
        calendarMonth = 0;
        calendarYear += 1;
    }
    renderCalendarGrid();
});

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

// タスク新規作成フォームのタイトル欄も、表示幅上限（全角15文字相当）を超える入力を切り詰める。
taskTitleInput.addEventListener("input", () => {
    const clamped = clampToDisplayWidth(taskTitleInput.value, TASK_TITLE_MAX_DISPLAY_WIDTH);
    if (clamped !== taskTitleInput.value) {
        taskTitleInput.value = clamped;
    }
});

// 繰り返しタスクのチェックボックスON/OFFで、.task-recurring-panelの表示・非表示を切り替える。
// ONのときは通常の期限入力欄(#task-due-date)は使わないため、誤って両方入力されることが
// ないようdisabled状態にしておく（繰り返しタスクでは開始日〜終了日の範囲で複数の期限日の
// タスクをまとめて作るため、単一の期限入力とは意味が競合する）。
taskRecurringCheckbox.addEventListener("change", () => {
    taskRecurringPanel.hidden = !taskRecurringCheckbox.checked;
    taskDueDateInput.disabled = taskRecurringCheckbox.checked;
    if (taskRecurringCheckbox.checked) {
        taskDueDateInput.value = "";
    }
});

// 間隔（毎日/毎週/毎月）の選択に応じて、曜日チェックボックス欄・日付指定欄の表示を切り替える。
taskRecurringTypeSelect.addEventListener("change", () => {
    taskRecurringWeekdayField.hidden = taskRecurringTypeSelect.value !== "Weekly";
    taskRecurringDayOfMonthField.hidden = taskRecurringTypeSelect.value !== "Monthly";
});

/**
 * 繰り返しタスクの詳細設定(間隔・曜日/日付・開始日・終了日)をAPIに送る形に組み立てる。
 * 入力不備があれば { ok: false } を返し、呼び出し元でエラー表示してもらう。
 */
function buildRecurringTaskFields(title, description, categoryId, priority) {
    const recurrenceType = taskRecurringTypeSelect.value;
    const startDate = taskRecurringStartDateInput.value;
    const endDate = taskRecurringEndDateInput.value;

    if (!startDate || !endDate) {
        return { ok: false, message: "開始日・終了日は必須です" };
    }

    const fields = {
        title: title,
        description: description || null,
        category_id: categoryId || null,
        priority: priority || undefined,
        recurrence_type: recurrenceType,
        start_date: startDate,
        end_date: endDate,
    };

    if (recurrenceType === "Weekly") {
        const checkedDays = Array.from(taskRecurringWeekdayCheckboxes)
            .filter((checkbox) => checkbox.checked)
            .map((checkbox) => Number(checkbox.value));
        if (checkedDays.length === 0) {
            return { ok: false, message: "繰り返す曜日を1つ以上選んでください" };
        }
        fields.days_of_week = checkedDays;
    } else if (recurrenceType === "Monthly") {
        if (!taskRecurringDayOfMonthInput.value) {
            return { ok: false, message: "繰り返す日付を指定してください" };
        }
        fields.day_of_month = Number(taskRecurringDayOfMonthInput.value);
    }

    return { ok: true, fields: fields };
}

// 繰り返しタスクのフォーム各項目を初期状態に戻す（taskCreateForm.reset()は動的に
// 表示/非表示を切り替えているパネルまでは面倒を見てくれないため、別途まとめて行う）。
function resetRecurringTaskFields() {
    taskRecurringCheckbox.checked = false;
    taskRecurringPanel.hidden = true;
    taskDueDateInput.disabled = false;
    taskRecurringTypeSelect.value = "Daily";
    taskRecurringWeekdayField.hidden = true;
    taskRecurringDayOfMonthField.hidden = true;
    taskRecurringWeekdayCheckboxes.forEach((checkbox) => {
        checkbox.checked = false;
    });
    taskRecurringDayOfMonthInput.value = "";
    taskRecurringStartDateInput.value = "";
    taskRecurringEndDateInput.value = "";
}

// タスク新規作成フォームの送信処理。
// 繰り返しタスクのチェックボックスがONのときは、通常のタスク作成ではなく
// 繰り返しタスクの作成（間隔・期間に応じて複数のタスクを一括生成）を行う。
taskCreateForm.addEventListener("submit", async (event) => {
    event.preventDefault();

    const titleInput = document.getElementById("task-title");
    const descriptionInput = document.getElementById("task-description");
    const dueDateInput = document.getElementById("task-due-date");

    // カテゴリーの指定方法は3通り: 「カテゴリーなし」(空文字)、既存カテゴリーのID、
    // 「新しいカテゴリーを作成」(__new__、入力欄に名前を入れてもらう)。
    const categoryResult = await resolveCategoryIdForNewTask(taskCategorySelect, taskNewCategoryNameInput, showError);
    if (!categoryResult.ok) {
        return;
    }
    const categoryId = categoryResult.categoryId;

    let result;
    if (taskRecurringCheckbox.checked) {
        const fieldsResult = buildRecurringTaskFields(
            titleInput.value,
            descriptionInput.value,
            categoryId,
            taskPrioritySelect.value
        );
        if (!fieldsResult.ok) {
            showError(fieldsResult.message);
            return;
        }
        result = await api.createRecurringTask(fieldsResult.fields);
    } else {
        result = await api.createTask(
            titleInput.value,
            descriptionInput.value,
            dueDateInput.value,
            categoryId,
            taskPrioritySelect.value
        );
    }

    if (result.ok) {
        // 作成に成功したらフォームを空にして、一覧を再読み込みする。
        taskCreateForm.reset();
        taskNewCategoryNameInput.hidden = true;
        resetRecurringTaskFields();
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
