// ManagerJobGatheringSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Full gather-and-execute passes of the Hunting, Foraging and Forestry jobs against real
/// animals, plants and trees, plus how each adopts designations the player placed.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobGatheringSceneTests
{
    private const int FarTarget = SceneJobs.FarTarget;

    private static IntVec3 Slot(ManagerScene scene, int i, int row = 0) =>
        scene.Cells(1, 1, -60 + (i * 3), -40 + (row * 3)).First();

    private static void Configure(Trigger_Threshold trigger, ThingDef counted, int target)
    {
        trigger.ThresholdFilter.SetDisallowAll();
        trigger.ThresholdFilter.SetAllow(counted, true);
        trigger.Op = Trigger_Threshold.Ops.LowerThan;
        trigger.TargetCount = target;
    }

    private static Designation Designate(ManagerScene scene, Thing thing, DesignationDef def)
    {
        var designation = new Designation(thing, def);
        scene.Map.designationManager.AddDesignation(designation);
        return designation;
    }

    private static int GameDesignations(ManagerScene scene, DesignationDef def) =>
        scene.Map.designationManager.SpawnedDesignationsOfDef(def).Count();

    private static void ExpectAdoptedOnce(ManagerLog log, ManagerJob job, Designation adopted)
    {
        var detail = log.Details.Single();
        Expect.AreEqual(
            LanguageData.Logs.AddRelevantGameDesignations(1, job.Def.label).Resolve(),
            detail.Text
        );
        Expect.AreEqual(1, detail.Targets.Count);
        Expect.AreEqual(adopted.target, detail.Targets[0]);
    }

    // No threshold: a target of 0 is always met, so these only designate if it is ignored.

    private static void ExpectAlwaysDesignates(
        ManagerScene scene,
        ManagerJob job,
        Trigger_Threshold trigger,
        Thing target,
        DesignationDef def
    )
    {
        trigger.TargetCount = 0;
        scene.RunJob(job);
        Expect.IsNull(scene.Map.designationManager.DesignationOn(target, def));

        trigger.Op = Trigger_Threshold.Ops.NoThreshold;
        scene.RunJob(job);
        Expect.AreEqual(ManagerJobState.Active, job.JobState);
        Expect.IsNotNull(scene.Map.designationManager.DesignationOn(target, def));

        scene.RunJob(job);
        Expect.AreEqual(ManagerJobState.Active, job.JobState);
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(target, def),
            "The next pass keeps the designation"
        );
    }

    [Test]
    public static void HuntingWithoutAThresholdAlwaysDesignates()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var animal = WildPrey(scene, 0);

        ExpectAlwaysDesignates(scene, job, job.TriggerThreshold, animal, DesignationDefOf.Hunt);
    }

    [Test]
    public static void ForagingWithoutAThresholdAlwaysDesignates()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var plant = Grown(scene, Bush, 0, 1);

        ExpectAlwaysDesignates(
            scene,
            job,
            job.TriggerThreshold,
            plant,
            DesignationDefOf.HarvestPlant
        );
    }

    [Test]
    public static void ForestryWithoutAThresholdAlwaysDesignates()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var tree = Grown(scene, Oak, 0, 2);

        ExpectAlwaysDesignates(
            scene,
            job,
            job.TriggerThreshold,
            tree,
            DesignationDefOf.HarvestPlant
        );
    }

    [Test]
    public static void MiningWithoutAThresholdAlwaysDesignates()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        job.AllowMining = true;
        var vein = scene.SpawnThing(SceneJobs.SteelVein, Slot(scene, 0));
        var designations = scene.Map.designationManager;

        job.TriggerThreshold.TargetCount = 0;
        scene.RunJob(job);
        Expect.IsNull(designations.DesignationAt(vein.Position, DesignationDefOf.Mine));

        job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
        scene.RunJob(job);
        scene.RunJob(job);

        Expect.AreEqual(ManagerJobState.Active, job.JobState);
        Expect.IsNotNull(designations.DesignationAt(vein.Position, DesignationDefOf.Mine));
    }

    // Completing: a run that is discarded between gathering and executing must not keep the next
    // run from cleaning up.

    private static void ExpectCleansUpAfterADiscardedCompletion(
        ManagerScene scene,
        ManagerJob job,
        Trigger_Threshold trigger,
        Func<Designation?> designation
    )
    {
        scene.RunJob(job);
        Expect.IsNotNull(designation(), "Precondition: the job designated the target.");

        trigger.TargetCount = 0;
        job.Untouch();
        var tracker = scene.Manager.JobTracker;
        var run = tracker.ContinueOrStartRun(mayExecute: false)!;
        Expect.AreEqual(job, run.CurrentJob);
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
        for (var i = 0; i < 10; i++)
        {
            coroutines.GameComponentTick();
        }
        Expect.IsNotNull(run.PendingWork?.GatheredData, "Precondition: the clean-up is planned.");
        tracker.CancelRun("the test discards it");
        Expect.IsNotNull(designation(), "Gathering changes nothing in the game");

        var logsBefore = scene.NewLogs.Count();
        scene.RunJob(job);

        Expect.IsNull(designation(), "The next run cleans up");
        Expect.AreEqual(ManagerJobState.Completed, job.JobState);
        Expect.AreEqual(logsBefore + 1, scene.NewLogs.Count(), "The completing run is logged");

        scene.RunJob(job);
        Expect.AreEqual(ManagerJobState.Completed, job.JobState);
        Expect.AreEqual(logsBefore + 1, scene.NewLogs.Count(), "Later runs aren't logged");
    }

    [Test]
    public static void HuntingCleansUpAfterADiscardedCompletion()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var animal = WildPrey(scene, 0);

        ExpectCleansUpAfterADiscardedCompletion(
            scene,
            job,
            job.TriggerThreshold,
            () => scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt)
        );
    }

    [Test]
    public static void ForagingCleansUpAfterADiscardedCompletion()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var plant = Grown(scene, Bush, 0, 1);

        ExpectCleansUpAfterADiscardedCompletion(
            scene,
            job,
            job.TriggerThreshold,
            () => scene.Map.designationManager.DesignationOn(plant, DesignationDefOf.HarvestPlant)
        );
    }

    [Test]
    public static void ForestryCleansUpAfterADiscardedCompletion()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var tree = Grown(scene, Oak, 0, 2);

        ExpectCleansUpAfterADiscardedCompletion(
            scene,
            job,
            job.TriggerThreshold,
            () => scene.Map.designationManager.DesignationOn(tree, DesignationDefOf.HarvestPlant)
        );
    }

    [Test]
    public static void MiningCleansUpAfterADiscardedCompletion()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        job.AllowMining = true;
        var vein = scene.SpawnThing(SceneJobs.SteelVein, Slot(scene, 0));

        ExpectCleansUpAfterADiscardedCompletion(
            scene,
            job,
            job.TriggerThreshold,
            () => scene.Map.designationManager.DesignationAt(vein.Position, DesignationDefOf.Mine)
        );
    }

    // Hunting

    private static readonly PawnKindDef Prey = PawnKindDefOf.Muffalo;

    private static ManagerJob_Hunting NewHunting(ManagerScene scene, int target = FarTarget) =>
        scene.AddHuntingJob(Prey, targetCount: target);

    private static Pawn WildPrey(ManagerScene scene, int slot, int row = 0) =>
        scene.SpawnAnimal(Prey, Slot(scene, slot, row));

    [Test]
    public static void HuntingDesignatesAnAllowedWildAnimalWhenTheTargetIsUnmet()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        foreach (
            var corpse in scene.Map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).ToList()
        )
        {
            corpse.Destroy();
        }
        var animal = WildPrey(scene, 0);
        scene.Map.resourceCounter.UpdateResourceCounts();
        var countBefore = job.TriggerThreshold.GetCurrentCount(cached: false);
        var yield = animal.EstimatedYield(job.TargetResource);

        scene.RunJob(job);

        Expect.IsNotNull(scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt));
        Expect.AreEqual(1, job.Designations.Count);
        var detail = scene
            .NewLogs.SelectMany(l => l.Details)
            .Single(d => d.Targets.Contains(animal));
        Expect.AreEqual(
            LanguageData
                .Logs.AddDesignation(
                    DesignationDefOf.Hunt.ActionText(),
                    LanguageData.Hunting.Logs.Animal,
                    animal.Label,
                    yield,
                    countBefore + yield,
                    job.TriggerThreshold.TargetLabel
                )
                .Resolve(),
            detail.Text
        );
    }

    [Test]
    public static void HuntingMarksForHuntersWhenKillForMeIsSetButNotActive()
    {
        using var scene = new ManagerScene();
        scene.Set(
            () => ManagerDesignationDefOf.KFM_Kill,
            v => ManagerDesignationDefOf.KFM_Kill = v,
            null
        );
        var job = NewHunting(scene);
        job.UseKillForMe = true;
        var animal = WildPrey(scene, 0);

        scene.RunJob(job);

        Expect.IsNotNull(scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt));

        job.UseKillForMe = false;

        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt),
            "The mark stays, since the setting has no effect"
        );
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void HuntingDoesNotMarkAnAnimalGivenAnotherDesignationSinceItWasPlanned()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var tamed = WildPrey(scene, 0);
        var untouched = WildPrey(scene, 1);
        var data = new ManagerJob_Hunting.HuntingWorkData
        {
            Kind = ManagerJob_Hunting.HuntingWorkKind.AddDesignations,
            DesignationsToAdd = [(tamed, 1, 1), (untouched, 1, 2)],
        };
        _ = Designate(scene, tamed, DesignationDefOf.Tame);

        ManagerScene.RunToCompletion(
            job.ExecuteAddDesignations(ManagerScene.NewLog(job), data, new Boxed<bool>(false))
        );

        Expect.IsNull(scene.Map.designationManager.DesignationOn(tamed, DesignationDefOf.Hunt));
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(untouched, DesignationDefOf.Hunt)
        );
    }

    [Test]
    public static void HuntingLeavesUnsuitableAnimalsAlone()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var tame = scene.SpawnAnimal(Prey, Slot(scene, 0), Faction.OfPlayer);
        var otherKind = scene.SpawnAnimal(PawnKindDef.Named("Alpaca"), Slot(scene, 1));
        var fogged = WildPrey(scene, 2);
        scene.Fog(fogged.Position);
        scene.RunJob(job);

        Expect.IsNull(scene.Map.designationManager.DesignationOn(tame, DesignationDefOf.Hunt));
        Expect.IsNull(scene.Map.designationManager.DesignationOn(otherKind, DesignationDefOf.Hunt));
        Expect.IsNull(scene.Map.designationManager.DesignationOn(fogged, DesignationDefOf.Hunt));
        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void HuntingIgnoresAnimalsOutsideTheHuntingGrounds()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var animal = WildPrey(scene, 0);
        job.HuntingGrounds = scene.AddArea(
            "CMRTest-hunting-elsewhere",
            [animal.Position + new IntVec3(20, 0, 0)]
        );

        scene.RunJob(job);

        Expect.IsNull(scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt));

        job.HuntingGrounds = scene.AddArea("CMRTest-hunting-here", [animal.Position]);
        scene.RunJob(job);

        Expect.IsNotNull(scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt));
    }

    [Test]
    public static void HuntingRemovesDesignationsOnceTheyMoreThanCoverTheTarget()
    {
        using var scene = new ManagerScene();
        var animals = new[] { WildPrey(scene, 0), WildPrey(scene, 1), WildPrey(scene, 2) };
        var job = NewHunting(scene);
        Expect.IsTrue(
            animals[0].EstimatedYield(job.TargetResource) > 0,
            "The animal yields nothing."
        );
        job.TriggerThreshold.TargetCount = 1;
        foreach (var animal in animals)
        {
            _ = Designate(scene, animal, DesignationDefOf.Hunt);
        }

        scene.RunJob(job);

        Expect.AreEqual(1, GameDesignations(scene, DesignationDefOf.Hunt));
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void HuntingCompletesAndCleansUpWhenTheTargetIsAlreadyMet()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var animal = WildPrey(scene, 0);
        scene.RunJob(job);
        Expect.AreEqual(1, job.Designations.Count, "Precondition: the job designated the animal.");
        Expect.IsNotNull(scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt));

        job.TriggerThreshold.TargetCount = 0;
        scene.RunJob(job);

        Expect.AreEqual(ManagerJobState.Completed, job.JobState);
        Expect.AreEqual(0, GameDesignations(scene, DesignationDefOf.Hunt));
    }

    [Test]
    public static void HuntingUnforbidsAForbiddenCorpseOfAnAllowedAnimal()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        job.UnforbidCorpses = true;
        var corpse = scene.SpawnCorpse(Prey, Slot(scene, 0));
        corpse.SetForbidden(true, warnOnFail: false);

        scene.RunJob(job);

        Expect.IsFalse(corpse.IsForbidden(Faction.OfPlayer));
    }

    [Test]
    public static void HuntingLeavesCorpsesForbiddenWhenUnforbiddingIsOff()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        job.UnforbidCorpses = false;
        var corpse = scene.SpawnCorpse(Prey, Slot(scene, 0));
        corpse.SetForbidden(true, warnOnFail: false);

        scene.RunJob(job);

        Expect.IsTrue(corpse.IsForbidden(Faction.OfPlayer));
    }

    private static (ManagerJob_Hunting Job, Pawn Kept, Pawn Dropped) HuntingWithDroppedAnimal(
        ManagerScene scene,
        int target
    )
    {
        var alpaca = PawnKindDef.Named("Alpaca");
        var job = NewHunting(scene, target);
        _ = job.AllowedAnimals.Add(alpaca);
        var kept = WildPrey(scene, 0);
        var dropped = scene.SpawnAnimal(alpaca, Slot(scene, 1));
        _ = Designate(scene, kept, DesignationDefOf.Hunt);
        _ = Designate(scene, dropped, DesignationDefOf.Hunt);
        job.AddRelevantGameDesignations(ManagerScene.NewLog(job));
        Expect.AreEqual(2, job.Designations.Count, "Precondition: the job tracks both animals.");

        _ = job.AllowedAnimals.Remove(alpaca);
        return (job, kept, dropped);
    }

    [Test]
    public static void HuntingRemovesDesignationsOnAnimalsNoLongerAllowedWhileAdding()
    {
        using var scene = new ManagerScene();
        var (job, kept, dropped) = HuntingWithDroppedAnimal(scene, FarTarget);

        scene.RunJob(job);

        Expect.IsNull(scene.Map.designationManager.DesignationOn(dropped, DesignationDefOf.Hunt));
        Expect.IsNotNull(scene.Map.designationManager.DesignationOn(kept, DesignationDefOf.Hunt));
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void HuntingRemovesDesignationsOnAnimalsNoLongerAllowedWhileReducing()
    {
        using var scene = new ManagerScene();
        var (job, kept, dropped) = HuntingWithDroppedAnimal(scene, 1);

        scene.RunJob(job);

        Expect.IsNull(scene.Map.designationManager.DesignationOn(dropped, DesignationDefOf.Hunt));
        Expect.IsNotNull(scene.Map.designationManager.DesignationOn(kept, DesignationDefOf.Hunt));
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void HuntingDoesNotCountDesignationsOnAnimalsNoLongerAllowed()
    {
        using var scene = new ManagerScene();
        var (job, kept, _) = HuntingWithDroppedAnimal(scene, FarTarget);

        var count = new AnyBoxed<int>(0);
        ManagerScene.RunToCompletion(job.GetMeatInDesignationsCoroutine(count));

        Expect.AreEqual(kept.EstimatedMeatCount(), count.Value);
    }

    [Test]
    public static void HuntingAdoptsOnlyRelevantGameDesignationsAndOnlyOnce()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var wanted = WildPrey(scene, 0);
        var tame = scene.SpawnAnimal(Prey, Slot(scene, 1), Faction.OfPlayer);
        var otherKind = scene.SpawnAnimal(PawnKindDef.Named("Alpaca"), Slot(scene, 2));
        var adopted = Designate(scene, wanted, DesignationDefOf.Hunt);
        _ = Designate(scene, tame, DesignationDefOf.Hunt);
        _ = Designate(scene, otherKind, DesignationDefOf.Hunt);
        var log = ManagerScene.NewLog(job);

        job.AddRelevantGameDesignations(log);
        job.AddRelevantGameDesignations(log);

        Expect.AreEqual(1, job.Designations.Count);
        Expect.IsTrue(job.Designations.Contains(adopted));
        ExpectAdoptedOnce(log, job, adopted);
    }

    // Foraging

    private static readonly ThingDef Bush = DefDatabase<ThingDef>.GetNamed("Plant_Berry");

    private static ManagerJob_Foraging NewForaging(ManagerScene scene, int target = FarTarget)
    {
        var job = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");
        job.ShouldCheckReachable = false;
        job.AllowedPlants.Clear();
        _ = job.AllowedPlants.Add(Bush);
        Configure(job.TriggerThreshold, Bush.plant.harvestedThingDef, target);
        return job;
    }

    private static Plant Grown(ManagerScene scene, ThingDef def, int slot, int row)
    {
        var plant = (Plant)scene.SpawnThing(def, Slot(scene, slot, row));
        plant.Growth = 1f;
        return plant;
    }

    [Test]
    public static void ForagingDesignatesAnAllowedMaturePlantWhenTheTargetIsUnmet()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var plant = Grown(scene, Bush, 0, 1);

        scene.RunJob(job);

        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(plant, DesignationDefOf.HarvestPlant)
        );
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void ForagingIgnoresPlantsItDoesNotAllowOrOutsideItsArea()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var other = Grown(scene, DefDatabase<ThingDef>.GetNamed("Plant_Dandelion"), 0, 1);
        var away = Grown(scene, Bush, 1, 1);
        job.ForagingArea = scene.AddArea("CMRTest-foraging-elsewhere", [other.Position]);

        scene.RunJob(job);

        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(other, DesignationDefOf.HarvestPlant)
        );
        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(away, DesignationDefOf.HarvestPlant)
        );
        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void ForagingRemovesDesignationsOnceTheyMoreThanCoverTheTarget()
    {
        using var scene = new ManagerScene();
        var plants = new[]
        {
            Grown(scene, Bush, 0, 1),
            Grown(scene, Bush, 1, 1),
            Grown(scene, Bush, 2, 1),
        };
        var job = NewForaging(scene);
        Expect.IsTrue(plants[0].YieldNow() > 0, "The plant yields nothing.");
        job.TriggerThreshold.TargetCount = 1;
        foreach (var plant in plants)
        {
            _ = Designate(scene, plant, DesignationDefOf.HarvestPlant);
        }

        scene.RunJob(job);

        Expect.AreEqual(1, GameDesignations(scene, DesignationDefOf.HarvestPlant));
        Expect.AreEqual(1, job.Designations.Count);
    }

    private static (ManagerJob_Foraging Job, Plant Kept, Plant Dropped) ForagingWithDroppedPlant(
        ManagerScene scene,
        int target
    )
    {
        var dandelion = DefDatabase<ThingDef>.GetNamed("Plant_Dandelion");
        var job = NewForaging(scene, target);
        _ = job.AllowedPlants.Add(dandelion);
        var kept = Grown(scene, Bush, 0, 1);
        var dropped = Grown(scene, dandelion, 1, 1);
        _ = Designate(scene, kept, DesignationDefOf.HarvestPlant);
        _ = Designate(scene, dropped, DesignationDefOf.HarvestPlant);
        job.AddRelevantGameDesignations(ManagerScene.NewLog(job));
        Expect.AreEqual(2, job.Designations.Count, "Precondition: the job tracks both plants.");

        _ = job.AllowedPlants.Remove(dandelion);
        return (job, kept, dropped);
    }

    [Test]
    public static void ForagingRemovesDesignationsOnPlantsNoLongerAllowedWhileAdding()
    {
        using var scene = new ManagerScene();
        var (job, kept, dropped) = ForagingWithDroppedPlant(scene, FarTarget);

        scene.RunJob(job);

        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(dropped, DesignationDefOf.HarvestPlant)
        );
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(kept, DesignationDefOf.HarvestPlant)
        );
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void ForagingRemovesDesignationsOnPlantsNoLongerAllowedWhileReducing()
    {
        using var scene = new ManagerScene();
        var (job, kept, dropped) = ForagingWithDroppedPlant(scene, 1);

        scene.RunJob(job);

        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(dropped, DesignationDefOf.HarvestPlant)
        );
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(kept, DesignationDefOf.HarvestPlant)
        );
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void ForagingDoesNotCountDesignationsOnPlantsNoLongerAllowed()
    {
        using var scene = new ManagerScene();
        var (job, kept, _) = ForagingWithDroppedPlant(scene, FarTarget);

        var count = new AnyBoxed<int>(0);
        ManagerScene.RunToCompletion(job.GetCurrentDesignatedCountCoroutine(count));

        Expect.AreEqual(kept.YieldNow(), count.Value);
    }

    [Test]
    public static void ForagingAdoptsOnlyRelevantGameDesignationsAndOnlyOnce()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var wanted = Grown(scene, Bush, 0, 1);
        var other = Grown(scene, DefDatabase<ThingDef>.GetNamed("Plant_Dandelion"), 1, 1);
        var adopted = Designate(scene, wanted, DesignationDefOf.HarvestPlant);
        _ = Designate(scene, other, DesignationDefOf.HarvestPlant);
        var log = ManagerScene.NewLog(job);

        job.AddRelevantGameDesignations(log);
        job.AddRelevantGameDesignations(log);

        Expect.AreEqual(1, job.Designations.Count);
        Expect.IsTrue(job.Designations.Contains(adopted));
        ExpectAdoptedOnce(log, job, adopted);
    }

    // Forestry

    private static readonly ThingDef Oak = DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");

    private static ManagerJob_Forestry NewForestry(ManagerScene scene, int target = FarTarget)
    {
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        job.ShouldCheckReachable = false;
        job.ClearAreas.Clear();
        job.AllowedTrees.Clear();
        _ = job.AllowedTrees.Add(Oak);
        Configure(job.TriggerThreshold, Oak.plant.harvestedThingDef, target);
        return job;
    }

    [Test]
    public static void ForestryDesignatesAnAllowedMatureTreeWhenTheTargetIsUnmet()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var tree = Grown(scene, Oak, 0, 2);

        scene.RunJob(job);

        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(tree, DesignationDefOf.HarvestPlant)
        );
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void ForestryLeavesSaplingsAloneUnlessTheyAlreadyYield()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var sapling = (Plant)scene.SpawnThing(Oak, Slot(scene, 0, 2));
        sapling.Growth = 0.02f;

        scene.RunJob(job);

        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(sapling, DesignationDefOf.HarvestPlant)
        );
    }

    [Test]
    public static void ForestryRemovesDesignationsOnceTheyMoreThanCoverTheTarget()
    {
        using var scene = new ManagerScene();
        var trees = new[]
        {
            Grown(scene, Oak, 0, 2),
            Grown(scene, Oak, 1, 2),
            Grown(scene, Oak, 2, 2),
        };
        var job = NewForestry(scene);
        Expect.IsTrue(trees[0].YieldNow() > 0, "The tree yields nothing.");
        job.TriggerThreshold.TargetCount = 1;
        foreach (var tree in trees)
        {
            _ = Designate(scene, tree, DesignationDefOf.HarvestPlant);
        }

        scene.RunJob(job);

        Expect.AreEqual(1, GameDesignations(scene, DesignationDefOf.HarvestPlant));
        Expect.AreEqual(1, job.Designations.Count);
    }

    private static (ManagerJob_Forestry Job, Plant Kept, Plant Dropped) ForestryWithDroppedTree(
        ManagerScene scene,
        int target
    )
    {
        var poplar = DefDatabase<ThingDef>.GetNamed("Plant_TreePoplar");
        var job = NewForestry(scene, target);
        _ = job.AllowedTrees.Add(poplar);
        var kept = Grown(scene, Oak, 0, 2);
        var dropped = Grown(scene, poplar, 1, 2);
        _ = Designate(scene, kept, DesignationDefOf.HarvestPlant);
        _ = Designate(scene, dropped, DesignationDefOf.HarvestPlant);
        job.AddRelevantGameDesignations(ManagerScene.NewLog(job));
        Expect.AreEqual(2, job.Designations.Count, "Precondition: the job tracks both trees.");

        _ = job.AllowedTrees.Remove(poplar);
        return (job, kept, dropped);
    }

    [Test]
    public static void ForestryRemovesDesignationsOnTreesNoLongerAllowedWhileAdding()
    {
        using var scene = new ManagerScene();
        var (job, kept, dropped) = ForestryWithDroppedTree(scene, FarTarget);

        scene.RunJob(job);

        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(dropped, DesignationDefOf.HarvestPlant)
        );
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(kept, DesignationDefOf.HarvestPlant)
        );
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void ForestryRemovesDesignationsOnTreesNoLongerAllowedWhileReducing()
    {
        using var scene = new ManagerScene();
        var (job, kept, dropped) = ForestryWithDroppedTree(scene, 1);

        scene.RunJob(job);

        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(dropped, DesignationDefOf.HarvestPlant)
        );
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(kept, DesignationDefOf.HarvestPlant)
        );
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void ForestryDoesNotCountDesignationsOnTreesNoLongerAllowed()
    {
        using var scene = new ManagerScene();
        var (job, kept, _) = ForestryWithDroppedTree(scene, FarTarget);

        var count = new AnyBoxed<int>(0);
        ManagerScene.RunToCompletion(job.GetCurrentDesignatedCountCoroutine(count));

        Expect.AreEqual(kept.YieldNow(), count.Value);
    }

    [Test]
    public static void ForestryAdoptsOnlyRelevantGameDesignationsAndOnlyOnce()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var wanted = Grown(scene, Oak, 0, 2);
        var other = Grown(scene, DefDatabase<ThingDef>.GetNamed("Plant_TreePoplar"), 1, 2);
        var adopted = Designate(scene, wanted, DesignationDefOf.HarvestPlant);
        _ = Designate(scene, other, DesignationDefOf.HarvestPlant);
        var log = ManagerScene.NewLog(job);

        job.AddRelevantGameDesignations(log);
        job.AddRelevantGameDesignations(log);

        Expect.AreEqual(1, job.Designations.Count);
        Expect.IsTrue(job.Designations.Contains(adopted));
        ExpectAdoptedOnce(log, job, adopted);
    }

    // Forestry clear-cut areas

    private static (
        ManagerJob_Forestry Job,
        Plant Allowed,
        Plant Disallowed,
        Plant Designated,
        Plant Farmed,
        Plant Potted,
        Area Area
    ) ClearCutScene(ManagerScene scene)
    {
        var job = NewForestry(scene);
        job.Type = ManagerJob_Forestry.ForestryJobType.ClearArea;
        var allowed = Grown(scene, Oak, 0, 3);
        var disallowed = Grown(scene, DefDatabase<ThingDef>.GetNamed("Plant_TreePoplar"), 1, 3);
        var designated = Grown(scene, Oak, 2, 3);
        var farmed = Grown(scene, Oak, 3, 3);
        var potted = Grown(scene, Oak, 4, 3);
        _ = Designate(scene, designated, DesignationDefOf.CutPlant);
        _ = scene.AddGrowingZone("CMRTest-clear-grow", [farmed.Position]);
        _ = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("HydroponicsBasin"),
            potted.Position
        );
        var area = scene.AddArea(
            "CMRTest-clear-cut",
            new[] { allowed, disallowed, designated, farmed, potted }.Select(p => p.Position)
        );
        _ = job.ClearAreas.Add(area);
        return (job, allowed, disallowed, designated, farmed, potted, area);
    }

    [Test]
    public static void ClearCutPlansOnlyPlantsThatPassEveryCheck()
    {
        using var scene = new ManagerScene();
        var (job, allowed, _, _, _, _, area) = ClearCutScene(scene);
        var data = new ManagerJob_Forestry.ForestryWorkData();

        ManagerScene.RunToCompletion(
            job.PlanClearAreaDesignations(ManagerScene.NewLog(job), area, data)
        );

        Expect.AreEqual(1, data.ClearAreaDesignationsToAdd.Count);
        Expect.ReferencesAreEqual(allowed, data.ClearAreaDesignationsToAdd[0].Target);
    }

    [Test]
    public static void ClearCutWithNothingToCutLogsNoValidTargets()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var area = scene.AddArea("CMRTest-clear-empty", [Slot(scene, 0, 3)]);
        var log = new ManagerLog(job) { _workDone = false };
        var data = new ManagerJob_Forestry.ForestryWorkData();

        ManagerScene.RunToCompletion(job.PlanClearAreaDesignations(log, area, data));

        Expect.IsEmpty(data.ClearAreaDesignationsToAdd);
        Expect.AreEqual(
            LanguageData
                .Logs.NoValidTargets(LanguageData.Foraging.Logs.Plants, job.Def.label)
                .Resolve(),
            log.Details.Single().Text
        );
    }

    [Test]
    public static void ClearCutPausesPerAllowedPlantRatherThanPerCellOfTheArea()
    {
        using var scene = new ManagerScene();
        var (job, allowed, _, _, _, _, _) = ClearCutScene(scene);
        var area = scene.AddArea("CMRTest-clear-map", scene.Map.AllCells);
        var allowedPlants = scene.Map.listerThings.ThingsOfDef(Oak).Count;
        var operationsPerTick = ColonyManagerReduxMod.Settings.OperationsPerTick;
        var data = new ManagerJob_Forestry.ForestryWorkData();

        var pauses = job.PlanClearAreaDesignations(ManagerScene.NewLog(job), area, data).Count();

        Expect.IsTrue(
            pauses <= allowedPlants / operationsPerTick,
            $"Paused {pauses} times for {allowedPlants} allowed plants in {area.TrueCount} cells."
        );
        Expect.IsTrue(data.ClearAreaDesignationsToAdd.Any(d => d.Target == allowed));
    }

    [Test]
    public static void ClearCutSkipsPlantsDestroyedWhileThePlanIsPaused()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(() => settings.OperationsPerTick, v => settings.OperationsPerTick = v, 1);
        var job = NewForestry(scene);
        var trees = new[] { Grown(scene, Oak, 0, 3), Grown(scene, Oak, 1, 3) };
        var area = scene.AddArea("CMRTest-clear-destroyed", trees.Select(t => t.Position));
        var data = new ManagerJob_Forestry.ForestryWorkData();

        using var planning = job.PlanClearAreaDesignations(ManagerScene.NewLog(job), area, data)
            .GetEnumerator();
        Expect.IsTrue(planning.MoveNext(), "The plan finished without pausing.");
        var planned = data.ClearAreaDesignationsToAdd.Single().Target;
        trees.Single(t => t != planned).Destroy();
        while (planning.MoveNext()) { }

        Expect.AreEqual(1, data.ClearAreaDesignationsToAdd.Count);
        Expect.ReferencesAreEqual(planned, data.ClearAreaDesignationsToAdd[0].Target);
    }

    [Test]
    public static void ClearCutPassDesignatesTheTreeForCutting()
    {
        using var scene = new ManagerScene();
        var (job, allowed, disallowed, _, farmed, potted, _) = ClearCutScene(scene);

        scene.RunJob(job);

        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(allowed, DesignationDefOf.CutPlant)
        );
        Expect.AreEqual(0, GameDesignations(scene, DesignationDefOf.HarvestPlant));
        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(disallowed, DesignationDefOf.CutPlant)
        );
        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(farmed, DesignationDefOf.CutPlant)
        );
        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(potted, DesignationDefOf.CutPlant)
        );
    }

    // Execute-reduce re-validation. Removing a designation that is already gone logs a warning,
    // which fails the test.

    [Test]
    public static void HuntingExecuteReduceSkipsADesignationRemovedSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var designation = Designate(scene, WildPrey(scene, 0), DesignationDefOf.Hunt);
        job.AddDesignation(designation, false);
        var log = ManagerScene.NewLog(job);
        var workDone = new Boxed<bool>();
        designation.Delete();

        ManagerScene.RunToCompletion(
            job.ExecuteReduceDesignations(
                log,
                new ManagerJob_Hunting.HuntingWorkData
                {
                    DesignationsToRemove = [(designation, 10, 10)],
                },
                workDone
            )
        );

        Expect.IsEmpty(job.Designations);
        Expect.IsFalse(workDone.Value);
    }

    [Test]
    public static void MiningExecuteReduceSkipsADesignationRemovedSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var vein = scene.SpawnThing(SceneJobs.SteelVein, scene.Cells(1, 1, 20, 10).First());
        var designation = new Designation(vein.Position, DesignationDefOf.Mine);
        scene.Map.designationManager.AddDesignation(designation);
        var log = ManagerScene.NewLog(job);
        var workDone = new Boxed<bool>();
        designation.Delete();

        ManagerScene.RunToCompletion(
            job.ExecuteReduceDesignations(
                log,
                new ManagerJob_Mining.MiningWorkData
                {
                    MineDesignationsToRemove = [(designation, 10, 10)],
                },
                workDone
            )
        );

        Expect.IsFalse(workDone.Value);
        Expect.IsEmpty(log.Details);
    }

    // Execute-add re-validation

    private static void ExecuteHuntingAdd(ManagerJob_Hunting job, Pawn animal, ManagerLog log) =>
        ManagerScene.RunToCompletion(
            job.ExecuteAddDesignations(
                log,
                new ManagerJob_Hunting.HuntingWorkData { DesignationsToAdd = [(animal, 10, 10)] },
                new Boxed<bool>()
            )
        );

    private static void ExecuteForagingAdd(ManagerJob_Foraging job, Plant plant, ManagerLog log) =>
        ManagerScene.RunToCompletion(
            job.ExecuteAddDesignationsCore(
                log,
                new ManagerJob_Foraging.ForagingWorkData { DesignationsToAdd = [(plant, 10, 10)] },
                100,
                1,
                new Boxed<bool>()
            )
        );

    private static void ExecuteForestryAdd(ManagerJob_Forestry job, Plant tree, ManagerLog log) =>
        ManagerScene.RunToCompletion(
            job.ExecuteAddDesignations(
                log,
                new ManagerJob_Forestry.ForestryWorkData { DesignationsToAdd = [(tree, 10, 10)] },
                new Boxed<bool>()
            )
        );

    [Test]
    public static void HuntingExecuteAddSkipsAnimalDespawnedSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var animal = WildPrey(scene, 0);
        var log = ManagerScene.NewLog(job);
        animal.DeSpawn();

        ExecuteHuntingAdd(job, animal, log);

        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(log.Details);
        animal.Destroy();
    }

    [Test]
    public static void HuntingExecuteAddSkipsAnimalKilledSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var animal = WildPrey(scene, 0);
        var log = ManagerScene.NewLog(job);
        animal.Kill(null);
        animal.Corpse.Destroy();

        ExecuteHuntingAdd(job, animal, log);

        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(log.Details);
    }

    [Test]
    public static void HuntingExecuteAddSkipsAnimalAlreadyDesignatedForHunting()
    {
        using var scene = new ManagerScene();
        var job = NewHunting(scene);
        var animal = WildPrey(scene, 0);
        var log = ManagerScene.NewLog(job);
        _ = Designate(scene, animal, DesignationDefOf.Hunt);

        ExecuteHuntingAdd(job, animal, log);

        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(log.Details);
        Expect.AreEqual(1, GameDesignations(scene, DesignationDefOf.Hunt));
    }

    [Test]
    public static void ForagingExecuteAddSkipsPlantDespawnedSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var plant = Grown(scene, Bush, 0, 1);
        var log = ManagerScene.NewLog(job);
        plant.DeSpawn();

        ExecuteForagingAdd(job, plant, log);

        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(log.Details);
        plant.Destroy();
    }

    [Test]
    public static void ForagingExecuteAddSkipsPlantAlreadyDesignatedForHarvest()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var plant = Grown(scene, Bush, 0, 1);
        var log = ManagerScene.NewLog(job);
        _ = Designate(scene, plant, DesignationDefOf.HarvestPlant);

        ExecuteForagingAdd(job, plant, log);

        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(log.Details);
        Expect.AreEqual(1, GameDesignations(scene, DesignationDefOf.HarvestPlant));
    }

    [Test]
    public static void ForestryExecuteAddSkipsTreeDespawnedSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var tree = Grown(scene, Oak, 0, 2);
        var log = ManagerScene.NewLog(job);
        tree.DeSpawn();

        ExecuteForestryAdd(job, tree, log);

        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(log.Details);
        tree.Destroy();
    }

    [Test]
    public static void ForestryExecuteAddSkipsTreeAlreadyDesignatedForHarvest()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var tree = Grown(scene, Oak, 0, 2);
        var log = ManagerScene.NewLog(job);
        _ = Designate(scene, tree, DesignationDefOf.HarvestPlant);

        ExecuteForestryAdd(job, tree, log);

        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(log.Details);
        Expect.AreEqual(1, GameDesignations(scene, DesignationDefOf.HarvestPlant));
    }

    [Test]
    public static void ExecuteAddStillDesignatesAFreshSpawnedTarget()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var tree = Grown(scene, Oak, 0, 2);
        var log = ManagerScene.NewLog(job);

        ExecuteForestryAdd(job, tree, log);

        Expect.AreEqual(1, job.Designations.Count);
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(tree, DesignationDefOf.HarvestPlant)
        );
    }
}
