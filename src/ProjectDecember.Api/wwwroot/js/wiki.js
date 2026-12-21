// === このファイルについて ===
// 社内ナレッジ管理・Wiki画面（Pages/Wiki.cshtml）専用のロジック。2026-12-18、ユーザー指示により追加。
// このページ自体はSharePointへの静的なリンク集であり、API呼び出しや画面描画の処理は無いが、
// 他のページ（Tasks.cshtml等）と同様に「未ログインならログイン画面へ移動する」処理だけは必要なため、
// この1点のみを行う（他ページのrequireLogin()相当。ヘッダー表示自体はheader.jsが別途担当する）。

/**
 * ログイン状態を確認する。
 * 未ログインの場合はログイン画面にリダイレクトする
 * （このページは本来ログイン必須だが、直接URLを叩かれた場合の保険として行う）。
 */
async function requireLogin() {
    const result = await api.me();

    if (!result.ok) {
        window.location.href = "/login";
    }
}

requireLogin();
