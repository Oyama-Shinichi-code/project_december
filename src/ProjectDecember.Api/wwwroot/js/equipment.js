// === このファイルについて ===
// 社内設備・備品管理画面（Pages/Equipment.cshtml）専用のロジック。2026-12-17、ユーザー指示により追加。
// 備品の一覧表示（共用設備/個人貸与備品の2グループ）、管理者による追加・状態変更・削除、
// 一般ユーザーによる「借りる/返却する」操作を行う。
// EquipmentController（/api/equipment）とapi.js経由でやり取りする。

const equipmentErrorMessageEl = document.getElementById("equipment-error-message");
const equipmentCreateForm = document.getElementById("equipment-create-form");
const equipmentNameInput = document.getElementById("equipment-name-input");
const equipmentLocationInput = document.getElementById("equipment-location-input");
const equipmentTypeRentableRadio = document.getElementById("equipment-type-rentable-radio");
const equipmentSharedListEl = document.getElementById("equipment-shared-list");
const equipmentSharedEmptyEl = document.getElementById("equipment-shared-empty");
const equipmentRentableListEl = document.getElementById("equipment-rentable-list");
const equipmentRentableEmptyEl = document.getElementById("equipment-rentable-empty");
const equipmentItemTemplate = document.getElementById("equipment-item-template");

// UserRole列挙型（Models/UserRole.cs）の値。Admin=1。
// header.js側でも同じ値を ADMIN_ROLE_VALUE という名前で定義しており、このページでは
// header.jsと一緒に読み込まれるため、同名のconstを再度宣言するとSyntaxErrorでスクリプト全体が
// 実行されなくなってしまう（admin-users.jsで過去に発生した不具合と同じ原因。
// docs/CLAUDE_MISTAKES.md参照）。そのため、このファイル内だけで使う別名にしている。
const EQUIPMENT_ADMIN_ROLE_VALUE = 1;

// 状態（未使用/使用中/故障中/修理中/廃棄予定）の表示ラベル・色分け用CSSクラスの対応表。
// 2026-12-17、ユーザー指示によりUI上の並び順を「未使用→使用中→故障中→修理中→廃棄予定」に
// 変更したため、このオブジェクトの記載順もそれに合わせている（Object.entriesで
// 並び順に依存する処理は現状ないが、画面上の表示順と対応表の記載順を揃えて読みやすくする目的）。
const STATUS_LABELS = {
    Unused: "未使用",
    InUse: "使用中",
    Broken: "故障中",
    UnderRepair: "修理中",
    ScheduledForDisposal: "廃棄予定",
};
const STATUS_BADGE_CLASSES = {
    Unused: "is-equipment-status-unused",
    InUse: "is-equipment-status-in-use",
    Broken: "is-equipment-status-broken",
    UnderRepair: "is-equipment-status-under-repair",
    ScheduledForDisposal: "is-equipment-status-scheduled-for-disposal",
};

// ログイン中ユーザーの情報（id・管理者かどうか）。loadEquipmentList実行時に埋める。
// 「現在の貸与者が自分かどうか」「管理者用UIを出すかどうか」の判定に使う。
let currentUserInfo = null;

/** エラーメッセージを表示する。 */
function showEquipmentError(message) {
    equipmentErrorMessageEl.textContent = message;
    equipmentErrorMessageEl.hidden = false;
}

/**
 * 状態変更セレクト（管理者用）の見た目を、選択中の状態に応じた色に変える
 * （2026-12-17、ユーザー指示により追加。.equipment-status-select.is-equipment-status-〇〇 の
 * CSSクラスは、状態バッジ(.equipment-status-badge)と同じ色の組み合わせで用意している）。
 */
function applyStatusSelectColor(selectEl, status) {
    selectEl.className = `equipment-status-select ${STATUS_BADGE_CLASSES[status] || ""}`;
}

