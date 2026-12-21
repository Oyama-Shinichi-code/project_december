// === このファイルについて ===
// /profile画面（Pages/Profile.cshtml）を動かすスクリプト。
// 旧来Excelのスキルシートに相当するプロフィール情報を、タブ切り替え＋表示/編集モードで
// 扱えるようにする。api.getProfile()/api.updateProfile()（wwwroot/js/api.js）経由で
// バックエンド（ProfileController）とやり取りする。
//
// 編集の流れ:
//   1. 「編集する」ボタンを押すと全フィールドが入力欄に切り替わる（表示用<dd>を隠し、編集用<dd>を出す）
//   2. 「保存する」を押すと、画面上の全フィールドを1つのJSON（ProfileUpdateRequestの形）に
//      まとめてPUT /api/profile に送る（部分更新ではなく丸ごと上書き）
//   3. 保存成功後は表示モードに戻り、サーバーから返った最新値で再描画する
//
// 管理者による他ユーザー閲覧（2026-12-17追加）:
//   URLに "?userId=数字" が付いている場合は「他ユーザーのプロフィールを閲覧するモード」になる。
//   この場合は api.getUserProfile(userId)（AdminController.GetUserProfile、管理者専用・読み取り専用）
//   を使って取得し、「編集する」ボタン自体を表示しない（＝常に表示モードのみで、保存APIも呼ばない）。

// 元のExcelスキルシートにあった固定スキル項目（カテゴリごとのマスタ）。
// フロントエンド側だけの定義であり、ユーザーがチェックしたものだけがDBに保存される
// （マスタに無い技術は「その他を追加」から自由入力できる）。
const PROFILE_SKILL_CATEGORIES = [
    { category: "環境（OS等）", options: ["Windows", "Linux", "AIX", "Mac OS", "HP-UX", "MVS"] },
    { category: "開発言語", options: ["C#", "Java", "ASP.NET", "VB.NET", "JavaScript", "C"] },
    { category: "DB", options: ["SQL Server", "Oracle", "MySQL", "DB2", "HiRDB", "Access"] },
    { category: "ツール・パッケージ等", options: ["Visual Studio", "Eclipse", "IntelliJ idea", "Dynamics AX", "SharePoint", "SAP"] },
    { category: "その他", options: ["XML", "PHP", "JSP", "Delphi", "HTML", "C++"] },
    { category: "言語", options: ["日本語：読み", "日本語：書き", "日本語：会話", "英語：読み", "英語：書き", "英語：会話"] },
];

// 画面の主要な要素をまとめて取得しておく。
const profileEditButton = document.getElementById("profile-edit-button");
const profileSaveButton = document.getElementById("profile-save-button");
const profileCancelButton = document.getElementById("profile-cancel-button");
const profileErrorMessageEl = document.getElementById("profile-error-message");
const profileSaveMessageEl = document.getElementById("profile-save-message");
const profileUpdatedAtEl = document.getElementById("profile-updated-at");
const profileSkillCategoriesEl = document.getElementById("profile-skill-categories");
const profileCertificationListEl = document.getElementById("profile-certification-list");
const profileWorkHistoryListEl = document.getElementById("profile-work-history-list");
const profileAddCertificationButton = document.getElementById("profile-add-certification-button");
const profileAddWorkHistoryButton = document.getElementById("profile-add-work-history-button");
const profileEducationListEl = document.getElementById("profile-education-list");
const profileEmploymentListEl = document.getElementById("profile-employment-list");
const profileAddEducationButton = document.getElementById("profile-add-education-button");
const profileAddEmploymentButton = document.getElementById("profile-add-employment-button");
const profileExportExcelButton = document.getElementById("profile-export-excel-button");

// サーバーから取得した最新のプロフィール（キャンセル時に編集前の状態へ戻すために保持しておく）。
let currentProfile = null;
let isEditing = false;

// URLクエリパラメータ"userId"を見て、管理者による他ユーザー閲覧モードかどうかを判定する。
// 例: /profile?userId=3 ならユーザーID=3のプロフィールを読み取り専用で表示する。
const viewingUserId = new URLSearchParams(window.location.search).get("userId");
const isViewOnlyMode = viewingUserId !== null;

