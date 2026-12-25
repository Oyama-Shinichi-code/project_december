// === このファイルについて ===
// /reminders画面（通知設定）を動かすスクリプト。
// 汎用リマインダーの一覧表示・新規登録・削除、およびプロフィールにメールアドレスが
// 登録されているかどうかの警告表示を行う（2026-12-25、ユーザー指示により通知メール機能を
// 追加した際に追加。api.js（apiオブジェクト）に依存するため、このファイルより前に
// <script src="/js/api.js"> を読み込んでおく必要がある）。

const reminderErrorMessageEl = document.getElementById("reminders-error-message");
const reminderNoEmailWarningEl = document.getElementById("reminders-no-email-warning");
const reminderCreateFormEl = document.getElementById("reminder-create-form");
const reminderTitleInputEl = document.getElementById("reminder-title-input");
const reminderNotifyAtInputEl = document.getElementById("reminder-notify-at-input");
const reminderMemoInputEl = document.getElementById("reminder-memo-input");
const reminderListEl = document.getElementById("reminder-list");

/**
 * エラーメッセージを画面上部に表示する。
 */
function showReminderError(message) {
    reminderErrorMessageEl.textContent = message;
    reminderErrorMessageEl.hidden = false;
}

/**
 * 登録済みリマインダー一覧を取得し、画面に描画し直す。
 */
async function loadReminderList() {
    const result = await api.listReminders();
    if (!result.ok) {
        showReminderError("リマインダー一覧の取得に失敗しました。");
        return;
    }

    reminderListEl.innerHTML = "";
    result.data.forEach((reminder) => {
        const itemEl = document.createElement("li");
        itemEl.className = "reminder-list-item";

        // 通知日時はサーバー側がUTCで返すため、Dateオブジェクト経由でブラウザのローカル時刻に変換して表示する。
        const notifyAtLocal = new Date(reminder.notify_at).toLocaleString("ja-JP");

        const infoEl = document.createElement("div");
        infoEl.className = "reminder-list-item-info";
        infoEl.innerHTML = `
            <strong>${escapeHtml(reminder.title)}</strong>
            <span class="reminder-list-item-datetime">${notifyAtLocal}</span>
            ${reminder.memo ? `<p class="reminder-list-item-memo">${escapeHtml(reminder.memo)}</p>` : ""}
            <span class="reminder-list-item-status">${reminder.is_sent ? "送信済み" : "未送信"}</span>
        `;

        const deleteButtonEl = document.createElement("button");
        deleteButtonEl.type = "button";
        deleteButtonEl.className = "reminder-delete-button";
        deleteButtonEl.textContent = "削除";
        deleteButtonEl.addEventListener("click", async () => {
            const deleteResult = await api.deleteReminder(reminder.id);
            if (deleteResult.ok) {
                await loadReminderList();
            } else {
                showReminderError("リマインダーの削除に失敗しました。");
            }
        });

        itemEl.appendChild(infoEl);
        itemEl.appendChild(deleteButtonEl);
        reminderListEl.appendChild(itemEl);
    });
}

/**
 * HTMLとして解釈されると困る文字（<, >など）をエスケープする簡易関数。
 * タイトル・メモはユーザーの自由入力のため、そのままinnerHTMLに差し込むとXSSの原因になる。
 */
function escapeHtml(text) {
    const div = document.createElement("div");
    div.textContent = text;
    return div.innerHTML;
}

/**
 * プロフィールにメールアドレスが登録されているか確認し、無ければ警告を表示する。
 */
async function checkEmailRegistered() {
    const result = await api.getProfile();
    if (result.ok && !result.data.email) {
        reminderNoEmailWarningEl.hidden = false;
    }
}

// 新規リマインダー登録フォームの送信処理。
reminderCreateFormEl.addEventListener("submit", async (event) => {
    event.preventDefault();

    const title = reminderTitleInputEl.value.trim();
    const notifyAtLocal = reminderNotifyAtInputEl.value; // "2026-12-25T09:00" 形式（ローカル時刻）
    const memo = reminderMemoInputEl.value.trim();

    if (!title || !notifyAtLocal) {
        showReminderError("タイトルと通知日時は必須です。");
        return;
    }

    // <input type="datetime-local">の値はタイムゾーン情報を持たないローカル時刻の文字列なので、
    // Dateオブジェクトに変換してISO形式（UTC基準）の文字列としてサーバーに送る。
    const notifyAtIso = new Date(notifyAtLocal).toISOString();

    const result = await api.createReminder(title, memo, notifyAtIso);
    if (result.ok) {
        reminderCreateFormEl.reset();
        await loadReminderList();
    } else {
        showReminderError("リマインダーの登録に失敗しました。");
    }
});

checkEmailRegistered();
loadReminderList();
