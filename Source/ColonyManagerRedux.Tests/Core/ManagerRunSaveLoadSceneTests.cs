// ManagerRunSaveLoadSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// A manager's work on a Forestry job through real saves and loads of the whole game. The fixture
/// generates a world of its own, which DevTools replaces with the shared one for the fixtures after
/// it.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerRunSaveLoadSceneTests : IWorldGeneration
{
    private const string SaveName = "ColonyManagerRedux_ManagerRunSaveLoadSceneTests";
    private const int MaxTicks = 5000;
    private const int TreeCount = 6;

    private static readonly ThingDef Oak = DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");
    private static readonly ThingDef Poplar = DefDatabase<ThingDef>.GetNamed("Plant_TreePoplar");

    WorldGenerationSettings IWorldGeneration.WorldGenerationSettings => new();

    private static JobTracker Tracker => Manager.For(Find.CurrentMap).JobTracker;

    private static ManagerJob_Forestry Job => Tracker.JobsOfType<ManagerJob_Forestry>().Single();

    [Test]
    public static IEnumerator ForestryWorkIsFinishedAfterLoadingWithoutGatheringAgain()
    {
        using var restorer = new StateRestorer();
        ManagerScene.PinSettings(restorer);
        restorer.Set(
            () => DebugSettings.enableStoryteller,
            v => DebugSettings.enableStoryteller = v,
            false
        );
        restorer.Set(() => Prefs.PauseOnLoad, v => Prefs.PauseOnLoad = v, true);
        // One designation at a time, with time to save in between.
        var settings = ColonyManagerReduxMod.Settings;
        restorer.Set(() => settings.OperationsPerTick, v => settings.OperationsPerTick = v, 1);
        restorer.Set(
            () => settings.TicksBetweenOperations,
            v => settings.TicksBetweenOperations = v,
            5
        );
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        try
        {
            var disallowedID = SetUp();

            // Gathered, but nothing executed yet.
            var run = Tracker.ContinueOrStartRun(mayExecute: false)!;
            yield return TestScene.TickUntil(
                () => run.HasGathered,
                MaxTicks,
                () => "the run has gathered"
            );
            Expect.IsNotNull(HarvestDesignation(disallowedID), "Not executed yet.");
            Expect.AreEqual(TreeCount, PlannedTrees(run).Count, "Planned trees");
            var loaded = new Boxed<bool>(false);
            yield return SaveAndLoad(loaded);
            if (!loaded.Value)
            {
                yield break;
            }

            var ticksWorked = ExpectPausedRun(isExecuting: false);
            var planned = PlannedTrees(Tracker.Run!);
            Expect.AreEqual(TreeCount, planned.Count, "Planned trees after loading");
            Expect.IsNotNull(HarvestDesignation(disallowedID), "Loading executes nothing.");

            // In the middle of executing.
            run = Tracker.ContinueOrStartRun(mayExecute: true)!;
            yield return TestScene.TickUntil(
                () => DesignatedCount(planned) >= 2,
                MaxTicks,
                () => "the run has designated some trees"
            );
            Expect.IsTrue(run.TicksWorked > ticksWorked);
            Expect.IsNull(
                HarvestDesignation(disallowedID),
                "The designation on a tree that isn't allowed was found again and removed."
            );
            Expect.IsTrue(DesignatedCount(planned) < TreeCount, "Not all trees are designated.");
            loaded.Value = false;
            yield return SaveAndLoad(loaded);
            if (!loaded.Value)
            {
                yield break;
            }

            _ = ExpectPausedRun(isExecuting: true);
            run = Tracker.ContinueOrStartRun(mayExecute: false)!;
            yield return TestScene.TickUntil(
                () => run.IsCompleted,
                MaxTicks,
                () => "the run has finished"
            );

            ExpectFinished(planned);
        }
        finally
        {
            File.Delete(GenFilePaths.FilePathForSavedGame(SaveName));
        }
    }

    // Returns the ID of a tree with a designation of the job's that isn't allowed.
    private static int SetUp()
    {
        var map = Find.CurrentMap;
        foreach (var plant in map.listerThings.ThingsOfDef(Oak).ToList())
        {
            plant.Destroy();
        }

        var job = (ManagerJob_Forestry)
            ManagerDefMaker.MakeManagerJob(
                DefDatabase<ManagerDef>.GetNamed("CM_ForestryManager"),
                Manager.For(map)
            )!;
        job.IsManaged = true;
        job.ShouldCheckReachable = false;
        job.AllowedTrees.Clear();
        _ = job.AllowedTrees.Add(Oak);
        job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
        Tracker.Add(job);

        for (var i = 0; i < TreeCount; i++)
        {
            _ = SpawnTree(Oak, i, map);
        }
        var disallowed = SpawnTree(Poplar, TreeCount, map);
        job.AddDesignation(new Designation(disallowed, DesignationDefOf.HarvestPlant));
        job.Untouch();
        return disallowed.thingIDNumber;
    }

    private static Plant SpawnTree(ThingDef def, int index, Map map)
    {
        var plant = (Plant)ThingMaker.MakeThing(def);
        plant.Growth = 1f;
        return (Plant)GenSpawn.Spawn(plant, map.Center + new IntVec3(index * 2, 0, 0), map);
    }

    private static IEnumerator SaveAndLoad(Boxed<bool> loaded)
    {
        GameDataSaveLoader.SaveGame(SaveName);
        yield return GameSaveLoadSceneTests.LoadGame(SaveName, loaded);
    }

    // Returns the ticks the run has been worked on.
    private static int ExpectPausedRun(bool isExecuting)
    {
        Expect.IsTrue(Tracker.HasPausedRun, "There is a paused run after loading.");
        var run = Tracker.Run!;
        Expect.ReferencesAreEqual(Job, run.CurrentJob);
        Expect.IsTrue(run.HasGathered);
        Expect.AreEqual(isExecuting, run.IsExecuting);
        Expect.IsTrue(run.HasUnchangedSettings(), "Loading leaves the job's settings as they are.");
        Expect.IsTrue(run.TicksWorked > 0);
        return run.TicksWorked;
    }

    private static HashSet<int> PlannedTrees(ManagerRun run) =>
        [
            .. (
                (ManagerJob_Forestry.ForestryWorkData)run.PendingWork!.GatheredData!
            ).DesignationsToAdd.Select(d => d.Target.thingIDNumber),
        ];

    private static Designation? HarvestDesignation(int thingID) =>
        Find
            .CurrentMap.designationManager.designationsByDef[DesignationDefOf.HarvestPlant]
            .SingleOrDefault(d => d.target.Thing.thingIDNumber == thingID);

    private static int DesignatedCount(HashSet<int> treeIDs) =>
        treeIDs.Count(id => HarvestDesignation(id) != null);

    private static void ExpectFinished(HashSet<int> planned)
    {
        Expect.AreEqual(TreeCount, DesignatedCount(planned), "Every planned tree is designated.");
        Expect.AreEqual(TreeCount, Job.Designations.Count, "The job's own designations");
        Expect.IsFalse(Job.ShouldDoNow, "The job is updated.");
        Expect.IsNull(Tracker.Run);

        // Gathering again would have started a new log, without the details from before the save.
        var log = Manager
            .For(Find.CurrentMap)
            .CompsOfType<IJobLogger>()
            .SelectMany(l => l.Logs)
            .Single(l => l.IsForJob(Job));
        var targets = log.Details.SelectMany(d => d.Targets).ToList();
        Expect.AreEqual(
            TreeCount + 1,
            targets.Count,
            "Each tree is logged once, and so is the designation that was removed."
        );
        Expect.IsTrue(log.WorkDone);
    }
}