// ---- タブ切り替え ----
document.querySelectorAll(".profile-tab-button").forEach((button) => {
    button.addEventListener("click", () => {
        document.querySelectorAll(".profile-tab-button").forEach((b) => b.classList.remove("is-active"));
        document.querySelectorAll(".profile-tab-panel").forEach((p) => p.classList.remove("is-active"));
        button.classList.add("is-active");
        document.querySelector(`.profile-tab-panel[data-tab-panel="${button.dataset.tab}"]`).classList.add("is-active");
    });
});

/**
 * 空文字/null/undefinedをまとめて「未入力」として扱い、表示用の文字列に変換する。
 * 表示モードで空欄のまま<dd>を出すと見た目が分かりにくいため「未登録」と表示する。
 */
function formatViewValue(value) {
    if (value === null || value === undefined || value === "") {
        return "未登録";
    }
    return String(value);
}

/**
 * 基本情報・自己PR等の単純な項目（profile-field要素）を表示モードで描画する。
 */
function renderSimpleFields(profile) {
    document.querySelectorAll(".profile-field").forEach((fieldEl) => {
        const key = fieldEl.dataset.field;
        const viewEl = fieldEl.querySelector(".profile-field-view");
        const editInput = fieldEl.querySelector(".profile-field-edit input, .profile-field-edit textarea, .profile-field-edit select");

        if (key === "has_driving_license") {
            // 運転免許の有無はtrue/falseの真偽値のため、"あり"/"なし"の日本語に変換して表示する。
            viewEl.textContent = profile[key] === null || profile[key] === undefined ? "未登録" : (profile[key] ? "あり" : "なし");
            editInput.value = profile[key] === null || profile[key] === undefined ? "" : String(profile[key]);
            return;
        }

        if (key === "birth_date") {
            // 生年月日は年齢も合わせて表示する（年齢はサーバー側で計算済みの値を使う）。
            if (profile.birth_date) {
                viewEl.textContent = `${profile.birth_date}（${profile.age}歳）`;
            } else {
                viewEl.textContent = "未登録";
            }
            editInput.value = profile.birth_date || "";
            return;
        }

        if (key === "minutes_from_nearest_station") {
            // 最寄駅までの所要時間は「〇分」と単位を付けて表示する。
            viewEl.textContent = profile[key] === null || profile[key] === undefined ? "未登録" : `${profile[key]}分`;
            editInput.value = profile[key] ?? "";
            return;
        }

        viewEl.textContent = formatViewValue(profile[key]);
        editInput.value = profile[key] ?? "";
    });
}

/**
 * スキルタブを描画する。固定マスタのカテゴリごとにチェックボックス＋レベル選択を並べ、
 * マスタに無いスキル（自由入力分）は各カテゴリ末尾の「自由入力リスト」に表示する。
 */
