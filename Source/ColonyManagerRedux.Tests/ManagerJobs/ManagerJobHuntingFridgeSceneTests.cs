// ManagerJobHuntingFridgeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// How <see cref="ManagerJob_Hunting"/>'s threshold counts meat kept in [sbz] Fridge's storage
/// buildings, including its wall fridges, which are built over a wall cell. Runs through the
/// <c>SbzFridge</c> test plan.
/// </summary>
[TestFixture(TestType.Playing)]
[LoadIfModsActive("sbz.NeatStorageFridge")]
internal sealed class ManagerJobHuntingFridgeSceneTests
{
    private static readonly ThingDef ChickenMeat = PawnKindDef.Named("Chicken").race.race.meatDef;

    private const int StackCount = 75;

    private static ManagerJob_Hunting NewJob(ManagerScene scene, IntVec3 colonistCell)
    {
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        job.ShouldCheckReachable = false;
        job.TargetResource = ManagerJob_Hunting.HuntingTargetResource.Meat;
        job.TriggerThreshold.ThresholdFilter.SetDisallowAll();
        job.TriggerThreshold.ThresholdFilter.SetAllow(ChickenMeat, true);
        job.TriggerThreshold.Op = Trigger_Threshold.Ops.LowerThan;
        job.TriggerThreshold.TargetCount = 100000;
        _ = scene.SpawnColonist(colonistCell);
        return job;
    }

    /// <summary>
    /// Builds a closed 5x5 ring of walls and returns the cell in the middle of its north side.
    /// </summary>
    private static IntVec3 BuildWalledRoom(ManagerScene scene)
    {
        var cells = scene.Cells(5, 5, offsetX: -30, offsetZ: 20).ToList();
        var minX = cells.Min(c => c.x);
        var maxX = cells.Max(c => c.x);
        var minZ = cells.Min(c => c.z);
        var maxZ = cells.Max(c => c.z);
        foreach (var cell in cells)
        {
            if (cell.x == minX || cell.x == maxX || cell.z == minZ || cell.z == maxZ)
            {
                _ = scene.SpawnBuilding(ThingDefOf.Wall, cell);
            }
        }
        return new IntVec3((minX + maxX) / 2, 0, maxZ);
    }

    private static int CurrentCount(ManagerScene scene, ManagerJob_Hunting job, bool countAllOnMap)
    {
        job.TriggerThreshold.CountAllOnMap = countAllOnMap;
        scene.Map.resourceCounter.UpdateResourceCounts();
        return job.TriggerThreshold.GetCurrentCount(cached: false);
    }

    private static void ExpectFridgeMeatCounted(
        ManagerScene scene,
        ManagerJob_Hunting job,
        Building fridge
    )
    {
        var before = CurrentCount(scene, job, countAllOnMap: false);
        var beforeAllOnMap = CurrentCount(scene, job, countAllOnMap: true);

        _ = scene.SpawnThing(ChickenMeat, fridge.Position, StackCount);
        _ = scene.SpawnThing(ChickenMeat, fridge.Position, StackCount);
        Expect.IsTrue(
            fridge.Position.GetSlotGroup(scene.Map)?.parent == fridge,
            "The meat should be in the fridge's slot group."
        );

        Expect.AreEqual(
            before + (2 * StackCount),
            CurrentCount(scene, job, countAllOnMap: false),
            "Meat in the fridge should count towards the threshold."
        );
        Expect.AreEqual(
            beforeAllOnMap + (2 * StackCount),
            CurrentCount(scene, job, countAllOnMap: true),
            "Meat in the fridge should count towards the threshold with 'Count all on map'."
        );
    }

    [Test]
    public static void MeatInWallFridgeBuiltOverAWallCountsTowardsTheThreshold()
    {
        using var scene = new ManagerScene();
        var wallCell = BuildWalledRoom(scene);
        var job = NewJob(scene, wallCell + new IntVec3(0, 0, 2));

        var fridge = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("sbz_SingleWallFridge"),
            wallCell
        );
        Expect.IsTrue(
            wallCell.GetEdifice(scene.Map) == fridge,
            "The wall fridge should have replaced the wall."
        );

        ExpectFridgeMeatCounted(scene, job, fridge);
    }

    [Test]
    public static void MeatInFloorFridgeCountsTowardsTheThreshold()
    {
        using var scene = new ManagerScene();
        var cell = scene.Cells(1, 1, offsetX: -30, offsetZ: 30).First();
        var job = NewJob(scene, cell + new IntVec3(2, 0, 0));

        var fridge = scene.SpawnBuilding(DefDatabase<ThingDef>.GetNamed("sbz_Fridge"), cell);

        ExpectFridgeMeatCounted(scene, job, fridge);
    }
}
