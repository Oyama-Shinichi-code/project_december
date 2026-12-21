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

// === ここから検索機能（2026-12-21、ユーザー指示により追加） ===
// このページはファイルリンク（<li>）と、見出し自体がリンクになっている「フォルダへのリンク見出し」
// （<h4>/<h5>/<h6>の直接の子が<a>になっているもの）の2種類のリンク項目を持つ。
// 一方、「08.個人情報保護規程」のような、それ自体はリンクではなく配下の項目をまとめるだけの
// 見出し（グループ見出し）も存在する。検索で絞り込む対象は前者（実際のリンク項目）だけとし、
// グループ見出しは常に表示したままにする（階層構造の道しるべとして残すため）。
// こうすることで、「どのグループ見出しの配下にどこまでの項目が属するか」という複雑な階層判定を
// JS側で行わなくても、見た目として迷わない検索結果を作れる。

/**
 * 検索キーワード文字列を、OR検索用の単語配列に変換する。
 * 例: "  会社規程   セキュリティ " → ["会社規程", "セキュリティ"]
 * スペース（全角スペースも含む）で区切り、空文字は除外する。
 */
function parseSearchTerms(rawQuery) {
    return rawQuery
        .trim()
        .toLowerCase()
        // \s は半角スペースのみなので、全角スペース（　）も区切り文字として扱えるよう別途指定する。
        .split(/[\s　]+/)
        .filter((term) => term.length > 0);
}

/**
 * 1つのテキストが、検索語のいずれか1つでも含んでいればtrue（＝OR検索）を返す。
 * 検索語が1つも無い（＝未入力）場合は、絞り込みなしとして常にtrueを返す。
 */
function matchesAnyTerm(text, terms) {
    if (terms.length === 0) {
        return true;
    }
    const lowerText = text.toLowerCase();
    return terms.some((term) => lowerText.includes(term));
}

/**
 * 検索ボックスの入力内容に応じて、ページ内のリンク項目の表示・非表示を切り替える。
 * hidden属性ではなく直接style.displayを操作している。これは、hidden属性は
 * displayプロパティを持つクラスと組み合わせると優先度の関係で効かないことがある
 * （CLAUDE.md参照の既知の問題）ため、それを避けて確実に表示・非表示を切り替えるため。
 */
function filterWikiContent(rawQuery) {
    const terms = parseSearchTerms(rawQuery);
    let visibleCount = 0;

    // (1) ファイルリンクの一覧（<ul class="wiki-link-list">の各<li>）を検索語で絞り込む。
    document.querySelectorAll(".wiki-link-list").forEach((listElement) => {
        let anyLiVisibleInThisList = false;

        listElement.querySelectorAll(":scope > li").forEach((li) => {
            const isMatch = matchesAnyTerm(li.textContent, terms);
            li.style.display = isMatch ? "" : "none";
            if (isMatch) {
                anyLiVisibleInThisList = true;
                visibleCount++;
            }
        });

        // 配下の<li>が1件も表示されないリストは、空の余白だけが残らないようリスト自体も隠す。
        listElement.style.display = anyLiVisibleInThisList ? "" : "none";
    });

    // (2) 見出し自体がリンクになっている「フォルダへのリンク見出し」を検索語で絞り込む。
    //     （直接の子要素が<a>であるものだけが対象。グループ見出しは対象外のため常に表示される）
    document.querySelectorAll(".wiki-section h3, .wiki-section h4, .wiki-section h5, .wiki-section h6").forEach((heading) => {
        const linkChild = heading.querySelector(":scope > a");
        if (!linkChild) {
            // リンクを持たないグループ見出し（例: "08.個人情報保護規程..."）は常に表示したままにする。
            return;
        }
        const isMatch = matchesAnyTerm(heading.textContent, terms);
        heading.style.display = isMatch ? "" : "none";
        if (isMatch) {
            visibleCount++;
        }
    });

    // 検索結果の件数を画面上部に表示する（未入力時は何も表示しない）。
    const countElement = document.getElementById("wiki-search-count");
    if (countElement) {
        countElement.textContent = terms.length === 0 ? "" : `${visibleCount}件ヒット`;
    }
}

/**
 * 検索ボックスにイベントリスナー（入力のたびに実行される処理）を登録する。
 * "input"イベントは、キー入力・貼り付け・クリアボタンのクリックなど、値が変わるたびに発生する。
 */
function setupWikiSearch() {
    const inputElement = document.getElementById("wiki-search-input");
    if (!inputElement) {
        return;
    }
    inputElement.addEventListener("input", () => {
        filterWikiContent(inputElement.value);
    });
}

setupWikiSearch();

// === ここからピン留め（お気に入り）機能（2026-12-21、ユーザー指示により追加） ===
// 「よく見るリンク」をブラウザのlocalStorageに保存しておき、ページ上部にまとめて表示する機能。
// localStorageはブラウザ（端末）ごとに保存される領域で、サーバー側のDBは一切使わない
// （「ユーザーごとに記憶したい」という要望に対して、DB設計を変更せずに済む簡易的な実現方法）。
// このページのリンク項目は160件以上あり、1件ずつHTMLにピン留めボタンを書くのは非現実的なため、
// ページ読み込み時にJS側で全リンク項目を走査し、動的にピン留めボタン（☆/★）を追加する。

const WIKI_PINNED_STORAGE_KEY = "wiki-pinned-links";

/**
 * localStorageから、ピン留め済みリンクの配列を読み込む。
 * 配列の各要素は { href: "リンク先URL", text: "表示名" } の形。
 */
