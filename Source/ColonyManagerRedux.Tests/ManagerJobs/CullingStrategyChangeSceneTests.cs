// CullingStrategyChangeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;
using static ColonyManagerRedux.Tests.ManagerJobLivestockSceneTests;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// What happens to the marks a <see cref="ManagerJob_Livestock"/> has placed when its culling
/// strategy changes.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class CullingStrategyChangeSceneTests
{
    /// <summary>
    /// A job that culls every one of the <paramref name="count"/> animals by
    /// <paramref name="strategy"/> and has already marked them all.
    /// </summary>
    private static (ManagerJob_Livestock Job, Pawn[] Animals) JobWithMarks(
        ManagerScene scene,
        LivestockCullingStrategy strategy,
        int count = 2
    )
    {
        var job = NewJob(scene, strategy);
        var animals = Enumerable.Range(0, count).Select(i => Tame(scene, i)).ToArray();
        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            job.TriggerPawnKind.CountTargets[(int)ageSex] = 0;
        }
        InvalidateCaches(scene.Manager);

        scene.RunJob(job);

        Expect.AreEqual(
            count,
            animals.Count(job.CullingStrategyAction.IsAlreadyCulling),
            $"The job didn't mark every animal with the {strategy} strategy."
        );
        return (job, animals);
    }

    private static int CountMarked(ManagerScene scene, Pawn[] animals, DesignationDef def) =>
        animals.Count(a => scene.Map.designationManager.DesignationOn(a, def) != null);

    private static void ExpectSwitchingToNoneRemovesTheMarks(LivestockCullingStrategy strategy)
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, strategy);
        var def = ((DesignationCullingAction)job.CullingStrategyAction).DesignationDef;

        job.CullingStrategy = LivestockCullingStrategy.None;
        scene.RunJob(job);

        Expect.AreEqual(0, CountMarked(scene, animals, def));
        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void SwitchingFromButcherToNoneRemovesTheMarks() =>
        ExpectSwitchingToNoneRemovesTheMarks(LivestockCullingStrategy.Butcher);

    [Test]
    public static void SwitchingFromReleaseToNoneRemovesTheMarks() =>
        ExpectSwitchingToNoneRemovesTheMarks(LivestockCullingStrategy.Release);

    [Test]
    public static void SwitchingFromTradeToNoneRemovesTheMarks() =>
        ExpectSwitchingToNoneRemovesTheMarks(LivestockCullingStrategy.Trade);

    [Test]
    public static void RemovingAnOldTradeMarkIsLogged()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Trade, count: 1);

        job.CullingStrategy = LivestockCullingStrategy.None;
        scene.RunJob(job);

        var expected = "ColonyManagerRedux.Livestock.Logs.RemoveOutdatedDesignation"
            .Translate(
                "ColonyManagerRedux.Livestock.Logs.Trade.Action".Translate(),
                animals[0].Label
            )
            .ToString();
        Expect.AreEqual(1, scene.NewLogs.SelectMany(l => l.Details).Count(d => d.Text == expected));
    }

    [Test]
    public static void SwitchingFromButcherToTradeReplacesTheMarks()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Butcher);

        job.CullingStrategy = LivestockCullingStrategy.Trade;
        scene.RunJob(job);

        Expect.AreEqual(0, CountMarked(scene, animals, DesignationDefOf.Slaughter));
        Expect.AreEqual(2, CountMarked(scene, animals, ManagerDesignationDefOf.CMR_TradeAnimal));
        Expect.AreEqual(2, job.Designations.Count);
    }

    [Test]
    public static void SwitchingFromTradeToSterilizeRemovesTheMarks()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Trade);

        job.CullingStrategy = LivestockCullingStrategy.Sterilize;
        scene.RunJob(job);

        Expect.AreEqual(0, CountMarked(scene, animals, ManagerDesignationDefOf.CMR_TradeAnimal));
        Expect.AreEqual(2, animals.Count(job.CullingStrategyAction.IsAlreadyCulling));
    }

    [Test]
    public static void MarksOfThePreviousStrategyAreRemovedAfterASaveAndLoad()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Butcher);
        job.CullingStrategy = LivestockCullingStrategy.None;

        var loaded = (ManagerJob_Livestock)
            ScribeRoundTrip.RoundTripJobs(scene.Manager, [job], [.. animals]).Single();
        _ = scene.Register(loaded);
        // Only the loaded job may act on the marks.
        job.IsSuspended = true;
        scene.RunJob(loaded);

        Expect.AreEqual(0, CountMarked(scene, animals, DesignationDefOf.Slaughter));
    }

    [Test]
    public static void MarksAreKeptWhileTheStrategyIsUnchanged()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Butcher);

        scene.RunJob(job);

        Expect.AreEqual(2, CountMarked(scene, animals, DesignationDefOf.Slaughter));
    }

    [Test]
    public static void SwitchingTheStrategyKeepsTamingMarks()
    {
        using var scene = new ManagerScene();
        var (job, _) = JobWithMarks(scene, LivestockCullingStrategy.Butcher);
        var wild = Wild(scene, 0);
        _ = Designate(scene, wild, DesignationDefOf.Tame);

        job.CullingStrategy = LivestockCullingStrategy.None;
        scene.RunJob(job);

        Expect.AreEqual(1, CountMarked(scene, [wild], DesignationDefOf.Tame));
    }

    [Test]
    public static void AJobThatDoesNotCullKeepsThePlayersSlaughterMarks()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.None);
        var animal = Tame(scene, 0);
        _ = Designate(scene, animal, DesignationDefOf.Slaughter);

        scene.RunJob(job);

        Expect.AreEqual(1, CountMarked(scene, [animal], DesignationDefOf.Slaughter));
    }
}
