// === このファイルについて ===
// タスク統計画面（Pages/Stats.cshtml）専用のロジック。
// StatsController.GetSummary（GET /api/stats/summary）の結果を取得し、
// 合計/完了/未完了数、優先度別の内訳、週ごとの完了数をグラフ・数値として描画する。

const statsErrorMessageEl = document.getElementById("stats-error-message");
const statsTotalValueEl = document.getElementById("stats-total-value");
const statsCompletedValueEl = document.getElementById("stats-completed-value");
const statsIncompleteValueEl = document.getElementById("stats-incomplete-value");
const statsPriorityBreakdownEl = document.getElementById("stats-priority-breakdown");
const statsWeeklyChartEl = document.getElementById("stats-weekly-chart");

// 締め切り状況まわりの要素（2026-12-17、ユーザー指示により追加）。
const statsDeadlineBreakdownEl = document.getElementById("stats-deadline-breakdown");
const statsOverdueListSectionEl = document.getElementById("stats-overdue-list-section");
const statsOverdueListEl = document.getElementById("stats-overdue-list");
const statsTodayListSectionEl = document.getElementById("stats-today-list-section");
const statsTodayListEl = document.getElementById("stats-today-list");

// 優先度の表示ラベル・色分け用CSSクラス。tasks.js内の同名の対応表と同じ内容だが、
// 画面ごとに独立したJSファイル（<script>タグも別々）のため、ここで複製している
// （TextWidthHelperの複製と同じ理由。対応関係を変える場合は両方を同時に直すこと）。
const PRIORITY_LABELS = { High: "高", Medium: "中", Low: "低" };
const PRIORITY_BAR_CLASSES = {
    High: "is-priority-high",
    Medium: "is-priority-medium",
    Low: "is-priority-low",
};

/** エラーメッセージを表示する。 */
function showStatsError(message) {
    statsErrorMessageEl.textContent = message;
    statsErrorMessageEl.hidden = false;
}

/**
 * 優先度別の内訳を、優先度ごとの横棒グラフとして描画する。
 * 棒の長さは「3つの優先度のうち最大の件数」を100%として相対的に決める
 * （件数が0のときに全部0%になってしまわないよう、最大値が0なら全部0%のままにする）。
 */
function renderPriorityBreakdown(breakdown) {
    statsPriorityBreakdownEl.innerHTML = "";

    const order = ["High", "Medium", "Low"];
    const maxCount = Math.max(breakdown.high, breakdown.medium, breakdown.low, 0);
    // サーバーのJSONはsnake_case（high/medium/low）なので、キーもそれに合わせる。
    const countsByKey = { High: breakdown.high, Medium: breakdown.medium, Low: breakdown.low };

    for (const key of order) {
        const count = countsByKey[key];
        const percent = maxCount > 0 ? (count / maxCount) * 100 : 0;

        const row = document.createElement("div");
        row.className = "stats-bar-row";

        const label = document.createElement("span");
        label.className = "stats-bar-label";
        label.textContent = PRIORITY_LABELS[key];
        row.appendChild(label);

        const track = document.createElement("div");
        track.className = "stats-bar-track";
        const fill = document.createElement("div");
        fill.className = `stats-bar-fill ${PRIORITY_BAR_CLASSES[key]}`;
        fill.style.width = `${percent}%`;
        track.appendChild(fill);
        row.appendChild(track);

        const value = document.createElement("span");
        value.className = "stats-bar-value";
        value.textContent = `${count}件`;
        row.appendChild(value);

        statsPriorityBreakdownEl.appendChild(row);
    }
}

// 締め切り区分の表示ラベル・棒グラフの色分け用CSSクラス（サーバー側DeadlineBreakdownResponseの
// プロパティ（snake_case: overdue/today/within3_days/within_week/later）と対応させている）。
const DEADLINE_BUCKET_ORDER = ["overdue", "today", "within3_days", "within_week", "later"];
const DEADLINE_BUCKET_LABELS = {
    overdue: "超過",
    today: "本日",
    within3_days: "3日以内",
    within_week: "1週間以内",
    later: "それ以降",
};
const DEADLINE_BUCKET_CLASSES = {
    overdue: "is-deadline-overdue",
    today: "is-deadline-today",
    within3_days: "is-deadline-within-3-days",
    within_week: "is-deadline-within-week",
    later: "is-deadline-later",
};

/**
 * 締め切りの近さ別の件数（超過/本日/3日以内/1週間以内/それ以降）を横棒グラフとして描画する。
 * renderPriorityBreakdownと同じ考え方（最大件数を100%とした相対表示）。
 */