/**
 * 備品1件分のDOM要素を組み立てる（<template id="equipment-item-template">参照）。
 * 管理者かどうか・個人貸与備品かどうか・自分が借りているかどうかに応じて、
 * 表示するボタン・セレクトを切り替える。
 */
function buildEquipmentElement(equipment) {
    const fragment = equipmentItemTemplate.content.cloneNode(true);
    const li = fragment.querySelector(".equipment-item");

    // 表示モード側の要素。
    const viewEl = li.querySelector(".equipment-body");
    const nameEl = li.querySelector(".equipment-name");
    const statusBadgeEl = li.querySelector(".equipment-status-badge");
    const locationEl = li.querySelector(".equipment-location");
    const borrowerEl = li.querySelector(".equipment-borrower");
    const borrowButton = li.querySelector(".equipment-borrow-button");
    const returnButton = li.querySelector(".equipment-return-button");
    const statusSelect = li.querySelector(".equipment-status-select");
    const editButton = li.querySelector(".equipment-edit-button");
    const deleteButton = li.querySelector(".equipment-delete-button");

    // 編集モード側の要素（「編集」ボタンを押したときだけ見える部分。2026-12-18、ユーザー指示により追加）。
    const editForm = li.querySelector(".equipment-edit-form");
    const editNameInput = li.querySelector(".equipment-edit-name-input");
    const editLocationInput = li.querySelector(".equipment-edit-location-input");
    const editSharedRadio = li.querySelector(".equipment-edit-type-shared-radio");
    const editRentableRadio = li.querySelector(".equipment-edit-type-rentable-radio");
    const editCancelButton = li.querySelector(".equipment-edit-cancel-button");

    nameEl.textContent = equipment.name;

    statusBadgeEl.textContent = STATUS_LABELS[equipment.status] || equipment.status;
    statusBadgeEl.className = `equipment-status-badge ${STATUS_BADGE_CLASSES[equipment.status] || ""}`;

    locationEl.textContent = equipment.location ? `設置場所: ${equipment.location}` : "";

    const isAdmin = currentUserInfo && currentUserInfo.role === EQUIPMENT_ADMIN_ROLE_VALUE;

    // 管理者には状態変更セレクトを色分き表示し、状態バッジは隠す（2026-12-17、ユーザー指示により
    // 追加。セレクト自体が現在の状態を示しているので、バッジと二重表示にしない）。
    // 一般ユーザーには引き続きバッジのみを表示する（セレクトはそもそも非表示のまま）。
    if (isAdmin) {
        statusBadgeEl.hidden = true;
    }

    // 個人貸与備品のときだけ、現在の貸与者表示と「借りる/返却する」ボタンを出す。
    if (equipment.is_rentable) {
        if (equipment.current_borrower_id) {
            borrowerEl.textContent = `貸与中: ${equipment.current_borrower_username}`;
            // 自分が借りている場合だけ「返却する」ボタンを出す。
            if (currentUserInfo && equipment.current_borrower_id === currentUserInfo.id) {
                returnButton.hidden = false;
            }
        } else {
            borrowerEl.textContent = "貸与中の人はいません";
            borrowButton.hidden = false;
        }
    }

    // 管理者のみ、状態変更セレクトと編集・削除ボタンを出す。
    if (isAdmin) {
        statusSelect.hidden = false;
        statusSelect.value = equipment.status;
        applyStatusSelectColor(statusSelect, equipment.status);
        editButton.hidden = false;
        deleteButton.hidden = false;
    }

    borrowButton.addEventListener("click", async () => {
        const result = await api.borrowEquipment(equipment.id);
        if (result.ok) {
            await loadEquipmentList();
        } else {
            showEquipmentError("備品を借りられませんでした（既に借りられている可能性があります）");
        }
    });

    returnButton.addEventListener("click", async () => {
        const result = await api.returnEquipment(equipment.id);
        if (result.ok) {
            await loadEquipmentList();
        } else {
            showEquipmentError("備品の返却に失敗しました");
        }
    });

    statusSelect.addEventListener("change", async () => {
        const result = await api.updateEquipment(equipment.id, { status: statusSelect.value });
        if (result.ok) {
            // 更新成功時は一覧全体を再取得せず、セレクト自体の色だけその場で変える
            // （2026-12-17、ユーザー指示により追加。選んだ瞬間に色が変わった方が分かりやすいため）。
            applyStatusSelectColor(statusSelect, statusSelect.value);
        } else {
            showEquipmentError("状態の更新に失敗しました");
            await loadEquipmentList();
        }
    });

    // 「編集」ボタンが押されたら、表示モードを隠して編集モード（フォーム）を表示する。
    // その際、現在の値をフォームの入力欄に流し込んでおく（tasks.jsのeditButtonと同じ考え方）。
    editButton.addEventListener("click", () => {
        editNameInput.value = equipment.name;
        editLocationInput.value = equipment.location || "";
        if (equipment.is_rentable) {
            editRentableRadio.checked = true;
        } else {
            editSharedRadio.checked = true;
        }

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

        const result = await api.updateEquipment(equipment.id, {
            name: editNameInput.value,
            location: editLocationInput.value || null,
            is_rentable: editRentableRadio.checked,
        });

        if (result.ok) {
            // 一覧全体を再取得・再描画する（名称変更で共用設備/個人貸与備品の分類自体が
            // 変わる可能性があり、どちらの一覧に表示するかもやり直す必要があるため）。
            await loadEquipmentList();
        } else {
            showEquipmentError("備品の編集に失敗しました");
        }
    });

    deleteButton.addEventListener("click", async () => {
        const result = await api.deleteEquipment(equipment.id);
        if (result.ok) {
            await loadEquipmentList();
        } else {
            showEquipmentError("備品の削除に失敗しました");
        }
    });

    return li;
}

