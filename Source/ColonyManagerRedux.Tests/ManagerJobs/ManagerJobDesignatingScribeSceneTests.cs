// ManagerJobDesignatingScribeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using Task = ColonyManagerRedux.Managers.ManagerJob_Mining.Task;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving and loading the Hunting, Forestry, Foraging and Mining jobs in the same-map mode (normal
/// saves), which keeps their areas by reference and their designations, and the template mode
/// (import/export), which finds their areas by label and drops their designations.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobDesignatingScribeSceneTests
{
    private const string LoadingVarsWarning = "during LoadingVars";

    private static readonly PawnKindDef Muffalo = DefDatabase<PawnKindDef>.GetNamed("Muffalo");
    private static readonly PawnKindDef Boomalope = DefDatabase<PawnKindDef>.GetNamed("Boomalope");
    private static readonly ThingDef Oak = DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");
    private static readonly ThingDef Poplar = DefDatabase<ThingDef>.GetNamed("Plant_TreePoplar");
    private static readonly ThingDef Berry = DefDatabase<ThingDef>.GetNamed("Plant_Berry");

    private static string Label() => "CMRTest-" + Guid.NewGuid().ToString("N");

    private static IntVec3 Slot(ManagerScene scene, int index) =>
        scene.Cells(1, 1, offsetX: index * 2).Single();

    private static T RoundTrip<T>(ManagerScene scene, T job, params ILoadReferenceable[] references)
        where T : ManagerJob =>
        (T)ScribeRoundTrip.RoundTripJobs(scene.Manager, [job], references).Single();

    private static T RoundTripAsTemplate<T>(ManagerScene scene, T job)
        where T : ManagerJob =>
        (T)ScribeRoundTrip.RoundTripJobsAsTemplate(scene.Manager, [job]).Single();

    /// <summary>
    /// Moves every threshold setting away from what a new job has, so a lost setting loads back
    /// as something else.
    /// </summary>
    private static void ChangeThreshold(Trigger_Threshold trigger)
    {
        trigger.TargetCount = 1234;
        trigger.Op = Trigger_Threshold.Ops.Equals;
        trigger.CountAllOnMap = !trigger.CountAllOnMap;
        trigger.CountInstalledBuildings = !trigger.CountInstalledBuildings;
        var def = trigger.ParentFilter.AllowedThingDefs.FirstOrDefault() ?? ThingDefOf.Steel;
        trigger.ThresholdFilter.SetAllow(def, !trigger.ThresholdFilter.Allows(def));
    }

    private static void ExpectSameThreshold(Trigger_Threshold expected, Trigger_Threshold actual)
    {
        Expect.AreEqual(expected.TargetCount, actual.TargetCount);
        Expect.AreEqual(expected.Op, actual.Op);
        Expect.AreEqual(expected.CountAllOnMap, actual.CountAllOnMap);
        Expect.AreEqual(expected.CountInstalledBuildings, actual.CountInstalledBuildings);
        Expect.That(
            () =>
                expected
                    .ThresholdFilter.AllowedThingDefs.ToHashSet()
                    .SetEquals(actual.ThresholdFilter.AllowedThingDefs),
            "The threshold filter's allowed things"
        );
    }

    private static void ExpectSet<T>(IEnumerable<T> expected, IEnumerable<T> actual, string what) =>
        Expect.That(
            () => expected.ToHashSet().SetEquals(actual),
            $"{what}: {string.Join(", ", actual)}"
        );

    // Locked to map

    private static void SetNewJobsLocked(ManagerScene scene, bool locked)
    {
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(
            () => settings.NewJobsShouldBeResourceLocked,
            v => settings.NewJobsShouldBeResourceLocked = v,
            locked
        );
    }

    /// <summary>
    /// Saves a new job, whose locks have the value of the mod setting for new jobs, and loads it
    /// after that setting has changed. A lock that equals the setting was once left out of the
    /// save, so it loaded as the setting's new value.
    /// </summary>
    private static T LoadNewJobAfterSettingChanged<T>(
        ManagerScene scene,
        string managerDefName,
        bool locked
    )
        where T : ManagerJob
    {
        SetNewJobsLocked(scene, locked);
        var job = scene.AddJob<T>(managerDefName);
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );

        SetNewJobsLocked(scene, !locked);
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));
        return (T)loaded.Jobs.Single();
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void HuntingJobKeepsItsLockWhenTheSettingForNewJobsChanges(bool locked)
    {
        using var scene = new ManagerScene();
        var loaded = LoadNewJobAfterSettingChanged<ManagerJob_Hunting>(
            scene,
            "CM_HuntingManager",
            locked
        );
        Expect.AreEqual(locked, loaded.AnimalsLockedToMap);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void ForestryJobKeepsItsLockWhenTheSettingForNewJobsChanges(bool locked)
    {
        using var scene = new ManagerScene();
        var loaded = LoadNewJobAfterSettingChanged<ManagerJob_Forestry>(
            scene,
            "CM_ForestryManager",
            locked
        );
        Expect.AreEqual(locked, loaded.PlantsLockedToMap);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void ForagingJobKeepsItsLockWhenTheSettingForNewJobsChanges(bool locked)
    {
        using var scene = new ManagerScene();
        var loaded = LoadNewJobAfterSettingChanged<ManagerJob_Foraging>(
            scene,
            "CM_ForagingManager",
            locked
        );
        Expect.AreEqual(locked, loaded.PlantsLockedToMap);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void MiningJobKeepsItsMineralLockWhenTheSettingForNewJobsChanges(bool locked)
    {
        using var scene = new ManagerScene();
        var loaded = LoadNewJobAfterSettingChanged<ManagerJob_Mining>(
            scene,
            "CM_MiningManager",
            locked
        );
        Expect.AreEqual(locked, loaded.MineralsLockedToMap);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void MiningJobKeepsItsBuildingLockWhenTheSettingForNewJobsChanges(bool locked)
    {
        using var scene = new ManagerScene();
        var loaded = LoadNewJobAfterSettingChanged<ManagerJob_Mining>(
            scene,
            "CM_MiningManager",
            locked
        );
        Expect.AreEqual(locked, loaded.BuildingsLockedToMap);
    }

    // Hunting

    private static ManagerJob_Hunting HuntingJob(ManagerScene scene, Area huntingGrounds)
    {
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        job.SyncFilterAndAllowed = false;
        job.Sync = Utilities.SyncDirection.FilterToAllowed;
        job.AnimalsLockedToMap = !job.AnimalsLockedToMap;
        job.AllowedAnimals.Clear();
        _ = job.AllowedAnimals.Add(Muffalo);
        job.TargetResource = ManagerJob_Hunting.HuntingTargetResource.Leather;
        job._allowedAnimalsLeather.Clear();
        _ = job._allowedAnimalsLeather.Add(Boomalope);
        job.UnforbidCorpses = false;
        job.UnforbidAllCorpses = false;
        job.UnforbidHumanCorpses = true;
        job.UseKillForMe = true;
        job.HuntingGrounds = huntingGrounds;
        job.InvertHuntingGrounds = true;
        ChangeThreshold(job.TriggerThreshold);
        return job;
    }

    private static void ExpectSameHuntingSettings(
        ManagerJob_Hunting expected,
        ManagerJob_Hunting actual
    )
    {
        Expect.AreEqual(ManagerJob_Hunting.HuntingTargetResource.Leather, actual.TargetResource);
        ExpectSet([Boomalope], actual._allowedAnimalsLeather, "The allowed leather animals");
        Expect.IsFalse(actual.SyncFilterAndAllowed);
        Expect.AreEqual(Utilities.SyncDirection.FilterToAllowed, actual.Sync);
        Expect.AreEqual(expected.AnimalsLockedToMap, actual.AnimalsLockedToMap);
        Expect.IsFalse(actual.UnforbidCorpses);
        Expect.IsFalse(actual.UnforbidAllCorpses);
        Expect.IsTrue(actual.UnforbidHumanCorpses);
        Expect.IsTrue(actual.UseKillForMe);
        Expect.ReferencesAreEqual(expected.HuntingGrounds, actual.HuntingGrounds);
        Expect.IsTrue(actual.InvertHuntingGrounds);
        ExpectSameThreshold(expected.TriggerThreshold, actual.TriggerThreshold);

        actual.TargetResource = ManagerJob_Hunting.HuntingTargetResource.Meat;
        ExpectSet([Muffalo], actual.AllowedAnimals, "The allowed meat animals");
    }

    [Test]
    public static void HuntingJobKeepsItsSettingsAreaAndDesignationsInASave()
    {
        using var scene = new ManagerScene();
        var area = scene.AddArea(Label());
        var job = HuntingJob(scene, area);
        var animal = scene.SpawnAnimal(Muffalo, Slot(scene, 0));
        var designation = new Designation(animal, DesignationDefOf.Hunt);
        job.AddDesignation(designation);

        var loaded = RoundTrip(scene, job, area, animal);

        ExpectSameHuntingSettings(job, loaded);
        Expect.ReferencesAreEqual(designation, loaded.Designations.Single());
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void HuntingTemplateFindsItsAreaByLabelAndDropsItsDesignations()
    {
        using var scene = new ManagerScene();
        var job = HuntingJob(scene, scene.AddArea(Label()));
        job.AddDesignation(
            new Designation(scene.SpawnAnimal(Muffalo, Slot(scene, 0)), DesignationDefOf.Hunt)
        );

        var loaded = RoundTripAsTemplate(scene, job);

        ExpectSameHuntingSettings(job, loaded);
        Expect.IsEmpty(loaded.Designations);
    }

    // Forestry

    private static ManagerJob_Forestry ForestryJob(
        ManagerScene scene,
        Area loggingArea,
        params Area[] clearAreas
    )
    {
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        job.SyncFilterAndAllowed = false;
        job.Sync = Utilities.SyncDirection.FilterToAllowed;
        job.PlantsLockedToMap = !job.PlantsLockedToMap;
        job.Type = ManagerJob_Forestry.ForestryJobType.ClearArea;
        job.AllowedTrees.Clear();
        _ = job.AllowedTrees.Add(Oak);
        _ = job.AllowedTrees.Add(Poplar);
        job.AllowSaplings = true;
        job.LoggingArea = loggingArea;
        job.InvertLoggingArea = true;
        job.ClearAreas = [.. clearAreas];
        ChangeThreshold(job.TriggerThreshold);
        return job;
    }

    private static void ExpectSameForestrySettings(
        ManagerJob_Forestry expected,
        ManagerJob_Forestry actual
    )
    {
        Expect.AreEqual(ManagerJob_Forestry.ForestryJobType.ClearArea, actual.Type);
        ExpectSet([Oak, Poplar], actual.AllowedTrees, "The allowed trees");
        Expect.IsFalse(actual.SyncFilterAndAllowed);
        Expect.AreEqual(Utilities.SyncDirection.FilterToAllowed, actual.Sync);
        Expect.AreEqual(expected.PlantsLockedToMap, actual.PlantsLockedToMap);
        Expect.IsTrue(actual.AllowSaplings);
        Expect.ReferencesAreEqual(expected.LoggingArea, actual.LoggingArea);
        Expect.IsTrue(actual.InvertLoggingArea);
        ExpectSet(expected.ClearAreas, actual.ClearAreas, "The clear areas");
        ExpectSameThreshold(expected.TriggerThreshold, actual.TriggerThreshold);
    }

    [Test]
    public static void ForestryJobKeepsItsSettingsAreasAndDesignationsInASave()
    {
        using var scene = new ManagerScene();
        var loggingArea = scene.AddArea(Label());
        var clearAreas = new[] { scene.AddArea(Label()), scene.AddArea(Label()) };
        var job = ForestryJob(scene, loggingArea, clearAreas);
        var tree = scene.SpawnThing(Oak, Slot(scene, 0));
        var designation = new Designation(tree, DesignationDefOf.HarvestPlant);
        job.AddDesignation(designation);

        var loaded = RoundTrip(scene, job, [loggingArea, .. clearAreas, tree]);

        ExpectSameForestrySettings(job, loaded);
        Expect.ReferencesAreEqual(designation, loaded.Designations.Single());
    }

    [Test]
    public static void ForestryJobDoesNotSaveDeletedClearAreas()
    {
        using var scene = new ManagerScene();
        var kept = scene.AddArea(Label());
        var deleted = scene.AddArea(Label());
        var job = ForestryJob(scene, kept, kept, deleted);
        // Area.Delete would also tell the job, which drops the area before the save gets to it.
        _ = scene.Map.areaManager.areas.Remove(deleted);

        var loaded = RoundTrip(scene, job, kept);

        ExpectSet([kept], loaded.ClearAreas, "The clear areas");
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void ForestryTemplateFindsItsAreasByLabelAndDropsItsDesignations()
    {
        using var scene = new ManagerScene();
        var job = ForestryJob(
            scene,
            scene.AddArea(Label()),
            scene.AddArea(Label()),
            scene.AddArea(Label())
        );
        job.AddDesignation(
            new Designation(scene.SpawnThing(Oak, Slot(scene, 0)), DesignationDefOf.HarvestPlant)
        );

        var loaded = RoundTripAsTemplate(scene, job);

        ExpectSameForestrySettings(job, loaded);
        Expect.IsEmpty(loaded.Designations);
    }

    // Foraging

    private static ManagerJob_Foraging ForagingJob(ManagerScene scene, Area foragingArea)
    {
        var job = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");
        job.SyncFilterAndAllowed = false;
        job.Sync = Utilities.SyncDirection.FilterToAllowed;
        job.PlantsLockedToMap = !job.PlantsLockedToMap;
        job.AllowedPlants.Clear();
        _ = job.AllowedPlants.Add(Berry);
        job.ForceFullyMature = !job.ForceFullyMature;
        job.ForagingArea = foragingArea;
        job.InvertForagingArea = true;
        ChangeThreshold(job.TriggerThreshold);
        return job;
    }

    private static void ExpectSameForagingSettings(
        ManagerJob_Foraging expected,
        ManagerJob_Foraging actual
    )
    {
        ExpectSet([Berry], actual.AllowedPlants, "The allowed plants");
        Expect.IsFalse(actual.SyncFilterAndAllowed);
        Expect.AreEqual(Utilities.SyncDirection.FilterToAllowed, actual.Sync);
        Expect.AreEqual(expected.PlantsLockedToMap, actual.PlantsLockedToMap);
        Expect.AreEqual(expected.ForceFullyMature, actual.ForceFullyMature);
        Expect.ReferencesAreEqual(expected.ForagingArea, actual.ForagingArea);
        Expect.IsTrue(actual.InvertForagingArea);
        ExpectSameThreshold(expected.TriggerThreshold, actual.TriggerThreshold);
    }

    [Test]
    public static void ForagingJobKeepsItsSettingsAreaAndDesignationsInASave()
    {
        using var scene = new ManagerScene();
        var area = scene.AddArea(Label());
        var job = ForagingJob(scene, area);
        var bush = scene.SpawnThing(Berry, Slot(scene, 0));
        var designation = new Designation(bush, DesignationDefOf.HarvestPlant);
        job.AddDesignation(designation);

        var loaded = RoundTrip(scene, job, area, bush);

        ExpectSameForagingSettings(job, loaded);
        Expect.ReferencesAreEqual(designation, loaded.Designations.Single());
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void ForagingTemplateFindsItsAreaByLabelAndDropsItsDesignations()
    {
        using var scene = new ManagerScene();
        var job = ForagingJob(scene, scene.AddArea(Label()));
        job.AddDesignation(
            new Designation(scene.SpawnThing(Berry, Slot(scene, 0)), DesignationDefOf.HarvestPlant)
        );

        var loaded = RoundTripAsTemplate(scene, job);

        ExpectSameForagingSettings(job, loaded);
        Expect.IsEmpty(loaded.Designations);
    }

    // Mining

    private static readonly List<Task> ChangedOrder =
    [
        Task.Mine,
        Task.HaulChunks,
        Task.DeconstructBuildings,
    ];

    private static ManagerJob_Mining MiningJob(ManagerScene scene, Area miningArea)
    {
        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");
        job.SyncFilterAndAllowed = false;
        job.Sync = Utilities.SyncDirection.FilterToAllowed;
        job.MineralsLockedToMap = !job.MineralsLockedToMap;
        job.BuildingsLockedToMap = !job.BuildingsLockedToMap;
        job.AllowedMinerals.Clear();
        _ = job.AllowedMinerals.Add(SceneJobs.SteelVein);
        job.AllowedBuildings.Clear();
        _ = job.AllowedBuildings.Add(ThingDefOf.Wall);
        job.CountChunkProducts = false;
        job.HaulMapChunks = false;
        job.HaulMinedChunks = false;
        job.DeconstructBuildings = true;
        job.DeconstructAncientDangerWhenFogged = true;
        job.CheckRoofSupport = false;
        job.CheckRoofSupportAdvanced = true;
        job.CheckRoomDivision = false;
        job.MineThickRoofs = false;
        job.AllowMining = false;
        job.TakeOwnershipOfMiningJobs = true;
        job.ControlDeepDrills = true;
        job.MiningArea = miningArea;
        job.InvertMiningArea = true;
        job.TaskPriorityOrder = [.. ChangedOrder];
        ChangeThreshold(job.TriggerThreshold);
        return job;
    }

    private static void ExpectSameMiningSettings(
        ManagerJob_Mining expected,
        ManagerJob_Mining actual
    )
    {
        ExpectSet([SceneJobs.SteelVein], actual.AllowedMinerals, "The allowed minerals");
        ExpectSet([ThingDefOf.Wall], actual.AllowedBuildings, "The allowed buildings");
        Expect.IsFalse(actual.SyncFilterAndAllowed);
        Expect.AreEqual(Utilities.SyncDirection.FilterToAllowed, actual.Sync);
        Expect.AreEqual(expected.MineralsLockedToMap, actual.MineralsLockedToMap);
        Expect.AreEqual(expected.BuildingsLockedToMap, actual.BuildingsLockedToMap);
        Expect.IsFalse(actual.CountChunkProducts);
        Expect.IsFalse(actual.HaulMapChunks);
        Expect.IsFalse(actual.HaulMinedChunks);
        Expect.IsTrue(actual.DeconstructBuildings);
        Expect.IsTrue(actual.DeconstructAncientDangerWhenFogged);
        Expect.IsFalse(actual.CheckRoofSupport);
        Expect.IsTrue(actual.CheckRoofSupportAdvanced);
        Expect.IsFalse(actual.CheckRoomDivision);
        Expect.IsFalse(actual.MineThickRoofs);
        Expect.IsFalse(actual.AllowMining);
        Expect.IsTrue(actual.TakeOwnershipOfMiningJobs);
        Expect.IsTrue(actual.ControlDeepDrills);
        Expect.ReferencesAreEqual(expected.MiningArea, actual.MiningArea);
        Expect.IsTrue(actual.InvertMiningArea);
        Expect.That(
            () => ChangedOrder.SequenceEqual(actual.TaskPriorityOrder),
            $"The task priority order: {string.Join(", ", actual.TaskPriorityOrder)}"
        );
        ExpectSameThreshold(expected.TriggerThreshold, actual.TriggerThreshold);
    }

    private static Designation AddMineDesignation(ManagerScene scene, ManagerJob_Mining job)
    {
        var cell = Slot(scene, 0);
        _ = scene.SpawnThing(SceneJobs.SteelVein, cell);
        var designation = new Designation(new LocalTargetInfo(cell), DesignationDefOf.Mine);
        scene.Map.designationManager.AddDesignation(designation);
        job._designations.Add(designation);
        return designation;
    }

    [Test]
    public static void MiningJobKeepsItsSettingsAreaAndDesignationsInASave()
    {
        using var scene = new ManagerScene();
        var area = scene.AddArea(Label());
        var job = MiningJob(scene, area);
        var designation = AddMineDesignation(scene, job);

        var loaded = RoundTrip(scene, job, area);

        ExpectSameMiningSettings(job, loaded);
        Expect.ReferencesAreEqual(designation, loaded.Designations.Single());
    }

    /// <summary>
    /// The direction of the synchronization was once left out of the save, so turning on
    /// deconstruction after loading allowed no buildings.
    /// </summary>
    [Test]
    public static void MiningJobSyncedFromTheFilterAllowsBuildingsWhenDeconstructionIsTurnedOnAfterLoading()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        job.BuildingsLockedToMap = false;
        job.DeconstructBuildings = false;
        job.SyncFilterAndAllowed = true;
        job.Sync = Utilities.SyncDirection.FilterToAllowed;
        job.TriggerThreshold.ThresholdFilter.SetAllow(ThingDefOf.Steel, true);
        job.AllowedBuildings.Clear();
        var steelBuilding = job.AllDeconstructibleBuildings.First(b =>
            ManagerJob_Mining.GetMaterialsInBuilding(b).Contains(ThingDefOf.Steel)
        );

        var loaded = RoundTrip(scene, job);
        Expect.IsEmpty(loaded.AllowedBuildings);
        loaded.DeconstructBuildings = true;

        Expect.IsTrue(loaded.AllowedBuildings.Contains(steelBuilding));
    }

    [Test]
    public static void MiningJobCleansUpItsMiningMarksAfterLoadingASave()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        job.TakeOwnershipOfMiningJobs = false;
        job.ControlDeepDrills = false;
        var vein = scene.SpawnThing(SceneJobs.SteelVein, Slot(scene, 0));
        job.AddDesignation(new Designation(vein, DesignationDefOf.Mine));

        var loaded = RoundTrip(scene, job, vein);
        loaded.CleanUp(null);

        Expect.IsNull(
            scene.Map.designationManager.DesignationAt(vein.Position, DesignationDefOf.Mine)
        );
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void MiningTemplateFindsItsAreaByLabelAndDropsItsDesignations()
    {
        using var scene = new ManagerScene();
        var job = MiningJob(scene, scene.AddArea(Label()));
        _ = AddMineDesignation(scene, job);

        var loaded = RoundTripAsTemplate(scene, job);

        ExpectSameMiningSettings(job, loaded);
        Expect.IsEmpty(loaded.Designations);
    }
}
