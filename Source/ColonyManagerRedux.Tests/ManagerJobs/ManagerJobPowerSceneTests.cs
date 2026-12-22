// ManagerJobPowerSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The Power job's building/comp list refresh and its post-import deduplication, on real
/// powered buildings.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobPowerSceneTests
{
    private static readonly ThingDef Lamp = DefDatabase<ThingDef>.GetNamed("StandingLamp");
    private static readonly ThingDef Battery = DefDatabase<ThingDef>.GetNamed("Battery");

    private static ManagerJob_Power AddPowerJob(ManagerScene scene) =>
        scene.AddJob<ManagerJob_Power>("CM_PowerManager");

    private static IntVec3 CellFor(ManagerScene scene, int index) =>
        scene.Cells(1, 1, offsetX: -12, offsetZ: index * 3).First();

    private static Coroutine RefreshThatThrows()
    {
        yield return ResumeImmediately.Singleton;
        throw new InvalidOperationException("Refresh failed on purpose");
    }

    [Test]
    [WarningsAllowed("caused exception on coroutine")]
    [ErrorsAllowed("Refreshing the comp lists of power job .* after loading it failed")]
    public static void FailedRefreshIsLoggedAsAnErrorWithoutThrowing()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);

        // Throwing would break loading or importing the job.
        var errors = ManagerScene.CaptureErrors(() =>
            job.RefreshListsOrLogError(RefreshThatThrows(), "comp lists", "loading")
        );

        Expect.IsTrue(
            errors.Any(e =>
                e.Contains(job.GetUniqueLoadID(), StringComparison.Ordinal)
                && e.Contains("Refresh failed on purpose", StringComparison.Ordinal)
            )
        );
    }

    [Test]
    public static void PostImportOfSeveralPowerJobsKeepsOnlyTheImportedOne()
    {
        using var scene = new ManagerScene();
        _ = AddPowerJob(scene);
        _ = AddPowerJob(scene);
        var imported = AddPowerJob(scene);

        imported.PostImport();

        Expect.AreEqual(1, scene.Manager.JobTracker.Jobs.Count());
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(imported));
    }

    [Test]
    public static void AddAutoCreatedJobAddsAnUnusedAutoCreatedJob()
    {
        using var scene = new ManagerScene();

        var job = ManagerTab_Power.AddAutoCreatedJob(
            scene.Manager,
            DefDatabase<ManagerDef>.GetNamed("CM_PowerManager"),
            autoSuspendOnNonHomeMaps: false
        );

        Expect.IsTrue(scene.Manager.JobTracker.HasJob(job));
        Expect.IsTrue(job.AutoCreated);
        Expect.IsTrue(job.IsUnusedAutoCreatedJob);
    }

    [Test]
    public static void ResearchFinishedSkipsAManagerWithoutAPowerTab()
    {
        using var scene = new ManagerScene();
        var tabs = scene.Manager._tabs;
        var powerTabs = tabs.Select((tab, index) => (tab, index))
            .Where(t => t.tab is ManagerTab_Power)
            .ToList();
        Expect.IsTrue(powerTabs.Count > 0);
        _ = tabs.RemoveAll(t => t is ManagerTab_Power);
        try
        {
            ManagerTab_Power.OnPowerResearchedFinished();
        }
        finally
        {
            foreach (var (tab, index) in powerTabs)
            {
                tabs.Insert(index, tab);
            }
        }
    }

    [Test]
    public static void AutoCreatedJobIsNoLongerUnusedOnceItHasRun()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        job.AutoCreated = true;

        job.Touch();

        Expect.IsFalse(job.IsUnusedAutoCreatedJob);
    }

    [Test]
    public static void PowerJobThatWasNotAutoCreatedIsNotUnusedAutoCreated()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);

        Expect.IsFalse(job.IsUnusedAutoCreatedJob);
    }

    [Test]
    public static void AutoCreatedSurvivesASaveRoundTrip()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        job.AutoCreated = true;
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );

        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));

        Expect.IsTrue(((ManagerJob_Power)loaded.Jobs.Single()).AutoCreated);
    }

    [Test]
    public static void RefreshListsPicksUpTradersAndBatteriesByDef()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        var lamp = scene.SpawnBuilding(Lamp, CellFor(scene, 0));
        var battery = scene.SpawnBuilding(Battery, CellFor(scene, 1));

        job.PostImport();

        Expect.IsTrue(job._traderBuildings.Contains(lamp));
        Expect.IsTrue(job._batteryBuildings.Contains(battery));
        var lampIndex = ManagerJob_Power.TraderDefs.IndexOf(Lamp);
        var batteryIndex = ManagerJob_Power.BatteryDefs.IndexOf(Battery);
        Expect.AreEqual(1, job._traders[lampIndex].Count);
        Expect.AreEqual(1, job._batteries[batteryIndex].Count);
    }

    [Test]
    public static void RefreshAfterRemovingTheLastBuildingOfADefEmptiesItsList()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        var lamp = scene.SpawnBuilding(Lamp, CellFor(scene, 0));
        _ = scene.SpawnBuilding(Battery, CellFor(scene, 1));
        job.PostImport();

        lamp.Destroy();
        job.PostImport();

        var lampIndex = ManagerJob_Power.TraderDefs.IndexOf(Lamp);
        Expect.IsFalse(job._traderBuildings.Contains(lamp));
        Expect.AreEqual(0, job._traders[lampIndex].Count);
        Expect.AreEqual(1, job._batteryBuildings.Count);
    }

    [Test]
    public static void RefreshTrimsCompListsWhenTheTraderDefSetShrinks()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        job.PostImport();
        var expected = ManagerJob_Power.TraderDefs.Count;
        job._traders.Add([]);
        job._traders.Add([]);
        job._traders.Add([]);

        job.PostImport();

        Expect.AreEqual(expected, job._traders.Count);
    }

    [Test]
    public static void HistoryUpdateJoinsBuildingsByDef()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        _ = scene.SpawnBuilding(Lamp, CellFor(scene, 0));
        _ = scene.SpawnBuilding(Lamp, CellFor(scene, 1));

        var tick = Find.TickManager.TicksGame;
        ManagerScene.RunToCompletion(
            new ManagerJob_Power.HistoryWorker().HistoryUpdateCoroutine(job, tick)
        );

        var lampIndex = ManagerJob_Power.TraderDefs.IndexOf(Lamp);
        Expect.AreEqual(2, job._traders[lampIndex].Count);
    }

    // Casting a float outside int's range gives int.MinValue on RimWorld 1.6 and earlier, so a
    // producer over the limit was recorded as an enormous consumer.
    [TestCase(3e9f, int.MaxValue)]
    [TestCase(float.PositiveInfinity, int.MaxValue)]
    [TestCase(-3e9f, int.MinValue)]
    [TestCase(float.NaN, 0)]
    public static void HistoryUpdateSaturatesPowerThatDoesNotFitAnInt(float output, int recorded)
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        var trader = scene.SpawnBuilding(Lamp, CellFor(scene, 0)).GetComp<CompPowerTrader>();
        trader.PowerOn = true;
        trader.PowerOutput = output;

        ManagerScene.RunToCompletion(
            new ManagerJob_Power.HistoryWorker().HistoryUpdateCoroutine(job, 0)
        );

        var chapter = job.tradingHistory._chapters.Single(c => c.ThingDefCount.thingDef == Lamp);
        Expect.AreEqual(recorded, chapter.Last(Period.Day).count);
    }

    [Test]
    public static void ProductionThatDoesNotFitAnIntCountsAsProductionOnly()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        var trader = scene.SpawnBuilding(Lamp, CellFor(scene, 0)).GetComp<CompPowerTrader>();
        trader.PowerOn = true;
        trader.PowerOutput = 3e9f;
        job.PostImport();
        var worker = new ManagerJob_Power.HistoryWorker();
        var production = new Boxed<int>(0);
        var consumption = new Boxed<int>(0);

        ManagerScene.RunToCompletion(
            worker.GetCountForHistoryChapterCoroutine(
                job,
                0,
                ManagerJobHistoryChapterDefOf.CM_HistoryProduction,
                production
            )
        );
        ManagerScene.RunToCompletion(
            worker.GetCountForHistoryChapterCoroutine(
                job,
                0,
                ManagerJobHistoryChapterDefOf.CM_HistoryConsumption,
                consumption
            )
        );

        Expect.AreEqual(int.MaxValue, production.Value);
        Expect.AreEqual(0, consumption.Value);
    }

    [Test]
    public static void CachedCountsAreComputedOnFirstAccess()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        job.PostImport();

        Expect.AreEqual(0, job.ProducerCount);
        Expect.AreEqual(0, job.ConsumerCount);
        Expect.AreEqual(0, job.BatteryCount);
    }

    // Post-import deduplication when a station is online

    private static Building PoweredStation(
        ManagerScene scene,
        string defName,
        int index,
        bool powered = true
    )
    {
        var station = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed(defName),
            CellFor(scene, 10 + index)
        );
        station.GetComp<CompPowerTrader>().PowerOn = powered;
        return station;
    }

    [Test]
    public static void PostImportKeepsTheExistingJobWhenAStationIsOnline()
    {
        using var scene = new ManagerScene();
        var existing = AddPowerJob(scene);
        _ = PoweredStation(scene, "CM_ManagerStation", 0);
        var imported = AddPowerJob(scene);

        imported.PostImport();

        Expect.AreEqual(1, scene.Manager.JobTracker.Jobs.Count());
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(existing));
        Expect.IsFalse(scene.Manager.JobTracker.HasJob(imported));
    }

    [Test]
    public static void PostImportKeepsTheFirstOnlineJobAndDropsEveryOtherDuplicate()
    {
        using var scene = new ManagerScene();
        var first = AddPowerJob(scene);
        _ = AddPowerJob(scene);
        _ = PoweredStation(scene, "CM_ManagerStation", 0);
        var imported = AddPowerJob(scene);

        imported.PostImport();

        Expect.AreEqual(1, scene.Manager.JobTracker.Jobs.Count());
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(first));
    }

    [Test]
    public static void PostImportTreatsAPoweredAIManagerAsAnOnlineStation()
    {
        using var scene = new ManagerScene();
        var existing = AddPowerJob(scene);
        _ = PoweredStation(scene, "CM_AIManager", 0);
        var imported = AddPowerJob(scene);

        imported.PostImport();

        Expect.IsTrue(scene.Manager.JobTracker.HasJob(existing));
        Expect.IsFalse(scene.Manager.JobTracker.HasJob(imported));
    }

    [Test]
    public static void PostImportReplacesExistingJobsWhenTheirStationsAreUnpowered()
    {
        using var scene = new ManagerScene();
        _ = AddPowerJob(scene);
        _ = PoweredStation(scene, "CM_ManagerStation", 0, powered: false);
        var imported = AddPowerJob(scene);

        imported.PostImport();

        Expect.AreEqual(1, scene.Manager.JobTracker.Jobs.Count());
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(imported));
    }

    [Test]
    public static void NewJobSeesAPoweredStationOnItsFirstCheck()
    {
        using var scene = new ManagerScene();
        _ = PoweredStation(scene, "CM_ManagerStation", 0);
        var job = AddPowerJob(scene);

        Expect.IsTrue(job.AnyPoweredStationOnline);
    }
}