function renderSkills(profile) {
    profileSkillCategoriesEl.innerHTML = "";
    const categoryTemplate = document.getElementById("profile-skill-category-template");
    const optionTemplate = document.getElementById("profile-skill-option-template");
    const customTemplate = document.getElementById("profile-skill-custom-template");

    // カテゴリ名→保存済みスキル配列、のマップを作っておく（描画時の突き合わせを簡単にするため）。
    const savedByCategory = {};
    profile.skills.forEach((skill) => {
        if (!savedByCategory[skill.category]) {
            savedByCategory[skill.category] = [];
        }
        savedByCategory[skill.category].push(skill);
    });

    PROFILE_SKILL_CATEGORIES.forEach(({ category, options }) => {
        const categoryNode = categoryTemplate.content.cloneNode(true);
        const categoryEl = categoryNode.querySelector(".profile-skill-category");
        categoryEl.dataset.category = category;
        categoryEl.querySelector(".profile-skill-category-title").textContent = category;

        const savedSkills = savedByCategory[category] || [];

        // マスタの固定項目（チェックボックス＋レベル）。
        const optionsContainer = categoryEl.querySelector(".profile-skill-options");
        options.forEach((optionName, index) => {
            // 「言語」カテゴリは日本語3項目・英語3項目の順で並んでいるため、
            // 4項目目（英語の先頭）の直前に改行用の要素を挟んで、
            // 「上段：日本語、下段：英語」の2行にまとめて見やすくする。
            if (category === "言語" && index === 3) {
                const breakEl = document.createElement("div");
                breakEl.className = "profile-skill-options-break";
                optionsContainer.appendChild(breakEl);
            }

            const optionNode = optionTemplate.content.cloneNode(true);
            const label = optionNode.querySelector(".profile-skill-option");
            const checkbox = optionNode.querySelector(".profile-skill-option-checkbox");
            const levelSelect = optionNode.querySelector(".profile-skill-option-level");
            label.querySelector(".profile-skill-option-name").textContent = optionName;
            checkbox.dataset.name = optionName;

            const saved = savedSkills.find((s) => s.name === optionName);
            checkbox.checked = Boolean(saved);
            levelSelect.value = saved ? (saved.level || "") : "";
            levelSelect.disabled = !isEditing;
            checkbox.disabled = !isEditing;

            optionsContainer.appendChild(optionNode);
        });

        // マスタに無い自由入力スキル（固定リストoptionsに含まれていない保存済みスキル）。
        const customContainer = categoryEl.querySelector(".profile-skill-custom-list");
        savedSkills
            .filter((s) => !options.includes(s.name))
            .forEach((skill) => addSkillCustomRow(customContainer, customTemplate, skill.name, skill.level));

        const addButton = categoryEl.querySelector(".profile-add-skill-button");
        addButton.addEventListener("click", () => addSkillCustomRow(customContainer, customTemplate, "", ""));

        profileSkillCategoriesEl.appendChild(categoryNode);
    });

    applyEditingVisibility();
}

/**
 * 自由入力スキルの行を1件追加する。
 */
function addSkillCustomRow(container, template, name, level) {
    const node = template.content.cloneNode(true);
    const nameInput = node.querySelector(".profile-skill-custom-name");
    const levelSelect = node.querySelector(".profile-skill-custom-level");
    const removeButton = node.querySelector(".profile-remove-row-button");

    nameInput.value = name || "";
    levelSelect.value = level || "";
    removeButton.addEventListener("click", () => removeButton.closest(".profile-skill-custom-row").remove());

    container.appendChild(node);
}

/**
 * 資格タブ・作業経歴タブなど「複数行を自由に追加/削除できるテーブル」の共通初期化。
 * 保存済みデータぶんの行を作り、追加ボタンにイベントを登録する。
 */
function renderCertifications(profile) {
    profileCertificationListEl.innerHTML = "";
    profile.certifications.forEach((cert) => addCertificationRow(cert));
}

function addCertificationRow(cert) {
    const template = document.getElementById("profile-certification-row-template");
    const node = template.content.cloneNode(true);
    const row = node.querySelector("tr");

    row.children[0].textContent = cert && cert.acquired_date ? cert.acquired_date : "未登録";
    row.querySelector(".profile-cert-date").value = (cert && cert.acquired_date) || "";

    row.children[2].textContent = cert ? cert.name : "";
    row.querySelector(".profile-cert-name").value = (cert && cert.name) || "";

    row.querySelector(".profile-remove-row-button").addEventListener("click", () => row.remove());

    profileCertificationListEl.appendChild(node);
    // 追加ボタンは編集モード中にしか押せないが、新しく挿入した行はテンプレート由来の
    // hidden属性（表示用セルが見える・編集用セルが隠れる状態）のままになっているため、
    // 現在の編集状態に合わせて表示/非表示を上書きする。
    applyEditingVisibility();
}

function renderWorkHistories(profile) {
    profileWorkHistoryListEl.innerHTML = "";
    profile.work_histories.forEach((wh) => addWorkHistoryRow(wh));
}

