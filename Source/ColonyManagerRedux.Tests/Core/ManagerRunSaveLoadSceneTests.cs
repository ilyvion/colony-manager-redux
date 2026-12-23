// ManagerRunSaveLoadSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// A manager's work on a job through real saves and loads of the whole game. The fixture generates a
/// world of its own, and runs after the other <c>Playing</c> fixtures, so
/// none needs the shared one generated again after it.
/// </summary>
[TestFixture(TestType.Playing)]
[ExecutionPriority(DevTools.Testing.Priority.Last)]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "Sets up each kind of job whose work is saved."
)]
internal sealed class ManagerRunSaveLoadSceneTests : IWorldGeneration
{
    private const string SaveName = "ColonyManagerRedux_ManagerRunSaveLoadSceneTests";
    private const int MaxTicks = 5000;
    private const int TargetCount = 6;
    private const int CorpseCount = 2;
    private const int RepeatsPerTable = 5;

    private static readonly ThingDef Oak = DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");
    private static readonly ThingDef Poplar = DefDatabase<ThingDef>.GetNamed("Plant_TreePoplar");
    private static readonly ThingDef Bush = DefDatabase<ThingDef>.GetNamed("Plant_Berry");
    private static readonly ThingDef Healroot = DefDatabase<ThingDef>.GetNamed(
        "Plant_HealrootWild"
    );

    private static readonly ThingDef Vein = DefDatabase<ThingDef>.GetNamed("MineableSteel");
    private static readonly ThingDef OtherVein = DefDatabase<ThingDef>.GetNamed("MineableGold");

    // Farm animals, so the map has none of its own.
    private static readonly PawnKindDef Prey = PawnKindDef.Named("Cow");
    private static readonly PawnKindDef OtherPrey = PawnKindDef.Named("Pig");

    WorldGenerationSettings IWorldGeneration.WorldGenerationSettings => new();

    private static JobTracker Tracker => Manager.For(Find.CurrentMap).JobTracker;

    private static ManagerJob Job => Tracker.Jobs.Single();

    [Test]
    public static IEnumerator ForestryWorkIsFinishedAfterLoadingWithoutGatheringAgain() =>
        WorkIsFinishedAfterLoadingWithoutGatheringAgain(() =>
            SetUp<ManagerJob_Forestry>(
                "CM_ForestryManager",
                (i, map) => SpawnPlant(Oak, i, map),
                (i, map) => SpawnPlant(Poplar, i, map),
                job =>
                {
                    job.AllowedTrees.Clear();
                    _ = job.AllowedTrees.Add(Oak);
                    job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
                },
                (job, designation) => job.AddDesignation(designation)
            )
        );

    [Test]
    public static IEnumerator ForagingWorkIsFinishedAfterLoadingWithoutGatheringAgain() =>
        WorkIsFinishedAfterLoadingWithoutGatheringAgain(() =>
            SetUp<ManagerJob_Foraging>(
                "CM_ForagingManager",
                (i, map) => SpawnPlant(Bush, i, map),
                (i, map) => SpawnPlant(Healroot, i, map),
                job =>
                {
                    job.AllowedPlants.Clear();
                    _ = job.AllowedPlants.Add(Bush);
                    job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
                },
                (job, designation) => job.AddDesignation(designation)
            )
        );

    [Test]
    public static IEnumerator HuntingWorkIsFinishedAfterLoadingWithoutGatheringAgain()
    {
        HashSet<int> corpseIDs = [];
        return WorkIsFinishedAfterLoadingWithoutGatheringAgain(
            () =>
            {
                var disallowedID = SetUp<ManagerJob_Hunting>(
                    "CM_HuntingManager",
                    (i, map) => SpawnAnimal(Prey, i, map),
                    (i, map) => SpawnAnimal(OtherPrey, i, map),
                    job =>
                    {
                        job.TargetResource = ManagerJob_Hunting.HuntingTargetResource.Meat;
                        job.UseKillForMe = false;
                        job.UnforbidCorpses = true;
                        job.UnforbidAllCorpses = false;
                        job.AllowedAnimals.Clear();
                        _ = job.AllowedAnimals.Add(Prey);
                        job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
                    },
                    (job, designation) => job.AddDesignation(designation)
                );
                for (var i = 1; i <= CorpseCount; i++)
                {
                    var animal = SpawnAnimal(Prey, TargetCount + i, Find.CurrentMap);
                    animal.Kill(null);
                    animal.Corpse.SetForbidden(true, warnOnFail: false);
                    _ = corpseIDs.Add(animal.Corpse.thingIDNumber);
                }
                return disallowedID;
            },
            corpseIDs
        );
    }

