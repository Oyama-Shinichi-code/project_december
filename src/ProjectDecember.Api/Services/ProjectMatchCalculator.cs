using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.Services;

// === このファイルについて ===
// 案件(Project)の必要スキルと、社員のプロフィール(Profile)が持つ保有スキルを突き合わせて
// 「マッチング度（0〜100%）」を算出するヘルパー。2026-12-23、ユーザー指示により
// 「案件管理のマッチング度を出したい」という要望を受けて新設。
//
// アルゴリズムの考え方（ユーザーと相談のうえ決定した方針）:
// 1. 案件の必要スキルごとに「達成度」を0〜100%で計算する。
//    達成度 = 保有レベルの点数 / 必要レベルの点数（上限100%）。
//    レベルを持っていなければ0%、必要レベル以上を満たしていれば100%、
//    レベルが足りない場合もレベル不足の度合いに応じた部分点を与える
//    （例: 必要B(3点)に対し保有D(1点)なら 1/3 ≒ 33%。厳格な0/100判定にはしない）。
//    必要スキルにRequiredLevelが指定されていない場合は「保有していれば100%」とする。
// 2. 案件全体のマッチング度は、必要スキルごとの達成度の単純平均とする
//    （スキルごとの重要度の違いは現時点では考慮しない。将来的に重要度設定を追加する場合は
//    このクラスに重み付き平均のオーバーロードを追加する形で拡張できる）。
// 3. 案件に必要スキルが1件も無い場合はマッチング度を計算できないため、常に100%として扱う
//    （「何でもできる案件」として、スキル面では誰とでもマッチするとみなす）。
/// <summary>
/// 案件の必要スキルと社員の保有スキルを比較し、マッチング度（0〜100）を算出する。
/// </summary>
public static class ProjectMatchCalculator
{
    // スキルレベルA〜Dを点数化する対応表。Aが最高レベル（ユーザー確認済みの方針）。
    // ProjectRequiredSkill.RequiredLevel / ProfileSkill.Level はどちらも同じ文字列("A"〜"D")を使う。
    private static readonly Dictionary<string, int> LevelScores = new()
    {
        ["A"] = 4,
        ["B"] = 3,
        ["C"] = 2,
        ["D"] = 1,
    };

    /// <summary>
    /// レベル文字列を点数に変換する。null・空文字・未知の値は0点（スキル自体を持っていない扱い）とする。
    /// </summary>
    private static int LevelToScore(string? level)
    {
        if (level is null)
        {
            return 0;
        }
        return LevelScores.TryGetValue(level, out var score) ? score : 0;
    }

    /// <summary>
    /// 1件の必要スキルについて、保有スキル一覧から該当するものを探し、達成度(0.0〜1.0)を計算する。
    /// スキル名の一致は大文字小文字を区別しない（表記ゆれを多少吸収するため）。
    /// </summary>
    private static double CalculateSkillAchievement(ProjectRequiredSkill requiredSkill, IReadOnlyCollection<ProfileSkill> ownedSkills)
    {
        var owned = ownedSkills.FirstOrDefault(s =>
            string.Equals(s.Name, requiredSkill.Name, StringComparison.OrdinalIgnoreCase));

        // 必要レベルの指定が無い（レベル不問）場合は、保有しているだけで満点とする。
        if (requiredSkill.RequiredLevel is null)
        {
            return owned is not null ? 1.0 : 0.0;
        }

        var requiredScore = LevelToScore(requiredSkill.RequiredLevel);
        if (requiredScore == 0)
        {
            // 必要レベルの文字列が未知の値だった場合の保険（通常は起こらない想定）。
            return owned is not null ? 1.0 : 0.0;
        }

        var ownedScore = owned is null ? 0 : LevelToScore(owned.Level);
        var achievement = (double)ownedScore / requiredScore;

        // 必要レベルを上回っていても100%を超えないようにする（超過分は評価に加点しない）。
        return Math.Min(achievement, 1.0);
    }

    /// <summary>
    /// 案件の必要スキル一覧と、社員1人分の保有スキル一覧から、マッチング度(0〜100の整数、%)を算出する。
    /// </summary>
    public static int CalculateMatchPercentage(
        IReadOnlyCollection<ProjectRequiredSkill> requiredSkills,
        IReadOnlyCollection<ProfileSkill> ownedSkills)
    {
        if (requiredSkills.Count == 0)
        {
            return 100;
        }

        var totalAchievement = requiredSkills.Sum(rs => CalculateSkillAchievement(rs, ownedSkills));
        var averageAchievement = totalAchievement / requiredSkills.Count;

        // 四捨五入してパーセント表示しやすい整数にする。
        return (int)Math.Round(averageAchievement * 100, MidpointRounding.AwayFromZero);
    }
}