function addWorkHistoryRow(wh) {
    const template = document.getElementById("profile-work-history-row-template");
    const node = template.content.cloneNode(true);
    const row = node.querySelector("tr");

    const periodFrom = (wh && wh.period_from) || "";
    const periodTo = (wh && wh.period_to) || "";
    row.children[0].textContent = periodFrom || periodTo ? `${periodFrom || "？"} ～ ${periodTo || "現在"}` : "未登録";
    row.querySelector(".profile-wh-period-from").value = periodFrom;
    row.querySelector(".profile-wh-period-to").value = periodTo;

    row.children[2].textContent = (wh && wh.process) || "未登録";
    row.querySelector(".profile-wh-process").value = (wh && wh.process) || "";

    row.children[4].textContent = (wh && wh.role) || "未登録";
    row.querySelector(".profile-wh-role").value = (wh && wh.role) || "";

    row.children[6].textContent = (wh && wh.hardware_os_db) || "未登録";
    row.querySelector(".profile-wh-hwosdb").value = (wh && wh.hardware_os_db) || "";

    row.children[8].textContent = (wh && wh.languages_and_tools) || "未登録";
    row.querySelector(".profile-wh-tools").value = (wh && wh.languages_and_tools) || "";

    row.querySelector(".profile-remove-row-button").addEventListener("click", () => row.remove());

    profileWorkHistoryListEl.appendChild(node);
    // 追加ボタンは編集モード中にしか押せないが、新しく挿入した行はテンプレート由来の
    // hidden属性のままになっているため、現在の編集状態に合わせて表示/非表示を上書きする。
    applyEditingVisibility();
}

function renderEducations(profile) {
    profileEducationListEl.innerHTML = "";
    profile.educations.forEach((edu) => addEducationRow(edu));
}

function renderEmployments(profile) {
    profileEmploymentListEl.innerHTML = "";
    profile.employments.forEach((emp) => addEmploymentRow(emp));
}

function addEducationRow(edu) {
    const template = document.getElementById("profile-education-row-template");
    const node = template.content.cloneNode(true);
    const row = node.querySelector("tr");

    const occurredOn = (edu && edu.occurred_on) || "";
    row.children[0].textContent = occurredOn || "未登録";
    // サーバーは"yyyy-MM-dd"形式で返すが、<input type="month">は"yyyy-MM"形式が必要なため切り詰める。
    row.querySelector(".profile-edu-occurred-on").value = occurredOn ? occurredOn.slice(0, 7) : "";

    row.children[2].textContent = (edu && edu.school_name) || "未登録";
    row.querySelector(".profile-edu-school-name").value = (edu && edu.school_name) || "";

    row.children[4].textContent = (edu && edu.department) || "";
    row.querySelector(".profile-edu-department").value = (edu && edu.department) || "";

    row.children[6].textContent = (edu && edu.event_type) || "";
    row.querySelector(".profile-edu-event-type").value = (edu && edu.event_type) || "入学";

    row.querySelector(".profile-remove-row-button").addEventListener("click", () => row.remove());

    profileEducationListEl.appendChild(node);
    applyEditingVisibility();
}

function addEmploymentRow(emp) {
    const template = document.getElementById("profile-employment-row-template");
    const node = template.content.cloneNode(true);
    const row = node.querySelector("tr");

    const occurredOn = (emp && emp.occurred_on) || "";
    row.children[0].textContent = occurredOn || "未登録";
    row.querySelector(".profile-emp-occurred-on").value = occurredOn ? occurredOn.slice(0, 7) : "";

    row.children[2].textContent = (emp && emp.company_name) || "未登録";
    row.querySelector(".profile-emp-company-name").value = (emp && emp.company_name) || "";

    row.children[4].textContent = (emp && emp.event_type) || "";
    row.querySelector(".profile-emp-event-type").value = (emp && emp.event_type) || "入社";

    row.querySelector(".profile-remove-row-button").addEventListener("click", () => row.remove());

    profileEmploymentListEl.appendChild(node);
    applyEditingVisibility();
}

/**
 * 画面全体を、現在の編集状態(isEditing)に合わせて表示/編集の見た目に切り替える。
 * 「hidden属性はCSSのdisplay指定より弱い場合がある」という既知の落とし穴があるため、
 * CSS側で `[hidden] { display: none; }` を明示的に定義済み（style.css参照）。
 */