    // The game saves the veins as part of the map, and makes new ones when it loads.
    [Test]
    public static IEnumerator MiningWorkIsFinishedAfterLoadingWithoutGatheringAgain() =>
        WorkIsFinishedAfterLoadingWithoutGatheringAgain(() =>
        {
            foreach (var vein in new[] { Vein, OtherVein })
            {
                foreach (var existing in Find.CurrentMap.listerThings.ThingsOfDef(vein).ToList())
                {
                    existing.Destroy();
                }
            }
            return SetUp<ManagerJob_Mining>(
                "CM_MiningManager",
                (i, map) => GenSpawn.Spawn(Vein, Cell(i, map), map),
                (i, map) => GenSpawn.Spawn(OtherVein, Cell(i, map), map),
                job =>
                {
                    job.HaulMapChunks = false;
                    job.DeconstructBuildings = false;
                    job.ControlDeepDrills = false;
                    job.AllowMining = true;
                    job.MineThickRoofs = true;
                    job.CheckRoofSupport = false;
                    job.CheckRoomDivision = false;
                    job.AllowedMinerals.Clear();
                    _ = job.AllowedMinerals.Add(Vein);
                    job.TriggerThreshold.ThresholdFilter.SetAllow(
                        Vein.building.mineableThing,
                        true
                    );
                    job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
                },
                (job, designation) => job.AddDesignation(designation)
            );
        });

    [Test]
    public static IEnumerator LivestockWorkIsFinishedAfterLoadingWithoutGatheringAgain() =>
        WorkIsFinishedAfterLoadingWithoutGatheringAgain(() =>
            SetUp<ManagerJob_Livestock>(
                "CM_LivestockManager",
                (i, map) => SpawnAnimal(Prey, i, map, Faction.OfPlayer),
                (i, map) => SpawnAnimal(OtherPrey, i, map, Faction.OfPlayer),
                job =>
                {
                    job.TriggerPawnKind.pawnKind = Prey;
                    foreach (var ageSex in Utilities_Livestock.AgeSexArray)
                    {
                        job.TriggerPawnKind.CountTargets[(int)ageSex] = 0;
                    }
                    job.CullingStrategy = ManagerJob_Livestock.LivestockCullingStrategy.Butcher;
                    job.CullTrained = true;
                    job.CullPregnant = true;
                    job.CullBonded = true;
                    job.SetFollow = false;
                },
                (job, designation) => job.AddDesignation(designation)
            )
        );

    [Test]
    public static IEnumerator ProductionWorkIsFinishedAfterLoadingWithoutGatheringAgain()
    {
        using var restorer = new StateRestorer();
        PinSettings(restorer);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        try
        {
            var outOfScopeID = SetUpProduction();

            // Gathered, but nothing executed yet.
            var run = Tracker.ContinueOrStartRun(mayExecute: false)!;
            yield return TestScene.TickUntil(
                () => run.HasGathered,
                MaxTicks,
                () => "the run has gathered"
            );
            var loaded = new Boxed<bool>(false);
            yield return SaveAndLoad(loaded);
            if (!loaded.Value)
            {
                yield break;
            }

            _ = ExpectPausedRun(isExecuting: false);
            Expect.AreEqual(outOfScopeID, TableID(ManagedBills.Single()));

            // In the middle of executing.
            _ = Tracker.ContinueOrStartRun(mayExecute: true)!;
            yield return TestScene.TickUntil(
                () => ManagedBills.Count >= 2,
                MaxTicks,
                () => "the run has added some bills"
            );
            Expect.IsTrue(ManagedBills.Count < TargetCount, "Not all bills are added.");
            Expect.IsFalse(
                ManagedBills.Any(b => TableID(b) == outOfScopeID),
                "The bill on the table that is out of scope was found again and removed."
            );
            // As if a colonist had made some of it already.
            var startedBill = ManagedBills[0];
            startedBill.repeatCount--;
            var startedTableID = TableID(startedBill);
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

            Expect.AreEqual(TargetCount, ManagedBills.Count);
            Expect.AreEqual(TargetCount, ManagedBills.Select(TableID).Distinct().Count());
            Expect.All(ManagedBills, b => b.billStack.Count == 1);
            Expect.All(
                ManagedBills,
                b =>
                    b.repeatCount
                    == (TableID(b) == startedTableID ? RepeatsPerTable - 1 : RepeatsPerTable)
            );
            Expect.IsFalse(Job.ShouldDoNow, "The job is updated.");
            Expect.IsNull(Tracker.Run);
            var log = JobLog();
            Expect.AreEqual(
                // The current count, the removed bill, and each new bill once.
                1 + 1 + TargetCount,
                log.Details.Count(),
                "Details in the log"
            );
            Expect.IsTrue(log.WorkDone);
        }
        finally
        {
            File.Delete(GenFilePaths.FilePathForSavedGame(SaveName));
        }
    }

