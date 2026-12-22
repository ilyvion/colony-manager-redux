// WorkGiverManageSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using Verse.AI;
using static ColonyManagerRedux.WorkGiver_Manage;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The verbose log trace of <see cref="WorkGiver_Manage.HasJobOnThing"/>.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class WorkGiverManageSceneTests
{
    [Test]
    public static void EvaluatedReasonIsLoggedWithVerboseLoggingOn()
    {
        using var scene = new ManagerScene();
        var cells = scene.Cells(2, 1).ToList();
        var pawn = scene.SpawnColonist(cells[0]);
        var thing = scene.SpawnThing(ThingDefOf.Steel, cells[1]);

        var hasJob = false;
        var log = LogCapture.Run(
            true,
            Prefs.DevMode,
            () => hasJob = new WorkGiver_Manage().HasJobOnThing(pawn, thing, false)
        );

        Expect.IsFalse(hasJob);
        LogCapture.ExpectTracedAsVerbose(
            log,
            [
                $"WorkGiver_Manage: {pawn.LabelShort} at {thing.ThingID} -> {ManageBlockReason.NotAStation}",
            ]
        );
    }

    [Test]
    public static void NothingIsLoggedWithVerboseLoggingOff()
    {
        using var scene = new ManagerScene();
        var cells = scene.Cells(2, 1).ToList();
        var pawn = scene.SpawnColonist(cells[0]);
        var thing = scene.SpawnThing(ThingDefOf.Steel, cells[1]);

        var log = LogCapture.Run(
            false,
            Prefs.DevMode,
            () => _ = new WorkGiver_Manage().HasJobOnThing(pawn, thing, false)
        );

        LogCapture.ExpectNotTraced(log, [$" at {thing.ThingID} -> "]);
    }

    [Test]
    public static void APawnAlreadyManagingBlocksOtherPawnsAtOtherStations()
    {
        using var scene = new ManagerScene();
        var (managing, other, firstSpot, secondSpot) = TwoPawnsAndTwoSpots(scene);
        var workGiver = new WorkGiver_Manage();
        Expect.IsTrue(
            workGiver.HasJobOnThing(other, secondSpot, false),
            "The second pawn can manage while nobody else is."
        );

        StartManaging(managing, firstSpot);

        Expect.IsFalse(workGiver.HasJobOnThing(other, secondSpot, false));
        Expect.IsFalse(workGiver.HasJobOnThing(other, secondSpot, true));
    }

    [Test]
    public static void ThePawnAlreadyManagingCanKeepManaging()
    {
        using var scene = new ManagerScene();
        var (managing, _, firstSpot, _) = TwoPawnsAndTwoSpots(scene);

        StartManaging(managing, firstSpot);

        Expect.IsTrue(new WorkGiver_Manage().HasJobOnThing(managing, firstSpot, true));
    }

    [Test]
    public static void APausedRunCanBeContinuedEvenIfNoJobIsDue()
    {
        using var scene = new ManagerScene();
        var (pawn, _, spot, _) = TwoPawnsAndTwoSpots(scene);
        var tracker = scene.Manager.JobTracker;
        tracker.ContinueOrStartRun(mayExecute: true)!.Pause();
        tracker.JobList.Single().Touch();
        Expect.IsNull(tracker.NextJob, "No job is due.");

        Expect.IsTrue(new WorkGiver_Manage().HasJobOnThing(pawn, spot, false));
    }

    internal static (
        Pawn Managing,
        Pawn Other,
        Thing FirstSpot,
        Thing SecondSpot
    ) TwoPawnsAndTwoSpots(ManagerScene scene)
    {
        scene.AddJob<TestManagerJobA>().Untouch();
        var spotDef = DefDatabase<ThingDef>.GetNamed("CMR_ManagingSpot");
        var firstSpot = scene.SpawnBuilding(spotDef, scene.Cells(1, 1, -12, 4).First());
        var secondSpot = scene.SpawnBuilding(spotDef, scene.Cells(1, 1, -6, 4).First());
        var cells = scene.Cells(2, 1).ToList();
        return (
            scene.SpawnManagingColonist(cells[0]),
            scene.SpawnManagingColonist(cells[1]),
            firstSpot,
            secondSpot
        );
    }

    internal static void StartManaging(Pawn pawn, Thing station)
    {
        pawn.jobs.StartJob(
            JobMaker.MakeJob(ManagerJobDefOf.ManagingAtManagingStation, station),
            JobCondition.InterruptForced
        );
        Expect.AreEqual(ManagerJobDefOf.ManagingAtManagingStation, pawn.CurJobDef);
    }
}
