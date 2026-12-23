// === このファイルについて ===
// 案件管理画面（Pages/Projects.cshtml）専用のロジック。2026-12-21、ユーザー指示により
// 「案件管理・社員マッチングシステム」の第一段階として追加。
// この画面は管理者のみが使える想定のため、ProjectController側がAdmin以外を403/401で拒否する。
// このファイルでは、一覧取得が失敗した場合に「管理者ではない or 未ログイン」とみなしてタスク管理画面へ
// 追い返す（Equipment.cshtmlのように一般ユーザー向けの閲覧機能は持たないため、画面自体に
// 入れないようにする）。
// ProjectController（/api/projects）とapi.js経由でやり取りする。

const projectErrorMessageEl = document.getElementById("project-error-message");
const projectCreateForm = document.getElementById("project-create-form");
const projectNameInput = document.getElementById("project-name-input");
const projectClientInput = document.getElementById("project-client-input");
const projectStartDateInput = document.getElementById("project-start-date-input");
const projectEndDateInput = document.getElementById("project-end-date-input");
const projectStatusSelect = document.getElementById("project-status-select");
const projectDescriptionInput = document.getElementById("project-description-input");
const projectCreateSkillListEl = document.getElementById("project-create-skill-list");
const projectCreateAddSkillButton = document.getElementById("project-create-add-skill-button");
const projectListEl = document.getElementById("project-list");
const projectEmptyMessageEl = document.getElementById("project-empty-message");
const projectItemTemplate = document.getElementById("project-item-template");
const projectSkillRowTemplate = document.getElementById("project-skill-row-template");
const projectAssignmentItemTemplate = document.getElementById("project-assignment-item-template");
const projectMatchItemTemplate = document.getElementById("project-match-item-template");

// メンバー一覧（アサイン先選択候補）。loadProjectList実行時に一度だけ取得してキャッシュする
// （案件カードの数だけ毎回問い合わせる必要が無いようにするため）。
let cachedMemberList = [];

// 進行状況（募集中/進行中/終了）の表示ラベル・色分け用CSSクラスの対応表
// （Models/ProjectStatus.cs参照。equipment.jsのSTATUS_LABELSと同じ考え方）。
const PROJECT_STATUS_LABELS = {
    Recruiting: "募集中",
    InProgress: "進行中",
    Finished: "終了",
};
const PROJECT_STATUS_BADGE_CLASSES = {
    Recruiting: "is-project-status-recruiting",
    InProgress: "is-project-status-in-progress",
    Finished: "is-project-status-finished",
};

/** エラーメッセージを表示する。 */
function showProjectError(message) {
    projectErrorMessageEl.textContent = message;
    projectErrorMessageEl.hidden = false;
}

/**
 * 必要スキル1行分の入力行を作り、指定したコンテナに追加する。
 * 初期値（name, required_level）が渡された場合はその内容を入力欄に反映する
 * （編集フォームを開いたときに既存のスキルを表示するため）。
 */
function addSkillRow(containerEl, initialSkill) {
    const fragment = projectSkillRowTemplate.content.cloneNode(true);
    const rowEl = fragment.querySelector(".project-skill-row");
    const nameInput = rowEl.querySelector(".project-skill-name-input");
    const levelSelect = rowEl.querySelector(".project-skill-level-select");
    const removeButton = rowEl.querySelector(".project-skill-remove-button");

    if (initialSkill) {
        nameInput.value = initialSkill.name;
        levelSelect.value = initialSkill.required_level || "";
    }

    // 行ごと削除する。入力途中でも気軽に行を減らせるようにするため、確認ダイアログは出さない
    // （スキル1行程度の取り消しなので、タスク削除などと違って誤操作の被害が小さいため）。
    removeButton.addEventListener("click", () => {
        rowEl.remove();
    });

    containerEl.appendChild(rowEl);
}

/**
 * 指定したコンテナ内の必要スキル入力行から、APIに送る形の配列を組み立てる。
 * スキル名が空の行は無視する（入力途中の空行を誤って保存しないようにするため）。
 */
function collectSkillRows(containerEl) {
    const rows = containerEl.querySelectorAll(".project-skill-row");
    const skills = [];
    rows.forEach((rowEl) => {
        const name = rowEl.querySelector(".project-skill-name-input").value.trim();
        if (!name) {
            return;
        }
        const level = rowEl.querySelector(".project-skill-level-select").value;
        skills.push({ name: name, required_level: level || null });
    });
    return skills;
}

/**
 * 案件1件分のDOM要素を組み立てる（<template id="project-item-template">参照）。
 * 表示モード⇔編集モードの切り替えは、Equipment.cshtml/equipment.jsの編集フォームと同じ考え方。
 */
