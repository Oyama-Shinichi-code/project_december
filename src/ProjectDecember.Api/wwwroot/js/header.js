// === このファイルについて ===
// 全ページ共通のヘッダー（_Layout.cshtml内の.app-header）を動かすスクリプト。
// ログイン中かどうかを/api/auth/meで確認し、ログイン中であればユーザー名・役割バッジ・
// ナビゲーションメニュー・ログアウトボタンを表示する。未ログインのページ（Login/Register）では
// このスクリプト自体を読み込まないため、常にログイン済み前提で動く（Tasks.cshtml等からのみ読み込む）。
// ログアウトボタンは2026-12-17、ユーザー指示によりTasks.cshtml側から移動してきた
// （以前は各ページ側で個別にログアウトボタンを持っていたが、共通ヘッダー側に一本化した）。
//
// api.js（apiオブジェクト）に依存するため、このファイルより前に <script src="/js/api.js">
// を読み込んでおく必要がある。

const headerUserInfoEl = document.getElementById("header-user-info");
const headerUsernameEl = document.getElementById("header-username");
const headerRoleBadgeEl = document.getElementById("header-role-badge");
const headerLogoutButtonEl = document.getElementById("header-logout-button");
const headerNavEl = document.getElementById("header-nav");
const headerAdminLinkEl = document.getElementById("header-admin-link");
const headerProjectsLinkEl = document.getElementById("header-projects-link");

// UserRole列挙型（Models/UserRole.cs）の値。Admin=1。
// JSON側はSnakeCaseNamingPolicyでプロパティ名のみ変換されるため、値（数値）はそのまま。
const ADMIN_ROLE_VALUE = 1;

/**
 * ナビゲーションメニューのうち、現在表示中のページに対応するリンクに
 * is-current-page クラスを付け、CSS側(.header-nav a.is-current-page)でハイライト表示する。
 * 2026-12-23、ユーザー指示により「ヘッダーのメニューが分かりにくい」というフィードバックを
 * 受けてヘッダーをモダンな見た目に刷新した際に追加。
 * パス一致は前方一致で見る（例: /profile?userId=5 のようにクエリが付いていても
 * 「プロフィール」リンクをハイライトできるようにするため。/tasksと/stats等、別ページの
 * パス同士が前方一致してしまうことは無い構成なので、単純な前方一致で十分と判断）。
 */
function highlightActiveNavLink() {
    const currentPath = window.location.pathname;
    headerNavEl.querySelectorAll("a").forEach((link) => {
        const linkPath = new URL(link.href, window.location.origin).pathname;
        link.classList.toggle("is-current-page", currentPath === linkPath);
    });
}

/**
 * ログイン中ユーザーの情報を取得し、ヘッダーに反映する。
 * 各ページのJS（tasks.js等）が自前で/api/auth/meを呼んでいる場合でも、
 * ヘッダー表示用に独立してもう一度呼び出す（ヘッダーをどのページからでも
 * 使い回せるようにするため、ページ固有のJSとは依存関係を持たせない）。
 */
async function initHeader() {
    const result = await api.me();

    if (!result.ok) {
        // 未ログインの場合、ヘッダーのユーザー情報・メニューは表示しない。
        // （このスクリプトを読み込むページは本来ログイン必須だが、保険として隠すだけに留め、
        // ページ遷移（リダイレクト）は各ページ固有のJS側の責務とする）
        return;
    }

    headerUsernameEl.textContent = result.data.username;
    headerRoleBadgeEl.textContent = result.data.role === ADMIN_ROLE_VALUE ? "管理者" : "メンバー";
    headerRoleBadgeEl.classList.toggle("role-badge-admin", result.data.role === ADMIN_ROLE_VALUE);

    // 管理者の場合のみ、メンバー管理・案件管理ページへのリンクを表示する。
    headerAdminLinkEl.hidden = result.data.role !== ADMIN_ROLE_VALUE;
    headerProjectsLinkEl.hidden = result.data.role !== ADMIN_ROLE_VALUE;

    headerUserInfoEl.hidden = false;
    headerNavEl.hidden = false;
    highlightActiveNavLink();
}

initHeader();

// ログアウトボタンの処理（2026-12-17、ユーザー指示によりTasks.cshtml側から移動）。
// ログアウト後はログイン画面に遷移する。
headerLogoutButtonEl.addEventListener("click", async () => {
    await api.logout();
    window.location.href = "/login";
});
