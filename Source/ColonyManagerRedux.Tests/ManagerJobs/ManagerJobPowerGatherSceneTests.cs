// ManagerJobPowerGatherSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The Power job's gather outcomes, history chapters, refresh re-entrancy guards and scribing, on
/// real powered buildings.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobPowerGatherSceneTests
{
    private static readonly ThingDef Lamp = DefDatabase<ThingDef>.GetNamed("StandingLamp");
    private static readonly ThingDef Battery = DefDatabase<ThingDef>.GetNamed("Battery");
    private static readonly ThingDef Solar = DefDatabase<ThingDef>.GetNamed("SolarGenerator");

    private static ManagerJob_Power AddPowerJob(ManagerScene scene) =>
        scene.AddJob<ManagerJob_Power>("CM_PowerManager");

    private static IntVec3 CellFor(ManagerScene scene, int index) =>
        scene.Cells(1, 1, offsetX: -12, offsetZ: index * 3).First();

    private static Building Powered(
        ManagerScene scene,
        ThingDef def,
        int index,
        float? output = null,
        bool powerOn = true
    )
    {
        var building = scene.SpawnBuilding(def, CellFor(scene, index));
        var trader = building.GetComp<CompPowerTrader>();
        if (trader == null)
        {
            return building;
        }
        trader.PowerOn = powerOn;
        if (output != null)
        {
            trader.PowerOutput = output.Value;
        }
        return building;
    }

    private static void SetSettings(
        ManagerScene scene,
        bool recordHistoricalData,
        int? operationsPerTick = null
    )
    {
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(
            () => settings.RecordHistoricalData,
            v => settings.RecordHistoricalData = v,
            recordHistoricalData
        );
        if (operationsPerTick is { } operations)
        {
            scene.Set(
                () => settings.OperationsPerTick,
                v => settings.OperationsPerTick = v,
                operations
            );
        }
    }

    private static void Drain(Coroutine coroutine)
    {
        foreach (var _ in coroutine) { }
    }

    // Gather outcomes

    [Test]
    public static void SubLabelIsTheTranslatedCountsOfProducersConsumersAndBatteries()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true);
        var job = AddPowerJob(scene);
        _ = Powered(scene, DefDatabase<ThingDef>.GetNamed("CM_ManagerStation"), 0);
        _ = Powered(scene, Lamp, 1);
        _ = Powered(scene, Solar, 2, output: 100f);
        _ = Powered(scene, Battery, 3);
        scene.RunJob(job);
        var tab = scene.Manager.Tabs.OfType<ManagerTab_Power>().Single();

        var subLabel = tab.GetSubLabel(job);

        Expect.IsTrue("ColonyManagerRedux.Energy.SubLabel".CanTranslate(), "Sub-label key exists");
        Expect.AreEqual(
            "ColonyManagerRedux.Energy.SubLabel"
                .Translate(job.ProducerCount, job.ConsumerCount, job.BatteryCount)
                .Resolve(),
            subLabel
        );
    }

    [Test]
    public static void GatherWithNoStationOnlineLeavesTheJobUntouched()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true);
        var job = AddPowerJob(scene);
        job._jobState = ManagerJobState.Completed;
        var lamp = Powered(scene, Lamp, 0);

        scene.RunJob(job);

        Expect.AreEqual(ManagerJobState.Completed, job.JobState);
        Expect.IsFalse(job._traderBuildings.Contains(lamp));
    }

    [Test]
    public static void GatherWithRecordingDisabledCompletesTheJobWithoutRefreshing()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, false);
        var job = AddPowerJob(scene);
        _ = Powered(scene, DefDatabase<ThingDef>.GetNamed("CM_ManagerStation"), 0);
        var lamp = Powered(scene, Lamp, 1);

        scene.RunJob(job);

        Expect.AreEqual(ManagerJobState.Completed, job.JobState);
        Expect.IsFalse(job._traderBuildings.Contains(lamp));
    }

    [Test]
    public static void GatherWithStationAndRecordingActivatesTheJobAndRefreshesTheLists()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true);
        var job = AddPowerJob(scene);
        job._jobState = ManagerJobState.Completed;
        _ = Powered(scene, DefDatabase<ThingDef>.GetNamed("CM_ManagerStation"), 0);
        var lamp = Powered(scene, Lamp, 1);
        var battery = Powered(scene, Battery, 2);

        scene.RunJob(job);

        Expect.AreEqual(ManagerJobState.Active, job.JobState);
        Expect.IsTrue(job._traderBuildings.Contains(lamp));
        Expect.IsTrue(job._batteryBuildings.Contains(battery));
        var lampIndex = ManagerJob_Power.TraderDefs.IndexOf(Lamp);
        Expect.AreEqual(1, job._traders[lampIndex].Count);
        var batteryIndex = ManagerJob_Power.BatteryDefs.IndexOf(Battery);
        Expect.AreEqual(1, job._batteries[batteryIndex].Count);
    }

    // History chapters

    private static (ManagerJob_Power job, ManagerJob_Power.HistoryWorker worker) HistoryScene(
        ManagerScene scene
    )
    {
        var job = AddPowerJob(scene);
        _ = Powered(scene, Solar, 0, output: 1700f);
        _ = Powered(scene, Lamp, 1, output: -50f);
        _ = Powered(scene, Lamp, 2, output: -50f);
        _ = Powered(scene, Lamp, 3, output: -500f, powerOn: false);
        var battery = Powered(scene, Battery, 4);
        battery.GetComp<CompPowerBattery>().SetStoredEnergyPct(0.5f);
        ManagerScene.RunToCompletion(job.RefreshBuildingLists());
        ManagerScene.RunToCompletion(job.RefreshCompLists());
        return (job, new ManagerJob_Power.HistoryWorker());
    }

    private static int Count(
        ManagerJob_Power.HistoryWorker worker,
        ManagerJob_Power job,
        ManagerJobHistoryChapterDef chapter
    )
    {
        var box = new Boxed<int> { Value = -1 };
        Drain(worker.GetCountForHistoryChapterCoroutine(job, 0, chapter, box));
        return box.Value;
    }

    [Test]
    public static void ProductionChapterSumsPositiveNetOutputOfPoweredBuildings()
    {
        using var scene = new ManagerScene();
        var (job, worker) = HistoryScene(scene);

        Expect.AreEqual(
            1700,
            Count(worker, job, ManagerJobHistoryChapterDefOf.CM_HistoryProduction)
        );
    }

    [Test]
    public static void ConsumptionChapterIsTheAbsoluteNetOutputOfPoweredBuildings()
    {
        using var scene = new ManagerScene();
        var (job, worker) = HistoryScene(scene);

        // The unpowered lamp draws nothing.
        Expect.AreEqual(
            100,
            Count(worker, job, ManagerJobHistoryChapterDefOf.CM_HistoryConsumption)
        );
    }

    [Test]
    public static void BatteriesChapterIsTheStoredEnergy()
    {
        using var scene = new ManagerScene();
        var (job, worker) = HistoryScene(scene);
        var capacity = Battery.GetCompProperties<CompProperties_Battery>().storedEnergyMax;

        Expect.AreEqual(
            (int)(capacity * 0.5f),
            Count(worker, job, ManagerJobHistoryChapterDefOf.CM_HistoryBatteries)
        );
    }

    [Test]
    public static void UnknownCountChapterThrows()
    {
        using var scene = new ManagerScene();
        var (job, worker) = HistoryScene(scene);

        _ = Expect.Throws<ArgumentException>(() =>
            Count(worker, job, ManagerJobHistoryChapterDefOf.CM_HistoryStock)
        );
    }

    [Test]
    public static void MaxIsTheSummedBatteryCapacityForBatteriesAndZeroOtherwise()
    {
        using var scene = new ManagerScene();
        var (job, worker) = HistoryScene(scene);
        var capacity = (int)Battery.GetCompProperties<CompProperties_Battery>().storedEnergyMax;

        var batteries = new Boxed<int> { Value = -1 };
        Drain(
            worker.GetMaxForHistoryChapterCoroutine(
                job,
                0,
                ManagerJobHistoryChapterDefOf.CM_HistoryBatteries,
                batteries
            )
        );
        var production = new Boxed<int> { Value = -1 };
        Drain(
            worker.GetMaxForHistoryChapterCoroutine(
                job,
                0,
                ManagerJobHistoryChapterDefOf.CM_HistoryProduction,
                production
            )
        );

        Expect.AreEqual(capacity, batteries.Value);
        Expect.AreEqual(0, production.Value);
    }

    [Test]
    public static void TargetIsAlwaysZero()
    {
        using var scene = new ManagerScene();
        var (job, worker) = HistoryScene(scene);

        var target = new Boxed<int> { Value = -1 };
        Drain(
            worker.GetTargetForHistoryChapterCoroutine(
                job,
                0,
                ManagerJobHistoryChapterDefOf.CM_HistoryBatteries,
                target
            )
        );

        Expect.AreEqual(0, target.Value);
    }

    [Test]
    public static void CompRefreshSortsEachBuildingsCompIntoTheListOfItsOwnDef()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true, 1);
        var job = AddPowerJob(scene);
        var lamp1 = Powered(scene, Lamp, 0);
        var solar = Powered(scene, Solar, 1, output: 100f);
        var lamp2 = Powered(scene, Lamp, 2);
        var battery1 = Powered(scene, Battery, 3);
        var battery2 = Powered(scene, Battery, 4);
        ManagerScene.RunToCompletion(job.RefreshBuildingLists());

        ManagerScene.RunToCompletion(job.RefreshCompLists());

        var lampIndex = ManagerJob_Power.TraderDefs.IndexOf(Lamp);
        var solarIndex = ManagerJob_Power.TraderDefs.IndexOf(Solar);
        var batteryIndex = ManagerJob_Power.BatteryDefs.IndexOf(Battery);
        Expect.AreEqual(ManagerJob_Power.TraderDefs.Count, job._traders.Count);
        Expect.AreEqual(ManagerJob_Power.BatteryDefs.Count, job._batteries.Count);
        Expect.IsTrue(
            job._traders[lampIndex]
                .SequenceEqual([
                    lamp1.GetComp<CompPowerTrader>(),
                    lamp2.GetComp<CompPowerTrader>(),
                ]),
            "The lamp list does not hold exactly both lamps' comps, in order."
        );
        Expect.IsTrue(
            job._traders[solarIndex].SequenceEqual([solar.GetComp<CompPowerTrader>()]),
            "The solar list does not hold exactly the solar generator's comp."
        );
        Expect.IsTrue(
            job._batteries[batteryIndex]
                .SequenceEqual([
                    battery1.GetComp<CompPowerBattery>(),
                    battery2.GetComp<CompPowerBattery>(),
                ]),
            "The battery list does not hold exactly both batteries' comps, in order."
        );
        Expect.AreEqual(3, job._traders.Sum(list => list.Count));
        Expect.AreEqual(2, job._batteries.Sum(list => list.Count));
    }

    // Refresh guards

    [Test]
    public static void SecondBuildingRefreshWaitsForTheFirstAndDoesNotDuplicateBuildings()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true, 1);
        var job = AddPowerJob(scene);
        _ = Powered(scene, Lamp, 0);

        using var first = job.RefreshBuildingLists().GetEnumerator();
        Expect.IsTrue(first.MoveNext(), "The first refresh finished without yielding.");
        Expect.IsTrue(job._isRefreshingBuildingLists);

        using var second = job.RefreshBuildingLists().GetEnumerator();
        Expect.IsTrue(second.MoveNext());
        var wait = second.Current;
        Expect.IsFalse(wait.ShouldResume(), "The second refresh did not wait.");

        while (first.MoveNext()) { }

        Expect.IsFalse(job._isRefreshingBuildingLists);
        Expect.IsTrue(wait.ShouldResume());
        Expect.IsFalse(second.MoveNext());
        Expect.AreEqual(1, job._traderBuildings.Count);
    }

    [Test]
    public static void DisposingAnUnfinishedBuildingRefreshClearsItsGuard()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true, 1);
        var job = AddPowerJob(scene);

        var refresh = job.RefreshBuildingLists().GetEnumerator();
        Expect.IsTrue(refresh.MoveNext(), "The refresh finished without yielding.");
        Expect.IsTrue(job._isRefreshingBuildingLists);

        refresh.Dispose();

        Expect.IsFalse(job._isRefreshingBuildingLists);
    }

    [Test]
    public static void DisposingAnUnfinishedCompRefreshClearsItsGuard()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true, 1);
        var job = AddPowerJob(scene);
        _ = Powered(scene, Lamp, 0);
        _ = Powered(scene, Lamp, 1);
        _ = Powered(scene, Lamp, 2);
        ManagerScene.RunToCompletion(job.RefreshBuildingLists());

        var refresh = job.RefreshCompLists().GetEnumerator();
        Expect.IsTrue(refresh.MoveNext(), "The refresh finished without yielding.");
        Expect.IsTrue(job._isRefreshingCompLists);

        refresh.Dispose();

        Expect.IsFalse(job._isRefreshingCompLists);
    }

    // Snapshots: a save or the sub-label can read the lists while a refresh is suspended.

    [Test]
    public static void UnfinishedBuildingRefreshLeavesThePreviousBuildingListsInPlace()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true, 1);
        var job = AddPowerJob(scene);
        var lamp = Powered(scene, Lamp, 0);
        var battery = Powered(scene, Battery, 1);
        ManagerScene.RunToCompletion(job.RefreshBuildingLists());

        var refresh = job.RefreshBuildingLists().GetEnumerator();
        Expect.IsTrue(refresh.MoveNext(), "The refresh finished without yielding.");

        Expect.IsTrue(
            job._traderBuildings.SequenceEqual([lamp]),
            "The trader buildings changed while the refresh was suspended."
        );
        Expect.IsTrue(
            job._batteryBuildings.SequenceEqual([battery]),
            "The battery buildings changed while the refresh was suspended."
        );

        refresh.Dispose();

        Expect.IsTrue(
            job._traderBuildings.SequenceEqual([lamp]),
            "The trader buildings changed after the refresh was abandoned."
        );
        Expect.IsTrue(
            job._batteryBuildings.SequenceEqual([battery]),
            "The battery buildings changed after the refresh was abandoned."
        );
    }

    [Test]
    public static void UnfinishedCompRefreshLeavesThePreviousCompListsInPlace()
    {
        using var scene = new ManagerScene();
        SetSettings(scene, true, 1);
        var job = AddPowerJob(scene);
        _ = Powered(scene, Lamp, 0);
        _ = Powered(scene, Lamp, 1);
        _ = Powered(scene, Lamp, 2);
        _ = Powered(scene, Battery, 3);
        ManagerScene.RunToCompletion(job.RefreshBuildingLists());
        ManagerScene.RunToCompletion(job.RefreshCompLists());
        var lampIndex = ManagerJob_Power.TraderDefs.IndexOf(Lamp);
        var batteryIndex = ManagerJob_Power.BatteryDefs.IndexOf(Battery);

        var refresh = job.RefreshCompLists().GetEnumerator();
        Expect.IsTrue(refresh.MoveNext(), "The refresh finished without yielding.");

        Expect.AreEqual(3, job._traders[lampIndex].Count, "Lamps while suspended");
        Expect.AreEqual(1, job._batteries[batteryIndex].Count, "Batteries while suspended");

        refresh.Dispose();

        Expect.AreEqual(3, job._traders[lampIndex].Count, "Lamps after abandoning");
        Expect.AreEqual(1, job._batteries[batteryIndex].Count, "Batteries after abandoning");
    }

    [Test]
    public static void InventoryLogIsOnlyAddedWhenTheBuildingCountsChanged()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        _ = Powered(scene, Lamp, 0);
        var log = new ManagerLog(job);

        ManagerScene.RunToCompletion(job.RefreshBuildingLists(log));
        var afterFirst = log.Details.Count();
        ManagerScene.RunToCompletion(job.RefreshBuildingLists(log));
        var afterSecond = log.Details.Count();

        Expect.AreEqual(1, afterFirst);
        Expect.AreEqual(1, afterSecond);
    }

    // ExposeData

    private sealed class PowerHarness(Manager manager, List<Thing> things, List<ManagerJob>? jobs)
        : IExposable
    {
        public ScribeRoundTrip.JobListHarness Inner = new(manager, jobs);

        public void ExposeData()
        {
            // The buildings are saved with the map in a real save; make them resolvable as the
            // same live instances here.
            foreach (var thing in things)
            {
                if (Scribe.mode == LoadSaveMode.Saving)
                {
                    Scribe.saver.loadIDsErrorsChecker.RegisterDeepSaved(thing, "thing");
                }
                else if (Scribe.mode == LoadSaveMode.LoadingVars)
                {
                    Scribe.loader.crossRefs.loadedObjectDirectory.RegisterLoaded(thing);
                }
            }
            new ScribeRoundTrip.ManagerHarness(manager, Inner).ExposeData();
        }
    }

    private static string Save(ManagerScene scene, ManagerJob_Power job, List<Thing> things) =>
        ScribeRoundTrip.Save(new PowerHarness(scene.Manager, things, [job]));

    private static ManagerJob_Power Load(ManagerScene scene, string xml, List<Thing> things)
    {
        var loaded = new PowerHarness(scene.Manager, things, null);
        ScribeRoundTrip.Load(xml, loaded);
        return (ManagerJob_Power)loaded.Inner.Jobs.Single();
    }

    [Test]
    public static void SameMapRoundTripRestoresTheBuildingReferencesAndRefreshesTheCompLists()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        var lamp = Powered(scene, Lamp, 0);
        var battery = Powered(scene, Battery, 1);
        job.PostImport();
        List<Thing> things = [lamp, battery];

        var loaded = Load(scene, Save(scene, job, things), things);

        Expect.IsTrue(loaded._traderBuildings.Contains(lamp));
        Expect.IsTrue(loaded._batteryBuildings.Contains(battery));
        var lampIndex = ManagerJob_Power.TraderDefs.IndexOf(Lamp);
        Expect.AreEqual(1, loaded._traders[lampIndex].Count);
    }

    [Test]
    public static void BuildingReferencesAreNotWrittenWhenTheDataIsNotFromTheSameMap()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        var lamp = Powered(scene, Lamp, 0);
        job.PostImport();
        scene.Manager.ScribeSameMapData = false;
        try
        {
            var xml = Save(scene, job, [lamp]);

            Expect.IsFalse(xml.Contains("<traders", StringComparison.Ordinal));
            Expect.IsFalse(xml.Contains("<batteries", StringComparison.Ordinal));
            var loaded = Load(scene, xml, [lamp]);
            Expect.AreEqual(0, loaded._traderBuildings.Count);
        }
        finally
        {
            scene.Manager.ScribeSameMapData = true;
        }
    }

    [Test]
    public static void FinalizeInitRebuildsTheListsFromTheMapWhenTheSaveHeldEmptyLists()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        var lamp = Powered(scene, Lamp, 0);
        var battery = Powered(scene, Battery, 1);
        // A save made with empty lists although the map has the buildings.
        var loaded = Load(scene, Save(scene, job, [lamp, battery]), [lamp, battery]);
        Expect.AreEqual(0, loaded._traderBuildings.Count, "The saved lists were not empty.");

        loaded.FinalizeInitInt();

        Expect.IsTrue(loaded._traderBuildings.SequenceEqual([lamp]));
        Expect.IsTrue(loaded._batteryBuildings.SequenceEqual([battery]));
        var lampIndex = ManagerJob_Power.TraderDefs.IndexOf(Lamp);
        Expect.AreEqual(1, loaded._traders[lampIndex].Count);
        var batteryIndex = ManagerJob_Power.BatteryDefs.IndexOf(Battery);
        Expect.AreEqual(1, loaded._batteries[batteryIndex].Count);
    }

    [Test]
    public static void LoadingASaveWithoutTheBuildingListsDoesNotThrow()
    {
        using var scene = new ManagerScene();
        var job = AddPowerJob(scene);
        var lamp = Powered(scene, Lamp, 0);
        job.PostImport();
        var xml = Regex.Replace(
            Save(scene, job, [lamp]),
            "<(traders|batteries)\\s*/>|<(traders|batteries)>.*?</\\2>",
            "",
            RegexOptions.Singleline
        );

        var loaded = Load(scene, xml, [lamp]);

        Expect.IsNotNull(loaded);
    }
}