function applyEditingVisibility() {
    document.querySelectorAll(".profile-field-view").forEach((el) => { el.hidden = isEditing; });
    document.querySelectorAll(".profile-field-edit").forEach((el) => { el.hidden = !isEditing; });
    document.querySelectorAll(".profile-field-view-cell").forEach((el) => { el.hidden = isEditing; });
    document.querySelectorAll(".profile-field-edit-cell").forEach((el) => { el.hidden = !isEditing; });
    document.querySelectorAll(".profile-list-edit-only").forEach((el) => { el.hidden = !isEditing; });
    document.querySelectorAll(".profile-skill-option-checkbox, .profile-skill-option-level").forEach((el) => {
        el.disabled = !isEditing;
    });

    // 他ユーザー閲覧モード（isViewOnlyMode）では、isEditingの値に関わらず常に「編集する」ボタンを隠す
    // （このelseが無いと、renderSkills等の描画処理経由でapplyEditingVisibility()が呼ばれるたびに
    // 「isEditing=falseだから表示する」という通常ロジックで上書きされ、ボタンが復活してしまっていた）。
    profileEditButton.hidden = isViewOnlyMode ? true : isEditing;
    profileSaveButton.hidden = !isEditing;
    profileCancelButton.hidden = !isEditing;
    profileAddCertificationButton.hidden = !isEditing;
    profileAddWorkHistoryButton.hidden = !isEditing;
    profileAddEducationButton.hidden = !isEditing;
    profileAddEmploymentButton.hidden = !isEditing;
}

/**
 * サーバーから取得したプロフィールデータを画面全体に反映する（表示モードで描画）。
 */
function renderProfile(profile) {
    currentProfile = profile;
    renderSimpleFields(profile);
    renderSkills(profile);
    renderCertifications(profile);
    renderWorkHistories(profile);
    renderEducations(profile);
    renderEmployments(profile);

    profileUpdatedAtEl.textContent = profile.updated_at
        ? `最終更新: ${new Date(profile.updated_at).toLocaleString("ja-JP")}`
        : "";
}

/**
 * 画面上の全入力欄から値を集め、ProfileUpdateRequest（ProfileController.cs参照）の形にまとめる。
 */
function collectProfileFromForm() {
    const result = {};
    document.querySelectorAll(".profile-field").forEach((fieldEl) => {
        const key = fieldEl.dataset.field;
        const input = fieldEl.querySelector(".profile-field-edit input, .profile-field-edit textarea, .profile-field-edit select");
        let value = input.value;
        if (key === "has_driving_license") {
            // "true"/"false"の文字列を真偽値に変換する（未選択＝空文字のときはnullのまま）。
            value = value === "" ? null : value === "true";
        } else if (value === "") {
            value = null;
        } else if (input.type === "number") {
            // Number(value)が数値にならない場合（空白のみ・不正な入力途中の状態など）も
            // nullにする。NaNのままだとJSON.stringify上はnullになるとはいえ、意図を明示するため
            // ここで変換しておく（2026-12-17、数値欄が原因で保存に失敗する不具合の対策の一部）。
            const parsed = Number(value);
            value = Number.isNaN(parsed) ? null : parsed;
        }
        result[key] = value;
    });

    // スキル: チェック済みの固定項目＋自由入力欄に名前が入っている行をまとめる。
    const skills = [];
    document.querySelectorAll(".profile-skill-category").forEach((categoryEl) => {
        const category = categoryEl.dataset.category;
        categoryEl.querySelectorAll(".profile-skill-option").forEach((optionEl) => {
            const checkbox = optionEl.querySelector(".profile-skill-option-checkbox");
            if (checkbox.checked) {
                const level = optionEl.querySelector(".profile-skill-option-level").value || null;
                skills.push({ category, name: checkbox.dataset.name, level });
            }
        });
        categoryEl.querySelectorAll(".profile-skill-custom-row").forEach((rowEl) => {
            const name = rowEl.querySelector(".profile-skill-custom-name").value.trim();
            if (name) {
                const level = rowEl.querySelector(".profile-skill-custom-level").value || null;
                skills.push({ category, name, level });
            }
        });
    });
    result.skills = skills;

    // 資格: 資格名が入力されている行だけを対象にする。
    const certifications = [];
    profileCertificationListEl.querySelectorAll("tr").forEach((row) => {
        const name = row.querySelector(".profile-cert-name").value.trim();
        if (name) {
            certifications.push({
                acquired_date: row.querySelector(".profile-cert-date").value || null,
                name,
            });
        }
    });
    result.certifications = certifications;

    // 作業経歴: 何らかの項目が入力されている行だけを対象にする。
    const workHistories = [];
    profileWorkHistoryListEl.querySelectorAll("tr").forEach((row) => {
        const periodFrom = row.querySelector(".profile-wh-period-from").value || null;
        const periodTo = row.querySelector(".profile-wh-period-to").value || null;
        const process = row.querySelector(".profile-wh-process").value.trim() || null;
        const role = row.querySelector(".profile-wh-role").value.trim() || null;
        const hwOsDb = row.querySelector(".profile-wh-hwosdb").value.trim() || null;
        const tools = row.querySelector(".profile-wh-tools").value.trim() || null;

        if (periodFrom || periodTo || process || role || hwOsDb || tools) {
            workHistories.push({
                period_from: periodFrom,
                period_to: periodTo,
                process,
                role,
                hardware_os_db: hwOsDb,
                languages_and_tools: tools,
            });
        }
    });
    result.work_histories = workHistories;

    // 学歴: 学校名が入力されている行だけを対象にする。
    const educations = [];
    profileEducationListEl.querySelectorAll("tr").forEach((row) => {
        const schoolName = row.querySelector(".profile-edu-school-name").value.trim();
        if (schoolName) {
            educations.push({
                // <input type="month">は"yyyy-MM"形式のため、サーバーのDateOnly("yyyy-MM-dd")に
                // 合わせて1日を補う（年月の粒度で十分なため日付部分は固定値でよい）。
                occurred_on: monthInputToDateOnly(row.querySelector(".profile-edu-occurred-on").value),
                school_name: schoolName,
                department: row.querySelector(".profile-edu-department").value.trim() || null,
                event_type: row.querySelector(".profile-edu-event-type").value,
            });
        }
    });
    result.educations = educations;

    // 職歴: 会社名が入力されている行だけを対象にする。
    const employments = [];
    profileEmploymentListEl.querySelectorAll("tr").forEach((row) => {
        const companyName = row.querySelector(".profile-emp-company-name").value.trim();
        if (companyName) {
            employments.push({
                occurred_on: monthInputToDateOnly(row.querySelector(".profile-emp-occurred-on").value),
                company_name: companyName,
                event_type: row.querySelector(".profile-emp-event-type").value,
            });
        }
    });
    result.employments = employments;

    return result;
}