function renderDeadlineBreakdown(breakdown) {
    statsDeadlineBreakdownEl.innerHTML = "";

    const countsByKey = {
        overdue: breakdown.overdue,
        today: breakdown.today,
        within3_days: breakdown.within3_days,
        within_week: breakdown.within_week,
        later: breakdown.later,
    };
    const maxCount = Math.max(...Object.values(countsByKey), 0);

    for (const key of DEADLINE_BUCKET_ORDER) {
        const count = countsByKey[key];
        const percent = maxCount > 0 ? (count / maxCount) * 100 : 0;

        const row = document.createElement("div");
        row.className = "stats-bar-row";

        const label = document.createElement("span");
        label.className = "stats-bar-label stats-bar-label-wide";
        label.textContent = DEADLINE_BUCKET_LABELS[key];
        row.appendChild(label);

        const track = document.createElement("div");
        track.className = "stats-bar-track";
        const fill = document.createElement("div");
        fill.className = `stats-bar-fill ${DEADLINE_BUCKET_CLASSES[key]}`;
        fill.style.width = `${percent}%`;
        track.appendChild(fill);
        row.appendChild(track);

        const value = document.createElement("span");
        value.className = "stats-bar-value";
        value.textContent = `${count}件`;
        row.appendChild(value);

        statsDeadlineBreakdownEl.appendChild(row);
    }
}

/**
 * 期限超過・本日期限のタスク名一覧を描画する。該当タスクが無ければセクションごと隠す
 * （「一目でわかる」ようにするための一覧なので、空の見出しだけが表示され続けるのを防ぐ）。
 */
function renderDeadlineTaskList(listEl, sectionEl, tasks) {
    listEl.innerHTML = "";

    if (tasks.length === 0) {
        sectionEl.hidden = true;
        return;
    }

    sectionEl.hidden = false;
    for (const task of tasks) {
        const item = document.createElement("li");
        item.className = "stats-deadline-list-item";
        item.textContent = task.due_date ? `${task.title}（期限: ${task.due_date}）` : task.title;
        listEl.appendChild(item);
    }
}

/** "yyyy-MM-dd" 形式の日付文字列を "M/D" 形式（週のラベル表示用）に変換する。 */
function formatWeekLabel(isoDateString) {
    const [, month, day] = isoDateString.split("-");
    return `${Number(month)}/${Number(day)}`;
}

/**
 * 週ごとの完了数を、縦棒グラフとして描画する。
 * 棒の高さは「8週間のうち最大の件数」を100%として相対的に決める。
 */
function renderWeeklyCompletions(weeklyCompletions) {
    statsWeeklyChartEl.innerHTML = "";

    const maxCount = Math.max(...weeklyCompletions.map((w) => w.count), 0);

    for (const week of weeklyCompletions) {
        const percent = maxCount > 0 ? (week.count / maxCount) * 100 : 0;

        const column = document.createElement("div");
        column.className = "stats-weekly-column";

        const barArea = document.createElement("div");
        barArea.className = "stats-weekly-bar-area";
        const bar = document.createElement("div");
        bar.className = "stats-weekly-bar";
        bar.style.height = `${percent}%`;
        bar.title = `${week.count}件`;
        barArea.appendChild(bar);
        column.appendChild(barArea);

        const countLabel = document.createElement("span");
        countLabel.className = "stats-weekly-count";
        countLabel.textContent = week.count;
        column.appendChild(countLabel);

        const weekLabel = document.createElement("span");
        weekLabel.className = "stats-weekly-label";
        weekLabel.textContent = formatWeekLabel(week.week_start);
        column.appendChild(weekLabel);

        statsWeeklyChartEl.appendChild(column);
    }
}

/** サーバーから統計サマリーを取得し、画面全体を描画する。 */
async function loadStats() {
    const result = await api.getStatsSummary();

    if (!result.ok) {
        showStatsError("統計情報の取得に失敗しました");
        return;
    }

    const summary = result.data;
    statsTotalValueEl.textContent = summary.total_tasks;
    statsCompletedValueEl.textContent = summary.completed_tasks;
    statsIncompleteValueEl.textContent = summary.incomplete_tasks;

    renderPriorityBreakdown(summary.priority_breakdown);
    renderWeeklyCompletions(summary.weekly_completions);

    renderDeadlineBreakdown(summary.deadline_breakdown);
    renderDeadlineTaskList(statsOverdueListEl, statsOverdueListSectionEl, summary.deadline_breakdown.overdue_tasks);
    renderDeadlineTaskList(statsTodayListEl, statsTodayListSectionEl, summary.deadline_breakdown.today_tasks);
}

loadStats();