function loadPinnedLinks() {
    try {
        const raw = localStorage.getItem(WIKI_PINNED_STORAGE_KEY);
        return raw ? JSON.parse(raw) : [];
    } catch (e) {
        // 万が一localStorageの中身が壊れていても、ページ全体が動かなくなることは避けたいので、
        // その場合は「ピン留めなし」として扱う。
        return [];
    }
}

/** ピン留め済みリンクの配列をlocalStorageに保存する。 */
function savePinnedLinks(pinnedLinks) {
    localStorage.setItem(WIKI_PINNED_STORAGE_KEY, JSON.stringify(pinnedLinks));
}

/** 指定したURL（href）が、現在ピン留めされているかどうかを返す。 */
function isPinned(href, pinnedLinks) {
    return pinnedLinks.some((item) => item.href === href);
}

/**
 * ピン留めのON/OFFを切り替える。
 * まだピン留めされていなければ追加し、既にピン留めされていれば一覧から取り除く。
 */
function togglePin(href, text) {
    let pinnedLinks = loadPinnedLinks();
    if (isPinned(href, pinnedLinks)) {
        pinnedLinks = pinnedLinks.filter((item) => item.href !== href);
    } else {
        pinnedLinks.push({ href: href, text: text });
    }
    savePinnedLinks(pinnedLinks);
    refreshPinButtonStates(pinnedLinks);
    renderPinnedSection(pinnedLinks);
}

/**
 * 本文中にある全てのピン留めボタンの見た目（☆＝未ピン留め／★＝ピン留め済み）を、
 * 現在の保存状態に合わせて更新する（ページ上部の「よく見るリンク」欄とは別に、
 * 本文側に元々ある☆ボタンの表示を揃えるためのもの）。
 */
function refreshPinButtonStates(pinnedLinks) {
    document.querySelectorAll(".wiki-pin-btn").forEach((btn) => {
        const href = btn.dataset.href;
        const pinned = isPinned(href, pinnedLinks);
        btn.textContent = pinned ? "★" : "☆";
        btn.classList.toggle("pinned", pinned);
        btn.setAttribute("aria-label", pinned ? "ピン留めを外す" : "ピン留めする");
    });
}

/**
 * 画面上部の「よく見るリンク」欄（#wiki-pinned-section）を、現在のピン留め状態に合わせて
 * 一から作り直す（件数が少ないため、差分更新ではなく毎回作り直す単純な実装にしている）。
 */
function renderPinnedSection(pinnedLinks) {
    const section = document.getElementById("wiki-pinned-section");
    const list = document.getElementById("wiki-pinned-list");
    if (!section || !list) {
        return;
    }

    list.textContent = ""; // 既存の表示をクリアしてから作り直す

    pinnedLinks.forEach((item) => {
        const li = document.createElement("li");

        const link = document.createElement("a");
        link.href = item.href;
        link.target = "_blank";
        link.rel = "noopener";
        link.textContent = item.text;
        li.appendChild(link);

        // この欄の中のボタンは「ピン留めを外す」専用（常に★表示）。
        const unpinBtn = document.createElement("button");
        unpinBtn.type = "button";
        unpinBtn.className = "wiki-pin-btn pinned";
        unpinBtn.textContent = "★";
        unpinBtn.title = "ピン留めを外す";
        unpinBtn.setAttribute("aria-label", "ピン留めを外す");
        unpinBtn.addEventListener("click", () => togglePin(item.href, item.text));
        li.appendChild(unpinBtn);

        list.appendChild(li);
    });

    // ピン留めが1件も無い場合は欄自体を非表示にする。hidden属性は使わず、直接style.displayを
    // 操作している（hidden属性はdisplay指定を持つクラスと組み合わせると効かなくなることがある
    // という既知の問題があるため、それを避けて確実に表示・非表示を切り替える）。
    section.style.display = pinnedLinks.length > 0 ? "" : "none";
}

/**
 * ファイルリンク（<ul class="wiki-link-list">内の<li><a>）と、見出し自体がリンクになっている
 * 項目（<h4>/<h5>/<h6>の直接の子が<a>になっているもの）の両方に対して、
 * ピン留め用の☆/★ボタンをページ読み込み時に動的に追加する。
 */
function setupPinButtons() {
    const pinnedLinks = loadPinnedLinks();

    const linkElements = [
        ...document.querySelectorAll(".wiki-link-list > li > a"),
        ...document.querySelectorAll(".wiki-section h4 > a, .wiki-section h5 > a, .wiki-section h6 > a"),
    ];

    linkElements.forEach((a) => {
        const href = a.getAttribute("href");
        const text = a.textContent.trim();
        const pinned = isPinned(href, pinnedLinks);

        const pinBtn = document.createElement("button");
        pinBtn.type = "button";
        pinBtn.className = pinned ? "wiki-pin-btn pinned" : "wiki-pin-btn";
        pinBtn.dataset.href = href;
        pinBtn.textContent = pinned ? "★" : "☆";
        pinBtn.setAttribute("aria-label", pinned ? "ピン留めを外す" : "ピン留めする");
        pinBtn.addEventListener("click", () => togglePin(href, text));

        // <a>の内側ではなく直後（兄弟要素として）挿入する。<a>の中にボタンを入れてしまうと、
        // ボタンをクリックしたつもりが<a>のクリック領域にも含まれてしまい、
        // ピン留め操作のはずがリンク先に遷移してしまう事故が起きるため。
        a.insertAdjacentElement("afterend", pinBtn);
    });

    renderPinnedSection(pinnedLinks);
}

setupPinButtons();