/**
 * <input type="month">の値（"yyyy-MM"、未入力なら空文字）を、
 * サーバー側DateOnlyの形式（"yyyy-MM-dd"）に変換する。日付部分は1日固定でよい（年月の粒度のため）。
 */
function monthInputToDateOnly(monthValue) {
    return monthValue ? `${monthValue}-01` : null;
}

// 「編集する」ボタン: 編集モードに切り替える。
profileEditButton.addEventListener("click", () => {
    isEditing = true;
    profileErrorMessageEl.hidden = true;
    profileSaveMessageEl.hidden = true;
    applyEditingVisibility();
});

// 「キャンセル」ボタン: サーバーから取得済みの最新データで再描画し、表示モードに戻す（編集内容を破棄）。
profileCancelButton.addEventListener("click", () => {
    isEditing = false;
    renderProfile(currentProfile);
});

// 「保存する」ボタン: 画面上の入力内容をまとめてPUTし、成功したら表示モードに戻る。
profileSaveButton.addEventListener("click", async () => {
    profileErrorMessageEl.hidden = true;
    profileSaveMessageEl.hidden = true;

    const payload = collectProfileFromForm();
    const result = await api.updateProfile(payload);

    if (!result.ok) {
        // [MaxLength]等のバリデーションエラー時、ASP.NET Core([ApiController])は
        // { errors: { "self_pr": ["自己PRは1000文字以内で入力してください"], ... } } という形
        // （ValidationProblemDetails）でエラー詳細を返す。これを拾わずdetailだけ見ると
        // 「保存に失敗しました」としか出ず、どの項目が原因か画面上で分からなくなってしまうため、
        // ここでerrorsの中身を具体的なメッセージとしてまとめて表示する（2026-12-17追加）。
        let message = "保存に失敗しました";
        if (result.data && result.data.errors) {
            const allMessages = Object.values(result.data.errors).flat();
            if (allMessages.length > 0) {
                message = allMessages.join(" / ");
            }
        } else if (result.data && result.data.detail) {
            message = result.data.detail;
        }
        profileErrorMessageEl.textContent = message;
        profileErrorMessageEl.hidden = false;
        return;
    }

    isEditing = false;
    renderProfile(result.data);
    profileSaveMessageEl.textContent = "保存しました";
    profileSaveMessageEl.hidden = false;
});