    // setUp returns the key of a target with a designation of the job's that isn't allowed, and
    // fills corpseIDs with the forbidden corpses the job unforbids.
    private static IEnumerator WorkIsFinishedAfterLoadingWithoutGatheringAgain(
        Func<int> setUp,
        HashSet<int>? corpseIDs = null
    )
    {
        corpseIDs ??= [];
        using var restorer = new StateRestorer();
        PinSettings(restorer);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        try
        {
            var disallowedID = setUp();

            // Gathered, but nothing executed yet.
            var run = Tracker.ContinueOrStartRun(mayExecute: false)!;
            yield return TestScene.TickUntil(
                () => run.HasGathered,
                MaxTicks,
                () => "the run has gathered"
            );
            Expect.IsNotNull(DisallowedDesignation(disallowedID), "Not executed yet.");
            Expect.AreEqual(TargetCount, PlannedTargets(run).Count, "Planned targets");
            var loaded = new Boxed<bool>(false);
            yield return SaveAndLoad(loaded);
            if (!loaded.Value)
            {
                yield break;
            }

            var ticksWorked = ExpectPausedRun(isExecuting: false);
            var planned = PlannedTargets(Tracker.Run!);
            Expect.AreEqual(TargetCount, planned.Count, "Planned targets after loading");
            Expect.IsNotNull(DisallowedDesignation(disallowedID), "Loading executes nothing.");
            Expect.AreEqual(corpseIDs.Count, ForbiddenCount(corpseIDs), "Forbidden corpses");

            // In the middle of executing.
            run = Tracker.ContinueOrStartRun(mayExecute: true)!;
            yield return TestScene.TickUntil(
                () => DesignatedCount(planned) >= 2,
                MaxTicks,
                () => "the run has designated some targets"
            );
            Expect.AreEqual(0, ForbiddenCount(corpseIDs), "Corpses still forbidden");
            Expect.IsTrue(run.TicksWorked > ticksWorked);
            Expect.IsNull(
                DisallowedDesignation(disallowedID),
                "The designation on a target that isn't allowed was found again and removed."
            );
            Expect.IsTrue(
                DesignatedCount(planned) < TargetCount,
                "Not all targets are designated."
            );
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

            ExpectFinished(planned, corpseIDs);
        }
        finally
        {
            File.Delete(GenFilePaths.FilePathForSavedGame(SaveName));
        }
    }

    private static void PinSettings(StateRestorer restorer)
    {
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
    }

