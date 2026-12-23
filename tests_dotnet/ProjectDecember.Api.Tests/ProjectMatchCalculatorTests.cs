using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Tests;

/// <summary>
/// マッチング度算出ロジック(Services/ProjectMatchCalculator.cs)の単体テスト。2026-12-23、
/// ユーザー指示により新設。APIを経由せず計算ロジックだけを直接検証することで、
/// レベル不足時の部分点計算など境界値のパターンを素早く網羅できるようにしている。
/// </summary>
public class ProjectMatchCalculatorTests
{
    private static ProjectRequiredSkill RequiredSkill(string name, string? level) =>
        new() { Name = name, RequiredLevel = level };

    private static ProfileSkill OwnedSkill(string name, string? level) =>
        new() { Category = "開発言語", Name = name, Level = level };

    [Fact]
    public void NoRequiredSkills_ReturnsFullMatch()
    {
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill>(),
            ownedSkills: new List<ProfileSkill>());

        Assert.Equal(100, result);
    }

    [Fact]
    public void RequiredSkillNotOwned_ReturnsZero()
    {
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill> { RequiredSkill("C#", "B") },
            ownedSkills: new List<ProfileSkill>());

        Assert.Equal(0, result);
    }

    [Fact]
    public void OwnedLevelExactlyMeetsRequiredLevel_ReturnsFullMatch()
    {
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill> { RequiredSkill("C#", "B") },
            ownedSkills: new List<ProfileSkill> { OwnedSkill("C#", "B") });

        Assert.Equal(100, result);
    }

    [Fact]
    public void OwnedLevelExceedsRequiredLevel_DoesNotExceed100Percent()
    {
        // 必要B(3点)に対し保有A(4点)。4/3は100%を超えるが、上限100%に丸められることを確認。
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill> { RequiredSkill("C#", "B") },
            ownedSkills: new List<ProfileSkill> { OwnedSkill("C#", "A") });

        Assert.Equal(100, result);
    }

    [Fact]
    public void OwnedLevelBelowRequiredLevel_ReturnsPartialScore()
    {
        // 必要B(3点)に対し保有D(1点)。1/3 ≒ 33%（部分点を与える方針をユーザーと確認済み）。
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill> { RequiredSkill("C#", "B") },
            ownedSkills: new List<ProfileSkill> { OwnedSkill("C#", "D") });

        Assert.Equal(33, result);
    }

    [Fact]
    public void RequiredLevelIsNull_OwningSkillAtAnyLevelGivesFullMatch()
    {
        // 必要レベル不問の場合は、スキルを保有してさえいれば（レベルが低くても）満点とする。
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill> { RequiredSkill("C#", null) },
            ownedSkills: new List<ProfileSkill> { OwnedSkill("C#", "D") });

        Assert.Equal(100, result);
    }

    [Fact]
    public void SkillNameComparison_IsCaseInsensitive()
    {
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill> { RequiredSkill("c#", "B") },
            ownedSkills: new List<ProfileSkill> { OwnedSkill("C#", "B") });

        Assert.Equal(100, result);
    }

    [Fact]
    public void MultipleRequiredSkills_AveragesAchievementAcrossAll()
    {
        // 必要スキル2件: C#(必要A, 4点) と SQL Server(必要B, 3点)。
        // 保有: C#はA(4点, 達成100%)、SQL ServerはC(2点, 達成 2/3≒67%)。
        // 平均 = (100 + 67) / 2 ≒ 83 または 84（端数処理により変動しうるため範囲で確認）。
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill>
            {
                RequiredSkill("C#", "A"),
                RequiredSkill("SQL Server", "B"),
            },
            ownedSkills: new List<ProfileSkill>
            {
                OwnedSkill("C#", "A"),
                OwnedSkill("SQL Server", "C"),
            });

        // (1.0 + 2/3) / 2 = 0.8333... → 83%
        Assert.Equal(83, result);
    }

    [Fact]
    public void UnrelatedOwnedSkills_AreIgnored()
    {
        // 案件に不要なスキルを保有していても、マッチング度には影響しないことを確認。
        var result = ProjectMatchCalculator.CalculateMatchPercentage(
            requiredSkills: new List<ProjectRequiredSkill> { RequiredSkill("C#", "B") },
            ownedSkills: new List<ProfileSkill>
            {
                OwnedSkill("C#", "B"),
                OwnedSkill("Python", "A"),
            });

        Assert.Equal(100, result);
    }
}
