// === このファイルについて ===
// 社内お知らせ画面（Pages/Announcements.cshtml）専用のロジック。2026-12-21、ユーザー指示により追加。
// お知らせの一覧表示、管理者による投稿・編集・削除を行う。
// AnnouncementController（/api/announcements）とapi.js経由でやり取りする。
// リッチテキスト（太字・文字色・文字サイズ・リンク挿入）の入力は、ブラウザ標準のdocument.execCommandを
// 使ったツールバーで実現している（外部エディタライブラリは使わない最小限の実装）。

const announcementErrorMessageEl = document.getElementById("announcement-error-message");
const announcementCreateForm = document.getElementById("announcement-create-form");
const announcementTitleInput = document.getElementById("announcement-title-input");
const announcementBodyEditor = document.getElementById("announcement-body-editor");
const announcementListEl = document.getElementById("announcement-list");
const announcementEmptyMessageEl = document.getElementById("announcement-empty-message");
const announcementItemTemplate = document.getElementById("announcement-item-template");

// UserRole列挙型（Models/UserRole.cs）の値。Admin=1。
// 他ページのJS（equipment.js等）と同様の理由で、このファイル内だけで使う別名にしている
// （同名のconstを複数のJSファイルで宣言するとSyntaxErrorになるため。docs/CLAUDE_MISTAKES.md参照）。
const ANNOUNCEMENT_ADMIN_ROLE_VALUE = 1;

// ログイン中ユーザーが管理者かどうか。loadAnnouncementList実行時に埋める。
let isCurrentUserAdmin = false;

/** エラーメッセージを表示する。 */
function showAnnouncementError(message) {
    announcementErrorMessageEl.textContent = message;
    announcementErrorMessageEl.hidden = false;
}

/**
 * ツールバーのボタン・入力欄に、リッチテキスト編集用のイベントを登録する。
 * 新規投稿フォームと、お知らせ1件ごとの編集フォームの両方で共通して使う
 * （toolbarContainer直下の.announcement-toolbar-link等を探す）。
 *
 * @param {HTMLElement} toolbarContainer - ツールバー（.announcement-toolbar）の親要素
 * @param {HTMLElement} editorEl - 対応する本文編集欄（contenteditableな<div>）
 */
function setupRichTextToolbar(toolbarContainer, editorEl) {
    // 太字ボタン。document.execCommandは非推奨APIだが、主要ブラウザでは引き続き動作し、
    // この程度の単純な整形（太字・文字色・文字サイズ）には十分なため採用している。
    toolbarContainer.querySelectorAll(".announcement-toolbar-link[data-command]").forEach((button) => {
        button.addEventListener("click", () => {
            // ボタンを押した時にcontenteditable側のフォーカス・選択範囲が失われないよう、
            // フォーカスを明示的に戻してからexecCommandを実行する。
            editorEl.focus();
            document.execCommand(button.dataset.command, false, null);
        });
    });

    // 文字色の<input type="color">。値が変わるたびにforeColorコマンドを実行する。
    const colorInput = toolbarContainer.querySelector(".announcement-color-input");
    if (colorInput) {
        colorInput.addEventListener("input", () => {
            editorEl.focus();
            document.execCommand("foreColor", false, colorInput.value);
        });
    }

    // 文字サイズの<select>。execCommandのfontSizeは1〜7の昔ながらの相対サイズ指定を使う
    // （<font size="4">のようなタグが生成される。サーバー側のHtmlSanitizerでfontタグ・size属性を
    // 許可しているので、そのまま保存できる。Controllers/AnnouncementController.cs参照）。
    const sizeSelect = toolbarContainer.querySelector(".announcement-size-select");
    if (sizeSelect) {
        sizeSelect.addEventListener("change", () => {
            editorEl.focus();
            document.execCommand("fontSize", false, sizeSelect.value);
        });
    }

    // リンク挿入ボタン。選択範囲が無いとexecCommand("createLink")はリンク化する対象が無く
    // 何も起きないため、先に選択範囲があるかどうかを確認し、無ければ知らせる
    // （2026-12-21、ユーザー指示により「お知らせの文中にリンクを含められるように」との
    // 要望を受けて追加）。
    const insertLinkButton = toolbarContainer.querySelector(".announcement-toolbar-insert-link");
    if (insertLinkButton) {
        insertLinkButton.addEventListener("click", () => {
            const selection = window.getSelection();
            if (!selection || selection.isCollapsed || !editorEl.contains(selection.anchorNode)) {
                window.alert("リンクにする文字列を選択してください。");
                return;
            }

            const url = window.prompt("リンク先のURLを入力してください（例: https://example.com）", "https://");
            if (!url) {
                return;
            }

            editorEl.focus();
            document.execCommand("createLink", false, url);
        });
    }
}

/**
 * お知らせ1件分のDOM要素を組み立てる（<template id="announcement-item-template">参照）。
 * 管理者かどうかに応じて、編集・削除ボタンの表示/非表示を切り替える。
 */
