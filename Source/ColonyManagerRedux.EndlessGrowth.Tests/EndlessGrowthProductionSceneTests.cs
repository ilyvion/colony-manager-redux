// EndlessGrowthProductionSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using ColonyManagerRedux.Tests;
using DevTools.Testing;
using SlimeSenpai.EndlessGrowth;

namespace ColonyManagerRedux.EndlessGrowth.Tests;

/// <summary>
/// Production jobs' skill ranges when Endless Growth raises its bill cap in a game.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class EndlessGrowthProductionSceneTests
{
    private static ManagerJob_Production AddProductionJob(ManagerScene scene) =>
        scene.AddJob<ManagerJob_Production>("CM_ProductionManager");

    [Test]
    public static void NewJobsSkillRangeEndsAtEndlessGrowthsCap()
    {
        using var scene = new ManagerScene();
        EndlessGrowthPatchesTests.SetEndlessGrowthState(
            scene.OnDispose,
            maxLevel: -1,
            gapForMaxBill: 20,
            maxPawnLevel: 130
        );

        var job = AddProductionJob(scene);

        Expect.AreEqual(new IntRange(0, 150), job.AllowedSkillRange);
    }

    [Test]
    public static void ARangeAtTheCapFollowsACapRaise()
    {
        using var scene = new ManagerScene();
        EndlessGrowthPatchesTests.SetEndlessGrowthState(
            scene.OnDispose,
            maxLevel: -1,
            gapForMaxBill: 20,
            maxPawnLevel: 80
        );
        var job = AddProductionJob(scene);
        job.AllowedSkillRange = new IntRange(5, 100);

        CommonPatches.CheckMaxLevel(130);

        Expect.AreEqual(new IntRange(5, 150), job.AllowedSkillRange);
    }

    [Test]
    public static void ARangeBelowTheCapStaysOnACapRaise()
    {
        using var scene = new ManagerScene();
        EndlessGrowthPatchesTests.SetEndlessGrowthState(
            scene.OnDispose,
            maxLevel: -1,
            gapForMaxBill: 20,
            maxPawnLevel: 80
        );
        var job = AddProductionJob(scene);
        job.AllowedSkillRange = new IntRange(5, 60);

        CommonPatches.CheckMaxLevel(130);

        Expect.AreEqual(new IntRange(5, 60), job.AllowedSkillRange);
    }

    [Test]
    public static void ALevelThatLeavesTheCapLeavesTheRangeAlone()
    {
        using var scene = new ManagerScene();
        EndlessGrowthPatchesTests.SetEndlessGrowthState(
            scene.OnDispose,
            maxLevel: -1,
            gapForMaxBill: 20,
            maxPawnLevel: 10
        );
        var job = AddProductionJob(scene);
        job.AllowedSkillRange = new IntRange(5, 100);

        // Endless Growth's cap is at least 100, so a highest level of 50 doesn't raise it.
        CommonPatches.CheckMaxLevel(50);

        Expect.AreEqual(new IntRange(5, 100), job.AllowedSkillRange);
    }
}