// 「Excel出力」ボタン: プロフィール内容を案件提案先企業向けのExcel(.xlsx)としてダウンロードする。
// api.jsのapiRequest()はJSON専用（レスポンスを常にJSONとしてパースする）ため、
// ファイルダウンロードであるこの処理だけはfetch()を直接使う。
// 自分のプロフィール画面ならGET /api/profile/export/excel、管理者による他ユーザー閲覧画面
// （?userId=付き）ならGET /api/admin/users/{userId}/profile/export/excel を呼び分ける
// （どちらも中身はProfileExcelExporterで同じ変換処理）。
profileExportExcelButton.addEventListener("click", async () => {
    profileErrorMessageEl.hidden = true;

    const exportUrl = isViewOnlyMode
        ? `/api/admin/users/${viewingUserId}/profile/export/excel`
        : "/api/profile/export/excel";

    const response = await fetch(exportUrl, { method: "GET", credentials: "same-origin" });

    if (!response.ok) {
        profileErrorMessageEl.textContent = "Excel出力に失敗しました";
        profileErrorMessageEl.hidden = false;
        return;
    }

    // レスポンスヘッダーのContent-Dispositionからファイル名を取り出す
    // （サーバー側でUTF-8のファイル名をfilename*=UTF-8''...の形式で付与しているため、
    // decodeURIComponentでデコードして元の日本語ファイル名に戻す）。
    const disposition = response.headers.get("Content-Disposition") || "";
    const fileNameMatch = disposition.match(/filename\*=UTF-8''([^;]+)/);
    const fileName = fileNameMatch ? decodeURIComponent(fileNameMatch[1]) : "スキルシート.xlsx";

    const blob = await response.blob();
    const blobUrl = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = blobUrl;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(blobUrl);
});

// 「＋ 資格を追加」「＋ 作業経歴を追加」ボタン: 空の行を1件追加する。
profileAddCertificationButton.addEventListener("click", () => addCertificationRow(null));
profileAddWorkHistoryButton.addEventListener("click", () => addWorkHistoryRow(null));
profileAddEducationButton.addEventListener("click", () => addEducationRow(null));
profileAddEmploymentButton.addEventListener("click", () => addEmploymentRow(null));

/**
 * 画面初期化。未ログインならログイン画面に飛ばし、ログイン済みならプロフィールを取得して描画する。
 * 他ユーザー閲覧モード（isViewOnlyMode）の場合は「編集する」ボタン自体を隠し、
 * 管理者専用の読み取り専用APIからプロフィールを取得する。
 */
async function initProfilePage() {
    const meResult = await api.me();
    if (!meResult.ok) {
        window.location.href = "/login";
        return;
    }

    if (isViewOnlyMode) {
        // 他ユーザーの閲覧中は保存・編集の概念が無いため、ボタンごと非表示にする
        // （hiddenにするだけで、applyEditingVisibility()側の表示切り替えには関与させない）。
        profileEditButton.hidden = true;

        const result = await api.getUserProfile(viewingUserId);
        if (!result.ok) {
            // 管理者でないユーザーが直接URLを叩いた場合もここに来る（403）。
            const detail = result.data && result.data.detail ? result.data.detail : "プロフィールの取得に失敗しました";
            profileErrorMessageEl.textContent = detail;
            profileErrorMessageEl.hidden = false;
            return;
        }

        // 見出しに対象ユーザー名を表示し、自分自身のプロフィールと混同しないようにする。
        document.querySelector(".profile-header h2").textContent = `${result.data.username} さんのプロフィール（閲覧のみ）`;
        renderProfile(result.data.profile);
        return;
    }

    const profileResult = await api.getProfile();
    if (!profileResult.ok) {
        profileErrorMessageEl.textContent = "プロフィールの取得に失敗しました";
        profileErrorMessageEl.hidden = false;
        return;
    }

    renderProfile(profileResult.data);
}

initProfilePage();