function buildAnnouncementElement(announcement) {
    const fragment = announcementItemTemplate.content.cloneNode(true);
    const li = fragment.querySelector(".announcement-item");

    // 表示モード側の要素。
    const viewEl = li.querySelector(".announcement-view");
    const titleEl = li.querySelector(".announcement-title");
    const metaEl = li.querySelector(".announcement-meta");
    const bodyViewEl = li.querySelector(".announcement-body-view");
    const editButton = li.querySelector(".announcement-edit-button");
    const deleteButton = li.querySelector(".announcement-delete-button");

    // 編集モード側の要素（「編集」ボタンを押したときだけ見える部分）。
    const editForm = li.querySelector(".announcement-edit-form");
    const editTitleInput = li.querySelector(".announcement-edit-title-input");
    const editBodyEditor = li.querySelector(".announcement-edit-body-editor");
    const editCancelButton = li.querySelector(".announcement-edit-cancel-button");

    titleEl.textContent = announcement.title;

    // timeZone: "Asia/Tokyo" を明示することで、サーバー側のDateTime(UTC)修正(AppDbContext参照)と
    // 合わせて、実行環境（ブラウザのタイムゾーン設定）に関わらず必ず日本時間で表示されるようにする
    // （2026-12-21、ユーザー指示により「投稿日時が9時間遅れている」との指摘を受けて追加）。
    const postedAt = new Date(announcement.created_at).toLocaleString("ja-JP", { timeZone: "Asia/Tokyo" });
    const authorLabel = announcement.author_username ? `投稿者: ${announcement.author_username}` : "";
    const updatedLabel = announcement.updated_at ? "（編集済み）" : "";
    metaEl.textContent = [authorLabel, postedAt + updatedLabel].filter((part) => part).join(" / ");

    // サニタイズ済みHTML（AnnouncementController側で保存前に必ずサニタイズしている）を
    // そのまま描画する。textContentではなくinnerHTMLを使うことで、太字・文字色・文字サイズの
    // 装飾が反映された状態で表示される。
    bodyViewEl.innerHTML = announcement.body_html;

    // 本文中のリンクは必ず別タブで開き、rel="noopener noreferrer"を付ける
    // （target="_blank"だけだと、開いた先のページからwindow.opener経由でこのページを
    // 操作できてしまう「タブナビング」対策。サーバー側のHtmlSanitizerはtarget/rel属性を
    // 許可していないため、投稿者が何を入力しても必ずここで付け直す形になる）。
    bodyViewEl.querySelectorAll("a[href]").forEach((anchor) => {
        anchor.target = "_blank";
        anchor.rel = "noopener noreferrer";
    });

    if (isCurrentUserAdmin) {
        editButton.hidden = false;
        deleteButton.hidden = false;
    }

    // ツールバーのイベント登録は、編集フォームを初めて表示する前に済ませておく
    // （ボタン自体はテンプレート展開時から存在するため、ここで一度だけ登録すればよい）。
    setupRichTextToolbar(editForm.querySelector(".announcement-toolbar"), editBodyEditor);

    // 「編集」ボタンが押されたら、表示モードを隠して編集モード（フォーム）を表示する。
    // その際、現在の値をフォームの入力欄に流し込んでおく（equipment.jsのeditButtonと同じ考え方）。
    editButton.addEventListener("click", () => {
        editTitleInput.value = announcement.title;
        editBodyEditor.innerHTML = announcement.body_html;

        viewEl.hidden = true;
        editForm.hidden = false;
    });

    // キャンセルボタンが押されたら、入力内容を保存せずに表示モードへ戻す。
    editCancelButton.addEventListener("click", () => {
        editForm.hidden = true;
        viewEl.hidden = false;
    });

    // 編集フォームの送信（保存ボタン）処理。
    editForm.addEventListener("submit", async (event) => {
        event.preventDefault();

        const result = await api.updateAnnouncement(announcement.id, editTitleInput.value, editBodyEditor.innerHTML);

        if (result.ok) {
            await loadAnnouncementList();
        } else {
            showAnnouncementError("お知らせの編集に失敗しました");
        }
    });

    deleteButton.addEventListener("click", async () => {
        if (!window.confirm("このお知らせを削除しますか？")) {
            return;
        }
        const result = await api.deleteAnnouncement(announcement.id);
        if (result.ok) {
            await loadAnnouncementList();
        } else {
            showAnnouncementError("お知らせの削除に失敗しました");
        }
    });

    return li;
}

/**
 * お知らせ一覧を取得し、新しい投稿が上に来る順で描画する。
 * 併せてログイン中ユーザーが管理者かどうかも取得し、投稿フォーム・編集/削除ボタンの
 * 表示/非表示を切り替える（Equipment.cshtmlのloadEquipmentListと同じ考え方）。
 */
async function loadAnnouncementList() {
    const meResult = await api.me();
    if (!meResult.ok) {
        window.location.href = "/login";
        return;
    }
    isCurrentUserAdmin = meResult.data.role === ANNOUNCEMENT_ADMIN_ROLE_VALUE;
    announcementCreateForm.hidden = !isCurrentUserAdmin;

    const listResult = await api.listAnnouncements();
    if (!listResult.ok) {
        showAnnouncementError("お知らせ一覧の取得に失敗しました");
        return;
    }

    announcementListEl.innerHTML = "";
    listResult.data.forEach((announcement) => {
        announcementListEl.appendChild(buildAnnouncementElement(announcement));
    });

    announcementEmptyMessageEl.hidden = listResult.data.length > 0;
}

// 新規投稿フォームのツールバーは、ページ読み込み時に一度だけ登録すればよい（編集フォームと異なり
// テンプレート複製されないため）。
setupRichTextToolbar(announcementCreateForm.querySelector(".announcement-toolbar"), announcementBodyEditor);

// お知らせの新規投稿フォームの送信処理（管理者のみ、普段はフォーム自体が非表示）。
announcementCreateForm.addEventListener("submit", async (event) => {
    event.preventDefault();

    const result = await api.createAnnouncement(announcementTitleInput.value, announcementBodyEditor.innerHTML);

    if (result.ok) {
        announcementCreateForm.reset();
        // contenteditableな<div>はinput/textareaではないため、form.reset()では中身がクリアされない。
        // 投稿成功後に手動で空にしておく。
        announcementBodyEditor.innerHTML = "";
        await loadAnnouncementList();
    } else {
        showAnnouncementError("お知らせの投稿に失敗しました");
    }
});

loadAnnouncementList();
