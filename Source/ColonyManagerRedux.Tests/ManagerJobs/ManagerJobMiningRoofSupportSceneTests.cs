// ManagerJobMiningRoofSupportSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Mining;
using MiningTask = ColonyManagerRedux.Managers.ManagerJob_Mining.Task;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The advanced roof support check of <see cref="ManagerJob_Mining"/> when several rocks or
/// buildings hold up the same roof and some of them are planned or designated to go.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobMiningRoofSupportSceneTests
{
    private static ThingDef SteelVein => DefDatabase<ThingDef>.GetNamed("MineableSteel");

    // Neighbouring slots are close enough to hold up the same roof.
    private static IntVec3 Slot(ManagerScene scene, int i) =>
        scene.Cells(1, 1, 60 + (i * 3), -30).First();

    private static IntVec3 RoofedCell(ManagerScene scene) => Slot(scene, 0) + IntVec3.East;

    private static ManagerJob_Mining NewJob(ManagerScene scene)
    {
        var job = scene.AddMiningJob();
        job.DeconstructBuildings = true;
        job.CheckRoofSupport = true;
        job.CheckRoofSupportAdvanced = true;
        return job;
    }

    private static Mineable Vein(ManagerScene scene, int slot) =>
        (Mineable)scene.SpawnThing(SteelVein, Slot(scene, slot));

    private static Building Wall(ManagerScene scene, int slot) =>
        (Building)scene.SpawnThing(ThingDefOf.Wall, Slot(scene, slot), stuff: ThingDefOf.Steel);

    private static void Designate(ManagerScene scene, Thing thing, DesignationDef def) =>
        scene.Map.designationManager.AddDesignation(new Designation(thing, def));

    // The roof goes before the scene destroys what holds it up, so that it doesn't collapse.
    private static void WithRoof(ManagerScene scene, Action action)
    {
        var cell = RoofedCell(scene);
        var roofGrid = scene.Map.roofGrid;
        var previousRoof = roofGrid.RoofAt(cell);
        roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
        try
        {
            action();
        }
        finally
        {
            roofGrid.SetRoof(cell, previousRoof);
        }
    }

    // Planning

    [Test]
    public static void MineLeavesOneOfTwoVeinsHoldingUpTheSameRoof()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        _ = Vein(scene, 0);
        _ = Vein(scene, 1);
        var data = new MiningWorkData();

        WithRoof(
            scene,
            () => ManagerScene.RunToCompletion(job.PlanMineResources(new Boxed<int>(0), data))
        );

        Expect.AreEqual(1, data.DesignationsToAdd.Count);
    }

    [Test]
    public static void MinePlansBothVeinsWhenAnotherHolderKeepsTheRoofUp()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        _ = Vein(scene, 0);
        _ = Vein(scene, 1);
        _ = Wall(scene, 2);
        var data = new MiningWorkData();

        WithRoof(
            scene,
            () => ManagerScene.RunToCompletion(job.PlanMineResources(new Boxed<int>(0), data))
        );

        Expect.AreEqual(2, data.DesignationsToAdd.Count);
    }

    [Test]
    public static void DeconstructLeavesOneOfTwoWallsHoldingUpTheSameRoof()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        _ = Wall(scene, 0);
        _ = Wall(scene, 1);
        var data = new MiningWorkData();

        WithRoof(
            scene,
            () =>
                ManagerScene.RunToCompletion(
                    job.PlanDeconstructBuildings(ManagerScene.NewLog(job), new Boxed<int>(0), data)
                )
        );

        Expect.AreEqual(1, data.DesignationsToAdd.Count);
    }

    private static void ExpectOneOfVeinAndWallDesignated(
        List<MiningTask> taskOrder,
        DesignationDef expected
    )
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        job.TaskPriorityOrder = taskOrder;
        _ = Vein(scene, 0);
        _ = Wall(scene, 1);

        WithRoof(scene, () => scene.RunJob(job));

        Expect.AreEqual(1, job.Designations.Count);
        Expect.AreEqual(expected, job.Designations[0].def);
    }

    [Test]
    public static void WallIsLeftWhenTheVeinHoldingUpTheSameRoofIsMinedInTheSameRun() =>
        ExpectOneOfVeinAndWallDesignated(
            [MiningTask.Mine, MiningTask.DeconstructBuildings, MiningTask.HaulChunks],
            DesignationDefOf.Mine
        );

    [Test]
    public static void VeinIsLeftWhenTheWallHoldingUpTheSameRoofIsDeconstructedInTheSameRun() =>
        ExpectOneOfVeinAndWallDesignated(
            [MiningTask.DeconstructBuildings, MiningTask.Mine, MiningTask.HaulChunks],
            DesignationDefOf.Deconstruct
        );

    // Executing

    [Test]
    public static void ExecuteSkipsAVeinThatBecameTheOnlySupportSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var planned = Vein(scene, 0);
        var other = Vein(scene, 1);
        var data = new MiningWorkData
        {
            Kind = MiningWorkKind.AddDesignations,
            DesignationsToAdd = [(planned, DesignationDefOf.Mine, 10, 10)],
        };
        Designate(scene, other, DesignationDefOf.Mine);

        WithRoof(
            scene,
            () =>
                ManagerScene.RunToCompletion(
                    job.ExecuteAddDesignations(ManagerScene.NewLog(job), data, new Boxed<bool>())
                )
        );

        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void ExecuteSkipsAWallThatBecameTheOnlySupportSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var planned = Wall(scene, 0);
        var other = Wall(scene, 1);
        var data = new MiningWorkData
        {
            Kind = MiningWorkKind.AddDesignations,
            DesignationsToAdd = [(planned, DesignationDefOf.Deconstruct, 10, 10)],
        };
        Designate(scene, other, DesignationDefOf.Deconstruct);

        WithRoof(
            scene,
            () =>
                ManagerScene.RunToCompletion(
                    job.ExecuteAddDesignations(ManagerScene.NewLog(job), data, new Boxed<bool>())
                )
        );

        Expect.IsEmpty(job.Designations);
    }

    // The check itself

    [Test]
    public static void VeinDesignatedForMiningDoesNotCountAsSupport()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var vein = Vein(scene, 0);
        Designate(scene, Vein(scene, 1), DesignationDefOf.Mine);

        WithRoof(scene, () => Expect.IsTrue(job.IsARoofSupport_Advanced(vein)));
    }

    [Test]
    public static void SupportDesignatedSinceTheLastCheckNoLongerCounts()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var vein = Vein(scene, 0);
        var wall = Wall(scene, 1);

        WithRoof(
            scene,
            () =>
            {
                Expect.IsFalse(job.IsARoofSupport_Advanced(vein), "The wall holds the roof too.");

                Designate(scene, wall, DesignationDefOf.Deconstruct);

                Expect.IsTrue(job.IsARoofSupport_Advanced(vein), "Only the vein is left.");
            }
        );
    }

    [Test]
    public static void BuildingDoesNotCountItsOwnOtherCellsAsSupport()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var door = (Building)
            scene.SpawnThing(ThingDef.Named("OrnateDoor"), Slot(scene, 1), stuff: ThingDefOf.Steel);
        Expect.AreEqual(2, door.OccupiedRect().Area);

        WithRoof(scene, () => Expect.IsTrue(job.IsARoofSupport_Advanced(door)));
    }

    [Test]
    public static void BuildingThatHoldsNoRoofIsNotASupport()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var building = (Building)
            scene.SpawnThing(ThingDef.Named("Stool"), Slot(scene, 2), stuff: ThingDefOf.Steel);
        Expect.IsFalse(building.def.holdsRoof, "Precondition: it holds no roof.");
        Designate(scene, Vein(scene, 0), DesignationDefOf.Mine);

        WithRoof(scene, () => Expect.IsFalse(job.IsARoofSupport_Advanced(building)));
    }
}
