// CullingStrategyChangeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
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
    internal static (ManagerJob_Livestock Job, Pawn[] Animals) JobWithMarks(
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

    internal static int CountMarked(ManagerScene scene, Pawn[] animals, DesignationDef def) =>
        animals.Count(a => scene.Map.designationManager.DesignationOn(a, def) != null);

    /// <summary>
    /// Has <paramref name="job"/> tame all of <paramref name="animals"/> and no other animals.
    /// </summary>
    internal static void TameOnly(ManagerScene scene, ManagerJob_Livestock job, Pawn[] animals)
    {
        // The shared map may have no colonists to reach the animals.
        job.ShouldCheckReachable = false;
        job.TryTameMore = true;
        job.TamePastTargets = true;
        job.TameArea = scene.AddArea("CMRTest taming", animals.Select(a => a.Position));
        job.InvertTameArea = false;
    }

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

    // Sterilization surgeries

    internal static Bill_Medical[] SterilizeBillsOn(Pawn animal) =>
        [
            .. animal
                .health.surgeryBills.Bills.OfType<Bill_Medical>()
                .Where(b => b.recipe == RecipeDefOf.Sterilize),
        ];

    internal static Bill_Medical AddPlayersSterilizeBill(Pawn animal)
    {
        var bill = new Bill_Medical(RecipeDefOf.Sterilize, null);
        animal.health.surgeryBills.AddBill(bill);
        return bill;
    }

    [Test]
    public static void SwitchingFromSterilizeToNoneRemovesTheJobsSurgeries()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);

        job.CullingStrategy = LivestockCullingStrategy.None;
        scene.RunJob(job);

        Expect.IsEmpty(animals.SelectMany(SterilizeBillsOn));
    }

    [Test]
    public static void SwitchingFromSterilizeToButcherReplacesTheJobsSurgeries()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);

        job.CullingStrategy = LivestockCullingStrategy.Butcher;
        scene.RunJob(job);

        Expect.IsEmpty(animals.SelectMany(SterilizeBillsOn));
        Expect.AreEqual(2, CountMarked(scene, animals, DesignationDefOf.Slaughter));
    }

    [Test]
    public static void RemovingAnOldSurgeryIsLogged()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize, count: 1);

        job.CullingStrategy = LivestockCullingStrategy.None;
        scene.RunJob(job);

        var expected = "ColonyManagerRedux.Livestock.Logs.RemoveOutdatedDesignation"
            .Translate(RecipeDefOf.Sterilize.label, animals[0].Label)
            .ToString();
        Expect.AreEqual(1, scene.NewLogs.SelectMany(l => l.Details).Count(d => d.Text == expected));
    }

    [Test]
    public static void SwitchingFromSterilizeKeepsThePlayersSurgeries()
    {
        using var scene = new ManagerScene();
        var playersAnimal = Tame(scene, 5);
        var playersBill = AddPlayersSterilizeBill(playersAnimal);
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);
        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            job.TriggerPawnKind.CountTargets[(int)ageSex] = 0;
        }
        InvalidateCaches(scene.Manager);
        scene.RunJob(job);
        Expect.AreEqual(1, SterilizeBillsOn(animal).Length);

        job.CullingStrategy = LivestockCullingStrategy.None;
        scene.RunJob(job);

        Expect.IsEmpty(SterilizeBillsOn(animal));
        Expect.ReferencesAreEqual(playersBill, SterilizeBillsOn(playersAnimal).Single());
    }

    [Test]
    public static void SurgeriesAreKeptWhileTheStrategyIsUnchanged()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);

        scene.RunJob(job);

        Expect.AreEqual(2, animals.Sum(a => SterilizeBillsOn(a).Length));
    }

    [Test]
    public static void SurgeriesOfThePreviousStrategyAreRemovedAfterASaveAndLoad()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);
        var playersAnimal = Tame(scene, 5);
        _ = AddPlayersSterilizeBill(playersAnimal);
        job.CullingStrategy = LivestockCullingStrategy.None;

        var loaded = (ManagerJob_Livestock)
            ScribeRoundTrip
                .RoundTripJobs(
                    scene.Manager,
                    [job],
                    [.. animals, .. animals.Append(playersAnimal).SelectMany(SterilizeBillsOn)]
                )
                .Single();
        _ = scene.Register(loaded);
        // Only the loaded job may act on the surgeries.
        job.IsSuspended = true;
        scene.RunJob(loaded);

        Expect.IsEmpty(animals.SelectMany(SterilizeBillsOn));
        Expect.AreEqual(1, SterilizeBillsOn(playersAnimal).Length);
    }

    [Test]
    public static void SurgeriesFromASaveWithoutTrackingAreKept()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);
        job.CullingStrategy = LivestockCullingStrategy.None;
        ILoadReferenceable[] references = [.. animals, .. animals.SelectMany(SterilizeBillsOn)];
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job]),
                references
            )
        );
        const string pattern = @"<sterilizeBills>[\s\S]*?</sterilizeBills>";
        Expect.IsTrue(Regex.IsMatch(xml, pattern), "The saved job has no sterilizeBills element.");

        var jobs = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(
            Regex.Replace(xml, pattern, ""),
            new ScribeRoundTrip.ManagerHarness(scene.Manager, jobs, references)
        );
        var loaded = (ManagerJob_Livestock)jobs.Jobs.Single();
        _ = scene.Register(loaded);
        // Only the loaded job may act on the surgeries.
        job.IsSuspended = true;
        scene.RunJob(loaded);

        Expect.AreEqual(2, animals.Sum(a => SterilizeBillsOn(a).Length));
    }

    [Test]
    public static void CancelledSurgeriesAreNotSaved()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);
        var cancelled = SterilizeBillsOn(animals[0]).Single();
        var kept = SterilizeBillsOn(animals[1]).Single();
        cancelled.billStack.Delete(cancelled);

        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job]),
                [.. animals, kept]
            )
        );

        Expect.IsFalse(xml.Contains($">{cancelled.GetUniqueLoadID()}<", StringComparison.Ordinal));
        Expect.IsTrue(xml.Contains($">{kept.GetUniqueLoadID()}<", StringComparison.Ordinal));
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
        var mark = Designate(scene, wild, DesignationDefOf.Tame);
        TameOnly(scene, job, [wild]);
        InvalidateCaches(scene.Manager);

        job.CullingStrategy = LivestockCullingStrategy.None;
        scene.RunJob(job);

        Expect.ReferencesAreEqual(
            mark,
            scene.Map.designationManager.DesignationOn(wild, DesignationDefOf.Tame)
        );
        Expect.IsTrue(job.Designations.Contains(mark));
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