    private static int SetUp<TJob>(
        string managerDefName,
        Func<int, Map, Thing> spawnAllowed,
        Func<int, Map, Thing> spawnDisallowed,
        Action<TJob> configure,
        Action<TJob, Designation> addDesignation
    )
        where TJob : ManagerJob
    {
        var map = Find.CurrentMap;
        DeleteJobs();
        foreach (var plant in map.listerThings.ThingsInGroup(ThingRequestGroup.Plant).ToList())
        {
            plant.Destroy();
        }
        // The veins of an earlier test, which animals can't stand in.
        for (var i = 0; i <= TargetCount + CorpseCount; i++)
        {
            Cell(i, map).GetEdifice(map)?.Destroy();
        }

        var job = (TJob)
            ManagerDefMaker.MakeManagerJob(
                DefDatabase<ManagerDef>.GetNamed(managerDefName),
                Manager.For(map)
            )!;
        job.IsManaged = true;
        job.ShouldCheckReachable = false;
        configure(job);
        Tracker.Add(job);

        for (var i = 0; i < TargetCount; i++)
        {
            _ = spawnAllowed(i, map);
        }
        var designated = spawnDisallowed(TargetCount, map);
        addDesignation(job, new Designation(designated, DisallowedDesignationDef));
        job.Untouch();
        return Key(designated);
    }

    // The map is the one the fixture's previous test left behind.
    private static void DeleteJobs()
    {
        foreach (var existing in Tracker.Jobs.ToList())
        {
            Tracker.Delete(existing);
        }
    }

    private static Plant SpawnPlant(ThingDef def, int index, Map map)
    {
        var plant = (Plant)ThingMaker.MakeThing(def);
        plant.Growth = 1f;
        return (Plant)GenSpawn.Spawn(plant, Cell(index, map), map);
    }

    // A relation to a pawn that isn't saved would fail loading.
    private static Pawn SpawnAnimal(
        PawnKindDef kind,
        int index,
        Map map,
        Faction? faction = null
    ) =>
        (Pawn)
            GenSpawn.Spawn(
                PawnGenerator.GeneratePawn(
                    new PawnGenerationRequest(kind, faction, canGeneratePawnRelations: false)
                ),
                Cell(index, map),
                map
            );

    private static IntVec3 Cell(int index, Map map) => map.Center + new IntVec3(index * 2, 0, 0);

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

    private static HashSet<int> PlannedTargets(ManagerRun run) =>
        run.PendingWork!.GatheredData switch
        {
            DesignatingWorkData<Plant> plants =>
            [
                .. plants.DesignationsToAdd.Select(d => d.Target.thingIDNumber),
            ],
            DesignatingWorkData<Pawn> animals =>
            [
                .. animals.DesignationsToAdd.Select(d => d.Target.thingIDNumber),
            ],
            ManagerJob_Mining.MiningWorkData mining =>
            [
                .. mining.DesignationsToAdd.Select(d => Key(d.Target.Cell)),
            ],
            ManagerJob_Livestock.LivestockWorkData livestock =>
            [
                .. livestock.AnimalsToCull.Select(c => c.Animal.thingIDNumber),
            ],
            var data => throw new InvalidOperationException($"Unexpected work data {data}."),
        };

    private static DesignationDef JobDesignationDef =>
        Job switch
        {
            ManagerJob_Hunting => DesignationDefOf.Hunt,
            ManagerJob_Mining => DesignationDefOf.Mine,
            ManagerJob_Livestock => DesignationDefOf.Slaughter,
            _ => DesignationDefOf.HarvestPlant,
        };

    // A livestock job removes the marks of a culling strategy it no longer uses.
    private static DesignationDef DisallowedDesignationDef =>
        Job is ManagerJob_Livestock ? DesignationDefOf.ReleaseAnimalToWild : JobDesignationDef;

    // What identifies a target across a save and load. A vein gets a new ID, but stays in its cell.
    private static int Key(LocalTargetInfo target) =>
        Job is ManagerJob_Mining
            ? Find.CurrentMap.cellIndices.CellToIndex(target.Cell)
            : target.Thing.thingIDNumber;

    private static Designation? JobDesignation(int key) => DesignationOn(key, JobDesignationDef);

    private static Designation? DisallowedDesignation(int key) =>
        DesignationOn(key, DisallowedDesignationDef);

    private static Designation? DesignationOn(int key, DesignationDef def) =>
        Find
            .CurrentMap.designationManager.designationsByDef[def]
            .SingleOrDefault(d => Key(d.target) == key);