/**
 * 備品一覧を取得し、共用設備・個人貸与備品の2グループに分けて描画する。
 * 併せてログイン中ユーザーの情報（管理者かどうか等）も取得し、管理者専用UIの
 * 表示/非表示を切り替える（新規登録フォーム自体の表示/非表示もここで行う）。
 */
async function loadEquipmentList() {
    const meResult = await api.me();
    if (!meResult.ok) {
        window.location.href = "/login";
        return;
    }
    currentUserInfo = meResult.data;
    equipmentCreateForm.hidden = currentUserInfo.role !== EQUIPMENT_ADMIN_ROLE_VALUE;

    const listResult = await api.listEquipment();
    if (!listResult.ok) {
        showEquipmentError("備品一覧の取得に失敗しました");
        return;
    }

    equipmentSharedListEl.innerHTML = "";
    equipmentRentableListEl.innerHTML = "";

    const sharedItems = listResult.data.filter((equipment) => !equipment.is_rentable);
    const rentableItems = listResult.data.filter((equipment) => equipment.is_rentable);

    sharedItems.forEach((equipment) => {
        equipmentSharedListEl.appendChild(buildEquipmentElement(equipment));
    });
    rentableItems.forEach((equipment) => {
        equipmentRentableListEl.appendChild(buildEquipmentElement(equipment));
    });

    equipmentSharedEmptyEl.hidden = sharedItems.length > 0;
    equipmentRentableEmptyEl.hidden = rentableItems.length > 0;
}

// 備品の新規登録フォームの送信処理（管理者のみ、普段はフォーム自体が非表示）。
equipmentCreateForm.addEventListener("submit", async (event) => {
    event.preventDefault();

    const result = await api.createEquipment(
        equipmentNameInput.value,
        equipmentTypeRentableRadio.checked,
        equipmentLocationInput.value
    );

    if (result.ok) {
        equipmentCreateForm.reset();
        await loadEquipmentList();
    } else {
        showEquipmentError("備品の追加に失敗しました");
    }
});

loadEquipmentList();