function buildProjectElement(project) {
    const fragment = projectItemTemplate.content.cloneNode(true);
    const li = fragment.querySelector(".project-item");

    const viewEl = li.querySelector(".project-body");
    const nameEl = li.querySelector(".project-name");
    const statusBadgeEl = li.querySelector(".project-status-badge");
    const clientEl = li.querySelector(".project-client");
    const periodEl = li.querySelector(".project-period");
    const descriptionEl = li.querySelector(".project-description");
    const skillBadgesEl = li.querySelector(".project-skill-badges");
    const editButton = li.querySelector(".project-edit-button");
    const deleteButton = li.querySelector(".project-delete-button");

    const editForm = li.querySelector(".project-edit-form");
    const editNameInput = li.querySelector(".project-edit-name-input");
    const editClientInput = li.querySelector(".project-edit-client-input");
    const editStartDateInput = li.querySelector(".project-edit-start-date-input");
    const editEndDateInput = li.querySelector(".project-edit-end-date-input");
    const editStatusSelect = li.querySelector(".project-edit-status-select");
    const editDescriptionInput = li.querySelector(".project-edit-description-input");
    const editSkillListEl = li.querySelector(".project-edit-skill-list");
    const editAddSkillButton = li.querySelector(".project-edit-add-skill-button");
    const editCancelButton = li.querySelector(".project-edit-cancel-button");

    nameEl.textContent = project.name;
    statusBadgeEl.textContent = PROJECT_STATUS_LABELS[project.status] || project.status;
    statusBadgeEl.className = `project-status-badge ${PROJECT_STATUS_BADGE_CLASSES[project.status] || ""}`;

    clientEl.textContent = project.client_name ? `クライアント: ${project.client_name}` : "";
    const startText = project.start_date || "未定";
    const endText = project.end_date || "未定";
    periodEl.textContent = `期間: ${startText} 〜 ${endText}`;
    descriptionEl.textContent = project.description || "";

    skillBadgesEl.innerHTML = "";
    project.required_skills.forEach((skill) => {
        const badge = document.createElement("span");
        badge.className = "project-skill-badge";
        badge.textContent = skill.required_level ? `${skill.name} (${skill.required_level})` : skill.name;
        skillBadgesEl.appendChild(badge);
    });

    editAddSkillButton.addEventListener("click", () => {
        addSkillRow(editSkillListEl);
    });

    // 「編集」ボタンが押されたら、表示モードを隠して編集モード（フォーム）を表示する。
    // 現在の値をフォームの入力欄に流し込んでおく（equipment.jsのeditButtonと同じ考え方）。
    editButton.addEventListener("click", () => {
        editNameInput.value = project.name;
        editClientInput.value = project.client_name || "";
        editStartDateInput.value = project.start_date || "";
        editEndDateInput.value = project.end_date || "";
        editStatusSelect.value = project.status;
        editDescriptionInput.value = project.description || "";

        editSkillListEl.innerHTML = "";
        project.required_skills.forEach((skill) => addSkillRow(editSkillListEl, skill));

        viewEl.hidden = true;
        editForm.hidden = false;
    });

    editCancelButton.addEventListener("click", () => {
        editForm.hidden = true;
        viewEl.hidden = false;
    });

    editForm.addEventListener("submit", async (event) => {
        event.preventDefault();

        const result = await api.updateProject(project.id, {
            name: editNameInput.value,
            client_name: editClientInput.value || null,
            start_date: editStartDateInput.value || null,
            end_date: editEndDateInput.value || null,
            status: editStatusSelect.value,
            description: editDescriptionInput.value || null,
            required_skills: collectSkillRows(editSkillListEl),
        });

        if (result.ok) {
            await loadProjectList();
        } else {
            showProjectError("案件の編集に失敗しました");
        }
    });

    deleteButton.addEventListener("click", async () => {
        const result = await api.deleteProject(project.id);
        if (result.ok) {
            await loadProjectList();
        } else {
            showProjectError("案件の削除に失敗しました");
        }
    });

    // --- マッチング度一覧（社員ごとの必要スキル充足率） ---
    // 2026-12-23、ユーザー指示により「案件管理のマッチング度を出したい」という要望を受けて追加。
    // ボタンを押したタイミングでAPIを叩く（毎回案件一覧を開くたびに全案件分を取得すると
    // 案件数×社員数でAPI呼び出しが重くなるため、必要なときだけ取得するトグル方式にしている）。
    const matchToggleButton = li.querySelector(".project-match-toggle-button");
    const matchListEl = li.querySelector(".project-match-list");
    let matchListLoaded = false;

    matchToggleButton.addEventListener("click", async () => {
        // 既に開いている場合は閉じるだけ（毎回APIを叩き直さない。社員のスキルは
        // この画面を開いている間に頻繁には変わらない想定のため、キャッシュで十分）。
        if (!matchListEl.hidden) {
            matchListEl.hidden = true;
            return;
        }

        if (!matchListLoaded) {
            const matchResult = await api.getProjectMatches(project.id);
            if (!matchResult.ok) {
                showProjectError("マッチング度の取得に失敗しました");
                return;
            }

            matchListEl.innerHTML = "";
            matchResult.data.forEach((match) => {
                const fragment = projectMatchItemTemplate.content.cloneNode(true);
                const itemLi = fragment.querySelector(".project-match-item");
                itemLi.querySelector(".project-match-username").textContent = match.username;
                itemLi.querySelector(".project-match-percentage").textContent = `${match.match_percentage}%`;
                matchListEl.appendChild(itemLi);
            });
            matchListLoaded = true;
        }

        matchListEl.hidden = false;
    });

    // --- アサイン済みメンバーの一覧・新規アサインフォーム ---
    // （2026-12-21、ユーザー指示により「案件への社員アサイン」機能として追加）。
    const assignmentListEl = li.querySelector(".project-assignment-list");
    const assignmentEmptyMessageEl = li.querySelector(".project-assignment-empty-message");
    const assignmentCreateForm = li.querySelector(".project-assignment-create-form");
    const assignmentUserSelect = li.querySelector(".project-assignment-user-select");
    const assignmentStartDateInput = li.querySelector(".project-assignment-start-date-input");
    const assignmentEndDateInput = li.querySelector(".project-assignment-end-date-input");

    // メンバー候補セレクトの選択肢を組み立てる（既にアサイン済みのメンバーも再度アサインできるよう
    // 除外はしない。Models/ProjectAssignment.csのコメント参照）。
    cachedMemberList.forEach((member) => {
        const option = document.createElement("option");
        option.value = member.id;
        option.textContent = member.username;
        assignmentUserSelect.appendChild(option);
    });

    assignmentListEl.innerHTML = "";
    project.assignments.forEach((assignment) => {
        const fragment = assignmentItemTemplateFragment();
        const itemLi = fragment.querySelector(".project-assignment-item");
        const usernameEl = itemLi.querySelector(".project-assignment-username");
        const periodEl2 = itemLi.querySelector(".project-assignment-period");
        const assignmentDeleteButton = itemLi.querySelector(".project-assignment-delete-button");

        usernameEl.textContent = assignment.username;
        const assignmentStartText = assignment.start_date || "未定";
        const assignmentEndText = assignment.end_date || "未定";
        periodEl2.textContent = `${assignmentStartText} 〜 ${assignmentEndText}`;

        assignmentDeleteButton.addEventListener("click", async () => {
            const result = await api.deleteAssignment(project.id, assignment.id);
            if (result.ok) {
                await loadProjectList();
            } else {
                showProjectError("アサインの解除に失敗しました");
            }
        });

        assignmentListEl.appendChild(itemLi);
    });
    assignmentEmptyMessageEl.hidden = project.assignments.length > 0;

    assignmentCreateForm.addEventListener("submit", async (event) => {
        event.preventDefault();

        if (!assignmentUserSelect.value) {
            showProjectError("アサインするメンバーを選択してください");
            return;
        }

        const result = await api.createAssignment(project.id, {
            user_id: Number(assignmentUserSelect.value),
            start_date: assignmentStartDateInput.value || null,
            end_date: assignmentEndDateInput.value || null,
        });

        if (result.ok) {
            await loadProjectList();
        } else {
            showProjectError("メンバーのアサインに失敗しました");
        }
    });

    return li;
}

