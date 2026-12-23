// ManagerSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools;
using DevTools.Testing;
using RimWorld.Planet;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="ManagerScene"/> gives its jobs freshly made default settings, so no scene test
/// depends on the defaults saved in the mod's config.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerSceneTests
{
    [OneTimeTearDown]
    public static void RemoveExtraMaps() => ExtraMapPool.RemoveAll();

    private static ManagerDef MiningDef => DefDatabase<ManagerDef>.GetNamed("CM_MiningManager");

    private static ManagerDefaultSettings_Mining LiveMiningDefaults =>
        ColonyManagerReduxMod.Settings.ManagerDefaultSettingsFor<ManagerDefaultSettings_Mining>(
            MiningDef
        )!;

    [Test]
    public static void SceneJobsTakeFreshDefaultsRatherThanTheSavedOnes()
    {
        var fresh = (ManagerDefaultSettings_Mining)
            ManagerDefMaker.MakeManagerDefaultSettings(MiningDef)!;
        var live = LiveMiningDefaults;
        using var restorer = new StateRestorer();
        restorer.Set(
            () => live.DefaultCheckRoofSupport,
            v => live.DefaultCheckRoofSupport = v,
            !fresh.DefaultCheckRoofSupport
        );
        restorer.Set(
            () => live.DefaultCountChunkProducts,
            v => live.DefaultCountChunkProducts = v,
            !fresh.DefaultCountChunkProducts
        );

        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");

        Expect.AreEqual(fresh.DefaultCheckRoofSupport, job.CheckRoofSupport);
        Expect.AreEqual(fresh.DefaultCountChunkProducts, job.CountChunkProducts);
    }

    [Test]
    public static void DisposingTheSceneBringsBackTheSavedDefaults()
    {
        var live = LiveMiningDefaults;

        using (new ManagerScene())
        {
            Expect.IsFalse(
                ReferenceEquals(live, LiveMiningDefaults),
                "The scene still uses the saved defaults."
            );
        }

        Expect.IsTrue(
            ReferenceEquals(live, LiveMiningDefaults),
            "The saved defaults weren't brought back."
        );
    }

    private static ManagerDef TradingDef => DefDatabase<ManagerDef>.GetNamed("CM_TradingManager");

    private static ManagerSettings_Trading LiveTradingSettings =>
        ColonyManagerReduxMod.Settings.ManagerSettingsFor<ManagerSettings_Trading>(TradingDef)!;

    // Sets every global setting that job code reads to a value a freshly made Settings doesn't
    // have, and returns the values it set.
    private static Settings SetGlobalsAwayFromFresh(StateRestorer restorer, Settings fresh)
    {
        var live = ColonyManagerReduxMod.Settings;
        var interval = Utilities.UpdateIntervalOptions.First(i =>
            i.Ticks != fresh.DefaultUpdateIntervalTicks
        );
        restorer.Set(
            () => live.DefaultUpdateIntervalTicks,
            v => live.DefaultUpdateIntervalTicks = v,
            interval.Ticks
        );
        restorer.Set(
            () => live.DefaultTarget,
            v => live.DefaultTarget = v,
            new DefaultTarget
            {
                TargetCount = fresh.DefaultTarget.TargetCount + 123,
                TargetMode = Trigger_Threshold.TargetModes.Scaled,
            }
        );
        restorer.Set(
            () => live.DefaultCountAllOnMap,
            v => live.DefaultCountAllOnMap = v,
            !fresh.DefaultCountAllOnMap
        );
        restorer.Set(
            () => live.DefaultCountInstalledBuildings,
            v => live.DefaultCountInstalledBuildings = v,
            !fresh.DefaultCountInstalledBuildings
        );
        restorer.Set(
            () => live.DefaultShouldCheckReachable,
            v => live.DefaultShouldCheckReachable = v,
            !fresh.DefaultShouldCheckReachable
        );
        restorer.Set(
            () => live.DefaultUsePathBasedDistance,
            v => live.DefaultUsePathBasedDistance = v,
            !fresh.DefaultUsePathBasedDistance
        );
        restorer.Set(
            () => live.NewJobsAreImmediatelyOutdated,
            v => live.NewJobsAreImmediatelyOutdated = v,
            !fresh.NewJobsAreImmediatelyOutdated
        );
        restorer.Set(
            () => live.NewJobsShouldBeResourceLocked,
            v => live.NewJobsShouldBeResourceLocked = v,
            !fresh.NewJobsShouldBeResourceLocked
        );
        restorer.Set(
            () => live.RecordHistoricalData,
            v => live.RecordHistoricalData = v,
            !fresh.RecordHistoricalData
        );
        restorer.Set(
            () => live.MaxDesignationsPerJob,
            v => live.MaxDesignationsPerJob = v,
            fresh.MaxDesignationsPerJob + 40
        );
        restorer.Set(
            () => live.JobTimeLimitHours,
            v => live.JobTimeLimitHours = v,
            fresh.JobTimeLimitHours + 5
        );
        restorer.Set(
            () => live.CustomUpdateIntervalTickList,
            v => live.CustomUpdateIntervalTickList = v,
            [.. fresh.CustomUpdateIntervalTickList, 7777]
        );
        restorer.Set(
            () => live.OperationsPerTick,
            v => live.OperationsPerTick = v,
            fresh.OperationsPerTick + 3
        );
        restorer.Set(
            () => live.TicksBetweenOperations,
            v => live.TicksBetweenOperations = v,
            fresh.TicksBetweenOperations + 4
        );
        restorer.Set(
            () => live.ShowAdvancedPerformanceSettings,
            v => live.ShowAdvancedPerformanceSettings = v,
            !fresh.ShowAdvancedPerformanceSettings
        );
        return live;
    }

    [Test]
    public static void SceneJobsTakeFreshGlobalDefaultsRatherThanTheSavedOnes()
    {
        var fresh = new Settings();
        using var restorer = new StateRestorer();
        _ = SetGlobalsAwayFromFresh(restorer, fresh);

        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");

        Expect.AreEqual(fresh.DefaultTarget.TargetCount, job.TriggerThreshold.TargetCount);
        Expect.AreEqual(fresh.DefaultTarget.TargetMode, job.TriggerThreshold.TargetMode);
        Expect.AreEqual(fresh.DefaultCountAllOnMap, job.TriggerThreshold.CountAllOnMap);
        Expect.AreEqual(
            fresh.DefaultCountInstalledBuildings,
            job.TriggerThreshold.CountInstalledBuildings
        );
        Expect.AreEqual(fresh.DefaultShouldCheckReachable, job.ShouldCheckReachable);
        Expect.AreEqual(fresh.DefaultUsePathBasedDistance, job.UsePathBasedDistance);
        Expect.AreEqual(fresh.DefaultUpdateInterval.Ticks, job.UpdateInterval.Ticks);

        var live = ColonyManagerReduxMod.Settings;
        Expect.AreEqual(fresh.NewJobsAreImmediatelyOutdated, live.NewJobsAreImmediatelyOutdated);
        Expect.AreEqual(fresh.NewJobsShouldBeResourceLocked, live.NewJobsShouldBeResourceLocked);
        Expect.AreEqual(fresh.RecordHistoricalData, live.RecordHistoricalData);
        Expect.AreEqual(fresh.MaxDesignationsPerJob, live.MaxDesignationsPerJob);
        Expect.AreEqual(fresh.JobTimeLimitHours, live.JobTimeLimitHours);
        Expect.IsTrue(
            fresh.CustomUpdateIntervalTickList.SequenceEqual(live.CustomUpdateIntervalTickList),
            "The scene still uses the saved custom update intervals."
        );
        Expect.AreEqual(fresh.OperationsPerTick, live.OperationsPerTick);
        Expect.AreEqual(fresh.TicksBetweenOperations, live.TicksBetweenOperations);
        Expect.AreEqual(
            fresh.ShowAdvancedPerformanceSettings,
            live.ShowAdvancedPerformanceSettings
        );
    }

    [Test]
    public static void DisposingTheSceneBringsBackTheSavedGlobalDefaults()
    {
        var fresh = new Settings();
        using var restorer = new StateRestorer();
        var live = SetGlobalsAwayFromFresh(restorer, fresh);
        var updateIntervalTicks = live.DefaultUpdateIntervalTicks;
        var defaultTarget = live.DefaultTarget;
        var countAllOnMap = live.DefaultCountAllOnMap;
        var countInstalledBuildings = live.DefaultCountInstalledBuildings;
        var shouldCheckReachable = live.DefaultShouldCheckReachable;
        var usePathBasedDistance = live.DefaultUsePathBasedDistance;
        var newJobsAreImmediatelyOutdated = live.NewJobsAreImmediatelyOutdated;
        var newJobsShouldBeResourceLocked = live.NewJobsShouldBeResourceLocked;
        var recordHistoricalData = live.RecordHistoricalData;
        var maxDesignationsPerJob = live.MaxDesignationsPerJob;
        var jobTimeLimitHours = live.JobTimeLimitHours;
        var customUpdateIntervalTickList = live.CustomUpdateIntervalTickList;
        var operationsPerTick = live.OperationsPerTick;
        var ticksBetweenOperations = live.TicksBetweenOperations;
        var showAdvancedPerformanceSettings = live.ShowAdvancedPerformanceSettings;

        using (new ManagerScene()) { }

        Expect.AreEqual(updateIntervalTicks, live.DefaultUpdateIntervalTicks);
        Expect.IsTrue(
            ReferenceEquals(defaultTarget, live.DefaultTarget),
            "The saved default target wasn't brought back."
        );
        Expect.AreEqual(countAllOnMap, live.DefaultCountAllOnMap);
        Expect.AreEqual(countInstalledBuildings, live.DefaultCountInstalledBuildings);
        Expect.AreEqual(shouldCheckReachable, live.DefaultShouldCheckReachable);
        Expect.AreEqual(usePathBasedDistance, live.DefaultUsePathBasedDistance);
        Expect.AreEqual(newJobsAreImmediatelyOutdated, live.NewJobsAreImmediatelyOutdated);
        Expect.AreEqual(newJobsShouldBeResourceLocked, live.NewJobsShouldBeResourceLocked);
        Expect.AreEqual(recordHistoricalData, live.RecordHistoricalData);
        Expect.AreEqual(maxDesignationsPerJob, live.MaxDesignationsPerJob);
        Expect.AreEqual(jobTimeLimitHours, live.JobTimeLimitHours);
        Expect.IsTrue(
            ReferenceEquals(customUpdateIntervalTickList, live.CustomUpdateIntervalTickList),
            "The saved custom update intervals weren't brought back."
        );
        Expect.AreEqual(operationsPerTick, live.OperationsPerTick);
        Expect.AreEqual(ticksBetweenOperations, live.TicksBetweenOperations);
        Expect.AreEqual(showAdvancedPerformanceSettings, live.ShowAdvancedPerformanceSettings);
    }

    [Test]
    public static void SceneJobsUseFreshManagerSettingsRatherThanTheSavedOnes()
    {
        var fresh = (ManagerSettings_Trading)ManagerDefMaker.MakeManagerSettings(TradingDef)!;
        var live = LiveTradingSettings;
        using var restorer = new StateRestorer();
        restorer.Set(
            () => live.RefusedCommsRetryHours,
            v => live.RefusedCommsRetryHours = v,
            fresh.RefusedCommsRetryHours + 5
        );

        using (var scene = new ManagerScene())
        {
            var job = scene.AddJob<ManagerJob_Trading>("CM_TradingManager");

            Expect.AreEqual(
                fresh.RefusedCommsRetryHours,
                job.ManagerSettings.RefusedCommsRetryHours
            );
        }

        Expect.IsTrue(
            ReferenceEquals(live, LiveTradingSettings),
            "The saved manager settings weren't brought back."
        );
    }

    [Test]
    public static void SceneEnablesEveryManagerRatherThanTheSavedDisabledOnes()
    {
        var disabled = ColonyManagerReduxMod.Settings.DisabledManagers;
        HashSet<ManagerDef> saved = [.. disabled];
        try
        {
            _ = disabled.Add(TradingDef);

            using (new ManagerScene())
            {
                Expect.IsEmpty(disabled);
            }

            Expect.IsTrue(
                disabled.SetEquals([.. saved, TradingDef]),
                "The saved disabled managers weren't brought back."
            );
        }
        finally
        {
            disabled.Clear();
            disabled.UnionWith(saved);
        }
    }

    [Test]
    public static void SceneStartsWithNothingLearnedAndTheLearningHelperOff()
    {
        var lesson = ManagerConceptDefOf.CMR_JobSetup;
        var readout = Find.Tutor.learningReadout;
        using var restorer = new StateRestorer();
        restorer.Set(
            () => PlayerKnowledgeDatabase.data,
            v => PlayerKnowledgeDatabase.data = v,
            new PlayerKnowledgeDatabase.ConceptKnowledge()
        );
        restorer.Set(
            () => Prefs.data.adaptiveTrainingEnabled,
            v => Prefs.data.adaptiveTrainingEnabled = v,
            true
        );
        restorer.Set(() => readout.activeConcepts, v => readout.activeConcepts = v, [lesson]);
        PlayerKnowledgeDatabase.SetKnowledge(lesson, 0.5f);

        using (new ManagerScene())
        {
            Expect.AreEqual(0f, PlayerKnowledgeDatabase.GetKnowledge(lesson));
            Expect.IsFalse(Prefs.AdaptiveTrainingEnabled);
            Expect.IsEmpty(readout.activeConcepts);

            PlayerKnowledgeDatabase.KnowledgeDemonstrated(lesson, KnowledgeAmount.Total);
        }

        Expect.AreEqual(0.5f, PlayerKnowledgeDatabase.GetKnowledge(lesson));
        Expect.IsTrue(Prefs.AdaptiveTrainingEnabled);
        Expect.IsTrue(
            readout.activeConcepts.SequenceEqual([lesson]),
            "The lessons that were showing weren't brought back."
        );
    }

    [Test]
    public static void SceneFindsPathsThroughADoorwayWhereAnEarlierSceneOfTheSameTickHadADoor()
    {
        IntVec3 roomA,
            roomB;
        using (var earlier = new ManagerScene())
        {
            (roomA, roomB) = PathFinderExtensionsSceneTests.BuildTwoRoomsJoinedByADoor(earlier);
            var blocked = earlier.Map.pathFinder.FindPathCmr(
                roomA,
                roomB,
                TraverseParms.For(TraverseMode.NoPassClosedDoors, Danger.Some)
            );
            Expect.IsFalse(blocked.Found, "Precondition: the door blocks the path.");
            blocked.ReleaseToPool();
        }

        using var scene = new ManagerScene();
        _ = PathFinderExtensionsSceneTests.BuildTwoRoomsJoinedByADoor(scene, withDoor: false);
        var path = scene.Map.pathFinder.FindPathCmr(
            roomA,
            roomB,
            TraverseParms.For(TraverseMode.NoPassClosedDoors, Danger.Some)
        );
        Expect.IsTrue(path.Found, "The earlier scene's door should no longer block the doorway.");
        path.ReleaseToPool();
    }

    [Test]
    public static void ExtraMapIsGeneratedWithoutWildAnimals()
    {
        var genSteps = MapGeneratorDefOf.Encounter.genSteps;
        var genStepsBefore = genSteps.ToList();

        using var scene = new ManagerScene();
        var map = scene.AddExtraMap();

        Expect.IsFalse(
            map.mapPawns.AllPawnsSpawned.Any(p => p.RaceProps.Animal),
            "The extra map spawned wild animals."
        );
        Expect.IsTrue(
            ReferenceEquals(genSteps, MapGeneratorDefOf.Encounter.genSteps)
                && genSteps.SequenceEqual(genStepsBefore),
            "The Encounter map generator's gen steps weren't brought back."
        );
    }

    [Test]
    public static void ExtraMapIsReusedByALaterScene()
    {
        Map first;
        using (var scene = new ManagerScene())
        {
            first = scene.AddExtraMap();
        }

        using var laterScene = new ManagerScene();
        Expect.ReferencesAreEqual(first, laterScene.AddExtraMap(), "The later scene's extra map");
    }

    [Test]
    public static void ExtraMapsInUseAtOnceAreDifferentMaps()
    {
        using var scene = new ManagerScene();
        var first = scene.AddExtraMap("CMRTest first");
        var second = scene.AddExtraMap("CMRTest second");

        Expect.IsFalse(ReferenceEquals(first, second), "Both extra maps are the same map.");
    }

    [Test]
    public static void ReusedExtraMapIsASettlementWithTheNewNameOrACamp()
    {
        using (var scene = new ManagerScene())
        {
            _ = scene.AddExtraMap("CMRTest old name");
        }

        using (var settlementScene = new ManagerScene())
        {
            var map = settlementScene.AddExtraMap("CMRTest new name");
            Expect.IsTrue(map.IsPlayerHome, "The settlement map is a player home.");
            Expect.AreEqual("CMRTest new name", (map.Parent as Settlement)?.Name, "Settlement");
        }

        using var campScene = new ManagerScene();
        var camp = campScene.AddExtraMap();
        Expect.IsTrue(camp.Parent is Camp, $"The map's parent is a camp; it is {camp.Parent}.");
        Expect.IsFalse(camp.IsPlayerHome, "The camp map is a player home.");
    }

    [Test]
    public static void ExtraMapNoSceneUsesIsNoHomeAndKeepsNoWorldObjectOfItsTest()
    {
        Map map;
        MapParent parent;
        using (var scene = new ManagerScene())
        {
            map = scene.AddExtraMap("CMRTest settlement");
            parent = map.Parent;
        }

        Expect.IsFalse(map.IsPlayerHome, "The free extra map is a player home.");
        Expect.IsFalse(
            Find.WorldObjects.Contains(parent),
            "The settlement the test made is still in the world."
        );
        Expect.AreEqual(
            1,
            Find.WorldObjects.AllWorldObjects.Count(o => o.Tile == map.Tile),
            "World objects on the free map's tile"
        );
    }

    [Test]
    public static void ThingsSpawnedOnAnExtraMapAreDestroyedOnDispose()
    {
        Thing steel;
        using (var scene = new ManagerScene())
        {
            var map = scene.AddExtraMap();
            steel = GenSpawn.Spawn(ThingDefOf.Steel, map.Center, map);
        }

        Expect.IsTrue(steel.Destroyed, "The steel spawned on the extra map is still there.");
    }

    [Test]
    public static void RemovingExtraMapsRemovesThemAndTheirWorldObjects()
    {
        Map map;
        using (var scene = new ManagerScene())
        {
            map = scene.AddExtraMap();
        }
        var parent = map.Parent;

        ExtraMapPool.RemoveAll();

        Expect.IsFalse(Find.Maps.Contains(map), "The extra map is still in the game.");
        Expect.IsFalse(Find.WorldObjects.Contains(parent), "Its camp is still in the world.");
    }

    /// <summary>
    /// A relation to a pawn the game doesn't hold can't be resolved when a save is loaded, which
    /// logs an error.
    /// </summary>
    [Test]
    public static void GeneratingAPawnLeavesNoRelationsToPawnsTheGameDoesNotHold()
    {
        const int Rejections = 300;
        using var scene = new ManagerScene();
        scene.UseOwnRand();
        var rejected = new HashSet<Pawn>();

        var colonist = scene.SpawnColonist(accept: p =>
            rejected.Count >= Rejections || !rejected.Add(p)
        );

        var held = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.ToHashSet();
        var toRejected = held.Where(p => p.relations != null)
            .SelectMany(p => p.relations.DirectRelations.Select(r => (Pawn: p, Relation: r)))
            .Where(x => rejected.Contains(x.Relation.otherPawn))
            .Select(x => $"{x.Pawn} -> {x.Relation.def.defName} {x.Relation.otherPawn}")
            .ToList();
        Expect.IsEmpty(
            toRejected,
            $"Relations to rejected pawns: {string.Join(", ", toRejected.Take(10))}"
        );
        var toMissing = colonist
            .relations.DirectRelations.Where(r => !held.Contains(r.otherPawn))
            .Select(r => $"{r.def.defName} {r.otherPawn}")
            .ToList();
        Expect.IsEmpty(
            toMissing,
            $"The colonist's relations to missing pawns: {string.Join(", ", toMissing)}"
        );
    }

    [Test]
    public static void SceneSeedsItsRandFromTheRunSeedTheTestAndItsPlaceInTheTest()
    {
        var runSeed = RandBlockPersistent.CurrentSeed;
        var testName = Test.Current.TestCase.FullName;

        ulong first;
        using (new ManagerScene())
        {
            first = Rand.StateCompressed;
        }
        ulong second;
        using (new ManagerScene())
        {
            second = Rand.StateCompressed;
        }

        Expect.AreEqual(TestScene.OwnRandSeed(runSeed, testName, 0), first);
        Expect.AreEqual(TestScene.OwnRandSeed(runSeed, testName, 1), second);
    }

    [Test]
    public static void OwnRandSeedDiffersByRunSeedTestAndPlaceInTheTest()
    {
        var seed = TestScene.OwnRandSeed(1, "A.Test", 0);

        Expect.AreEqual(seed, TestScene.OwnRandSeed(1, "A.Test", 0));
        Expect.AreNotEqual(seed, TestScene.OwnRandSeed(2, "A.Test", 0));
        Expect.AreNotEqual(seed, TestScene.OwnRandSeed(1, "A.Other", 0));
        Expect.AreNotEqual(seed, TestScene.OwnRandSeed(1, "A.Test", 1));
    }

    [Test]
    public static void DisposingTheSceneBringsBackTheRandStateAfterTheTestSeedsItAgain()
    {
        var before = Rand.StateCompressed;

        using (var scene = new ManagerScene())
        {
            scene.UseOwnRand(12345);
            _ = Rand.Value;
        }

        Expect.AreEqual(before, Rand.StateCompressed);
    }
}
