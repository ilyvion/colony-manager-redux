// ManagerJobDesignatingSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The designation bookkeeping Hunting, Foraging and Forestry share.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobDesignatingSceneTests
{
    private static IntVec3 Cell(ManagerScene scene) => scene.Cells(1, 1, -60, -40).First();

    private static void ExpectThinglessDesignationPlannedForAreaCleanup(
        ManagerScene scene,
        Func<Designation, List<Designation>> addAndPlan,
        DesignationDef def
    )
    {
        var thingless = new Designation(Cell(scene), def);

        var planned = addAndPlan(thingless);

        Expect.That(() => planned.Contains(thingless));
    }

    [Test]
    public static void HuntingWithoutAnAreaPlansRemovingDesignationsWithoutAThing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        job.HuntingGrounds = null;
        job.InvertHuntingGrounds = false;

        ExpectThinglessDesignationPlannedForAreaCleanup(
            scene,
            des =>
            {
                job.AddDesignation(des, addToGame: false);
                return job.PlanAreaCleanupDesignations();
            },
            DesignationDefOf.Hunt
        );
    }

    [Test]
    public static void ForagingWithoutAnAreaPlansRemovingDesignationsWithoutAThing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");
        job.ForagingArea = null;
        job.InvertForagingArea = false;

        ExpectThinglessDesignationPlannedForAreaCleanup(
            scene,
            des =>
            {
                job.AddDesignation(des, addToGame: false);
                return job.PlanAreaCleanupDesignations();
            },
            DesignationDefOf.HarvestPlant
        );
    }

    [Test]
    public static void ForestryWithoutAnAreaPlansRemovingDesignationsWithoutAThing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        job.LoggingArea = null;
        job.InvertLoggingArea = false;

        ExpectThinglessDesignationPlannedForAreaCleanup(
            scene,
            des =>
            {
                job.AddDesignation(des, addToGame: false);
                return job.PlanAreaCleanupDesignations();
            },
            DesignationDefOf.HarvestPlant
        );
    }
}