/** <template id="project-assignment-item-template">を複製して返す（buildProjectElementから使う小さな補助関数）。 */
function assignmentItemTemplateFragment() {
    return projectAssignmentItemTemplate.content.cloneNode(true);
}

/**
 * 案件一覧を取得して描画する。
 * 一覧取得に失敗した場合（未ログイン、または管理者以外のアカウント）はタスク管理画面へ追い返す
 * （この画面は管理者専用のため。ProjectController側がAdmin以外を401/403で拒否する）。
 */
async function loadProjectList() {
    const listResult = await api.listProjects();
    if (!listResult.ok) {
        window.location.href = "/tasks";
        return;
    }

    // アサイン先候補のメンバー一覧を取得する（この画面に来られている時点で管理者であることは
    // 上のlistProjects呼び出しで確認済みなので、失敗時は単に候補を空のままにする）。
    const membersResult = await api.listUsers();
    cachedMemberList = membersResult.ok ? membersResult.data : [];

    projectListEl.innerHTML = "";
    listResult.data.forEach((project) => {
        projectListEl.appendChild(buildProjectElement(project));
    });
    projectEmptyMessageEl.hidden = listResult.data.length > 0;
}

// 必要スキル行の追加ボタン（新規登録フォーム側）。
projectCreateAddSkillButton.addEventListener("click", () => {
    addSkillRow(projectCreateSkillListEl);
});

// 案件の新規登録フォームの送信処理。
projectCreateForm.addEventListener("submit", async (event) => {
    event.preventDefault();

    const result = await api.createProject({
        name: projectNameInput.value,
        client_name: projectClientInput.value || null,
        start_date: projectStartDateInput.value || null,
        end_date: projectEndDateInput.value || null,
        status: projectStatusSelect.value,
        description: projectDescriptionInput.value || null,
        required_skills: collectSkillRows(projectCreateSkillListEl),
    });

    if (result.ok) {
        projectCreateForm.reset();
        projectCreateSkillListEl.innerHTML = "";
        await loadProjectList();
    } else {
        showProjectError("案件の追加に失敗しました");
    }
});

loadProjectList();