    private static int ForbiddenCount(HashSet<int> corpseIDs)
    {
        var corpses = Find
            .CurrentMap.listerThings.ThingsInGroup(ThingRequestGroup.Corpse)
            .Where(c => corpseIDs.Contains(c.thingIDNumber))
            .ToList();
        Expect.AreEqual(corpseIDs.Count, corpses.Count, "The corpses are still there.");
        return corpses.Count(c => c.IsForbidden(Faction.OfPlayer));
    }

    private static int DesignatedCount(HashSet<int> targetKeys) =>
        targetKeys.Count(key => JobDesignation(key) != null);

    private static ManagerLog JobLog() =>
        Manager
            .For(Find.CurrentMap)
            .CompsOfType<IJobLogger>()
            .SelectMany(l => l.Logs)
            .Single(l => l.IsForJob(Job));

    private static IReadOnlyList<Bill_Production> ManagedBills =>
        ((ManagerJob_Production)Job).ManagedBills;

    private static int TableID(Bill_Production bill) =>
        ((Thing)bill.billStack.billGiver).thingIDNumber;

    // Returns the ID of a work table with a bill of the job's that is no longer in scope.
    private static int SetUpProduction()
    {
        var map = Find.CurrentMap;
        DeleteJobs();
        var job = (ManagerJob_Production)
            ManagerDefMaker.MakeManagerJob(
                DefDatabase<ManagerDef>.GetNamed("CM_ProductionManager"),
                Manager.For(map)
            )!;
        job.IsManaged = true;
        job.Recipe = DefDatabase<RecipeDef>.GetNamed("CookMealSimple");
        job.AssignmentMode = ManagerJob_Production.WorkbenchAssignmentMode.Specific;
        Tracker.Add(job);

        var outOfScope = SpawnStove(TargetCount, map);
        _ = job.SpecificWorkbenches.Add(outOfScope);
        job.TriggerThreshold.TargetCount =
            job.TriggerThreshold.GetCurrentCount(cached: false) + (RepeatsPerTable * TargetCount);
        WorkDataChecks.Execute(
            job,
            ManagerScene.NewLog(job),
            new ManagerJob_Production.ProductionWorkData
            {
                MaintainStockTablesNeedingNewBill = [(outOfScope, RepeatsPerTable)],
            },
            new Boxed<bool>(false)
        );

        job.SpecificWorkbenches.Clear();
        for (var i = 0; i < TargetCount; i++)
        {
            _ = job.SpecificWorkbenches.Add(SpawnStove(i, map));
        }
        job.Untouch();
        return outOfScope.thingIDNumber;
    }

    private static Building_WorkTable SpawnStove(int index, Map map)
    {
        var def = DefDatabase<ThingDef>.GetNamed("FueledStove");
        var stove = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        stove.SetFactionDirect(Faction.OfPlayer);
        return (Building_WorkTable)
            GenSpawn.Spawn(stove, map.Center + new IntVec3(index * 4, 0, 10), map);
    }

    private static void ExpectFinished(HashSet<int> planned, HashSet<int> corpseIDs)
    {
        Expect.AreEqual(
            TargetCount,
            DesignatedCount(planned),
            "Every planned target is designated."
        );
        Expect.AreEqual(0, ForbiddenCount(corpseIDs), "Corpses still forbidden");
        var jobDesignations = Job switch
        {
            ManagerJob_Forestry forestry => forestry.Designations,
            ManagerJob_Foraging foraging => foraging.Designations,
            ManagerJob_Hunting hunting => hunting.Designations,
            ManagerJob_Mining mining => mining.Designations,
            ManagerJob_Livestock livestock => livestock.Designations,
            _ => [],
        };
        Expect.AreEqual(TargetCount, jobDesignations.Count, "The job's own designations");
        Expect.IsFalse(Job.ShouldDoNow, "The job is updated.");
        Expect.IsNull(Tracker.Run);

        // Gathering again would have started a new log, without the details from before the save.
        var log = JobLog();
        var targets = log.Details.SelectMany(d => d.Targets).ToList();
        Expect.AreEqual(
            TargetCount + 1 + corpseIDs.Count,
            targets.Count,
            "Each target and corpse is logged once, and so is the designation that was removed."
        );
        Expect.IsTrue(log.WorkDone);
    }
}
