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

    // Toil chain

    [Test]
    public static void ManagingGoesToTheStationThenManagesThenMaybeRepeats()
    {
        using var scene = new ManagerScene();
        var (_, _, driver) = StartManagingAtASpot(scene);

        Expect.AreEqual(3, driver.toils.Count);
        Expect.AreEqual(ToilCompleteMode.Never, ManageToil(driver).defaultCompleteMode);
        Expect.AreEqual("JumpIf", JumpToil(driver).debugName);
    }

    // Fail condition

    [Test]
    public static void ManagingCarriesOnWhileThereIsANextJob()
    {
        using var scene = new ManagerScene();
        var (_, _, driver) = StartManagingAtASpot(scene);
        driver.phase = new JobDriverPhase.NotStarted();

        Expect.IsFalse(AnyGlobalFailConditionFails(driver));
    }

    [Test]
    public static void ManagingThatHasNotStartedFailsWithoutANextJob()
    {
        using var scene = new ManagerScene();
        var (job, _, driver) = StartManagingAtASpot(scene);
        driver.phase = new JobDriverPhase.NotStarted();

        job.IsSuspended = true;

        Expect.IsTrue(AnyGlobalFailConditionFails(driver));
    }

    [Test]
    public static void ManagingThatFoundNoWorkFailsWithoutANextJob()
    {
        using var scene = new ManagerScene();
        var (job, _, driver) = StartManagingAtASpot(scene);
        driver.phase = new JobDriverPhase.NoWorkFound();

        job.IsSuspended = true;

        Expect.IsTrue(AnyGlobalFailConditionFails(driver));
    }

    [Test]
    public static void ManagingThatIsGatheringCarriesOnWithoutANextJob()
    {
        using var scene = new ManagerScene();
        var (job, _, driver) = StartManagingAtASpot(scene);
        for (var tick = 0; tick < MaxTicks && driver.phase is not JobDriverPhase.Gathering; tick++)
        {
            driver.DriverTick();
        }
        Expect.IsTrue(
            driver.phase is JobDriverPhase.Gathering,
            $"The driver never started gathering; it is {driver.phase}."
        );

        job.IsSuspended = true;

        Expect.IsFalse(AnyGlobalFailConditionFails(driver));
    }

    // Repeating

    [Test]
    public static void ForcedManagingRepeatsWhileThereIsANextJob()
    {
        using var scene = new ManagerScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene);
        pawn.CurJob.playerForced = true;

        Expect.IsTrue(JumpsBackToManaging(driver));
    }

    [Test]
    public static void ForcedManagingStopsWithoutANextJob()
    {
        using var scene = new ManagerScene();
        var (job, pawn, driver) = StartManagingAtASpot(scene);
        pawn.CurJob.playerForced = true;

        job.IsSuspended = true;

        Expect.IsFalse(JumpsBackToManaging(driver));
    }

    [Test]
    public static void UnforcedManagingDoesNotRepeat()
    {
        using var scene = new ManagerScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene);
        pawn.CurJob.playerForced = false;

        Expect.IsFalse(JumpsBackToManaging(driver));
    }

    private static (
        TestManagerJobA Job,
        Pawn Pawn,
        JobDriver_ManagingAtManagingStation Driver
    ) StartManagingAtASpot(ManagerScene scene)
    {
        var job = scene.AddJob<TestManagerJobA>();
        job.Untouch();
        var spot = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("CMR_ManagingSpot"),
            scene.Cells(1, 1, -12, 4).First()
        );
        var pawn = scene.SpawnManagingColonist(spot.InteractionCell);
        WorkGiverManageSceneTests.StartManaging(pawn, spot);
        Expect.IsNotNull(scene.Manager.JobTracker.NextJob, "The scene has a next job.");
        return (job, pawn, (JobDriver_ManagingAtManagingStation)pawn.jobs.curDriver);
    }

    private static Toil ManageToil(JobDriver driver) => driver.toils[1];

    private static Toil JumpToil(JobDriver driver) => driver.toils[2];

    private static bool AnyGlobalFailConditionFails(JobDriver driver) =>
        driver.globalFailConditions.Any(c => c() == JobCondition.Incompletable);

    // Runs the jump toil's check with a marker in workDone, which the managing toil's start resets.
    private static bool JumpsBackToManaging(JobDriver_ManagingAtManagingStation driver)
    {
        const float Marker = 42f;
        driver.workDone = Marker;

        JumpToil(driver).initAction();

        var jumped = driver.workDone != Marker;
        if (jumped)
        {
            Expect.AreEqual(1, driver.CurToilIndex, "The jump landed on the managing toil.");
        }
        return jumped;
    }
}
