// === このファイルについて ===
// 管理者用メンバー一覧画面（Pages/Admin/Users.cshtml）専用のロジック。
// 全ユーザーの一覧を取得し、各ユーザーの役割（管理者/メンバー）を切り替える操作を行う。
// AdminControllerは管理者以外からのアクセスを403で拒否するため、このスクリプトでも
// 一覧取得に失敗した場合はその旨をエラーメッセージとして表示する。

const errorMessageEl = document.getElementById("admin-error-message");
const userListEl = document.getElementById("admin-user-list");
const userRowTemplate = document.getElementById("admin-user-row-template");

// 固定の初期管理者アカウントのユーザー名。Models/User.cs の InitialAdminUsername と同じ値。
// このユーザーは削除・降格のどちらもAPI側で拒否されるため、画面上もボタン自体を出さない
// （押しても403になるだけなので、操作できないことを分かりやすくするため）。
const INITIAL_ADMIN_USERNAME = "master_admin";

// UserRole列挙型（Models/UserRole.cs）の値。Admin=1, Member=0。
// header.js側でも同じ値を ADMIN_ROLE_VALUE という名前で定義しており、このページでは
// header.jsと一緒に読み込まれるため、同名のconstを再度宣言するとSyntaxErrorで
// スクリプト全体が実行されなくなってしまう（ユーザー一覧が表示されない不具合の原因になった）。
// そのため、このファイル内だけで使う別名にしている。
const ADMIN_USERS_ROLE_VALUE = 1;

function showError(message) {
    errorMessageEl.textContent = message;
    errorMessageEl.hidden = false;
}

/**
 * ユーザー1件分のデータから、テーブルの1行（tr要素）を組み立てる。
 */
function buildUserRow(user) {
    const fragment = userRowTemplate.content.cloneNode(true);
    const row = fragment.querySelector("tr");

    row.querySelector(".admin-user-id").textContent = user.id;
    row.querySelector(".admin-user-role").textContent = user.role === ADMIN_USERS_ROLE_VALUE ? "管理者" : "メンバー";

    // ユーザー名をリンクにして、クリックすると管理者用プロフィール閲覧ページ（読み取り専用）に遷移する。
    const usernameCell = row.querySelector(".admin-user-username");
    const usernameLink = document.createElement("a");
    usernameLink.href = `/profile?userId=${user.id}`;
    usernameLink.textContent = user.username;
    usernameCell.appendChild(usernameLink);

    const promoteButton = row.querySelector(".admin-promote-button");
    const demoteButton = row.querySelector(".admin-demote-button");

    if (user.username === INITIAL_ADMIN_USERNAME) {
        // 固定の初期管理者は役割変更の対象外なので、操作ボタン自体を出さない。
        promoteButton.hidden = true;
        demoteButton.hidden = true;
    } else if (user.role === ADMIN_USERS_ROLE_VALUE) {
        // 既に管理者のユーザーには「降格」ボタンのみ表示する。
        promoteButton.hidden = true;
    } else {
        // 一般メンバーには「昇格」ボタンのみ表示する。
        demoteButton.hidden = true;
    }

    promoteButton.addEventListener("click", async () => {
        const result = await api.promoteUser(user.id);
        if (result.ok) {
            await loadUsers();
        } else {
            showError("昇格処理に失敗しました");
        }
    });

    demoteButton.addEventListener("click", async () => {
        const result = await api.demoteUser(user.id);
        if (result.ok) {
            await loadUsers();
        } else {
            showError("降格処理に失敗しました");
        }
    });

    return row;
}

/**
 * サーバーから最新のユーザー一覧を取得し、画面に描画し直す。
 */
async function loadUsers() {
    const result = await api.listUsers();

    if (!result.ok) {
        // 管理者でないユーザーがこのページを直接開いた場合もここに来る（403）。
        const detail = result.data && result.data.detail ? result.data.detail : "ユーザー一覧の取得に失敗しました";
        showError(detail);
        return;
    }

    userListEl.innerHTML = "";
    for (const user of result.data) {
        userListEl.appendChild(buildUserRow(user));
    }
}

loadUsers();
