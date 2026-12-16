// JobDriverManagingAtManagingStationSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using Verse.AI;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="JobDriver_ManagingAtManagingStation"/> driven by a spawned pawn, with the
/// <see cref="MultiTickCoroutineManager"/> pumped by hand.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class JobDriverManagingAtManagingStationSceneTests
{
    private const int MaxTicks = 1000;

    [Test]
    public static void InterruptingBeforeTheExecutePhaseRunsResetsRunningFlag()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.Work;
        job.Untouch();
        var spot = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("CMR_ManagingSpot"),
            scene.Cells(1, 1, -12, 4).First()
        );
        var pawn = scene.SpawnManagingColonist(spot.InteractionCell);
        WorkGiverManageSceneTests.StartManaging(pawn, spot);
        var driver = (JobDriver_ManagingAtManagingStation)pawn.jobs.curDriver;
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();

        for (var tick = 0; tick < MaxTicks && driver.phase is not JobDriverPhase.Gathering; tick++)
        {
            driver.DriverTick();
        }
        if (driver.phase is not JobDriverPhase.Gathering gathering)
        {
            Expect.IsTrue(false, $"The driver never started gathering; it is {driver.phase}.");
            return;
        }
        for (var tick = 0; tick < MaxTicks && !gathering.Handle.IsCompleted; tick++)
        {
            coroutines.GameComponentTick();
        }
        Expect.IsTrue(gathering.Handle.IsCompleted, "The gather phase completed.");

        driver.workDone = driver.workNeeded;
        driver.DriverTick();
        if (driver.phase is not JobDriverPhase.Executing executing)
        {
            Expect.IsTrue(false, $"The driver never started executing; it is {driver.phase}.");
            return;
        }
        Expect.IsFalse(executing.Handle.IsStarted, "The execute phase hasn't run yet.");

        pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);

        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
        Expect.AreEqual(0, job.ExecuteCount);
    }
}
