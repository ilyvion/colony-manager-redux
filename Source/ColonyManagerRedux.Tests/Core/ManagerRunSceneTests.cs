// ManagerRunSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Pausing, continuing and cancelling a <see cref="ManagerRun"/> through its
/// <see cref="JobTracker"/>, with the coroutines pumped by hand.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerRunSceneTests
{
    private static void PumpCoroutines()
    {
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
        for (var i = 0; i < 10; i++)
        {
            coroutines.GameComponentTick();
        }
    }

    // A run paused in the middle of gathering for a job that waits there.
    private static (TestManagerJobA Job, ManagerRun Run) PausedRun(ManagerScene scene)
    {
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        var run = StartRun(scene);
        PumpCoroutines();
        Expect.AreEqual(1, job.GatherCount, "The run is gathering.");
        Expect.IsTrue(scene.Manager.JobTracker.IsRunningJobs);

        run.Pause();

        Expect.IsTrue(run.IsPaused);
        Expect.IsTrue(scene.Manager.JobTracker.HasPausedRun);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs, "Nobody is working on it.");
        return (job, run);
    }

    private static ManagerRun StartRun(ManagerScene scene) =>
        scene.Manager.JobTracker.ContinueOrStartRun(mayExecute: true)
        ?? throw new InvalidOperationException("No run was started.");

    private static void ExpectCancelled(ManagerScene scene, ManagerRun run)
    {
        Expect.IsTrue(run.IsCompleted, "The run was cancelled.");
        Expect.IsFalse(scene.Manager.JobTracker.HasPausedRun);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void AnUnchangedRunIsContinued()
    {
        using var scene = new ManagerScene();
        var (job, run) = PausedRun(scene);
        scene.SkipTicks(JobTracker.MaxPausedTicks - 1);
        scene.Manager.JobTracker.CancelExpiredRun();

        Expect.AreEqual(run, StartRun(scene));
        Expect.IsTrue(scene.Manager.JobTracker.IsRunningJobs);
        job.Released = true;
        PumpCoroutines();

        Expect.AreEqual(1, job.GatherCount);
        Expect.AreEqual(1, job.ExecuteCount);
        Expect.IsFalse(job.ShouldDoNow, "The job is updated.");
        Expect.IsNull(scene.Manager.JobTracker.Run);
    }

    [Test]
    public static void PausedTimeIsNotCountedAsWorked()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        var run = StartRun(scene);

        scene.SkipTicks(100);
        run.Pause();
        scene.SkipTicks(1000);
        Expect.AreEqual(100, run.TicksWorked);
        _ = StartRun(scene);
        scene.SkipTicks(10);

        Expect.AreEqual(110, run.TicksWorked);
    }

    [Test]
    public static void NoRunIsStartedWhileAnotherIsBeingWorkedOn()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        _ = StartRun(scene);

        Expect.IsNull(scene.Manager.JobTracker.ContinueOrStartRun(mayExecute: true));
    }

    [Test]
    public static void ARunThatWentOnToASecondJobContinuesWithThatJob()
    {
        using var scene = new ManagerScene();
        var first = scene.AddJob<TestManagerJobA>();
        first.Behavior = TestManagerJob.Mode.NoWork;
        first.Untouch();
        var second = scene.AddJob<TestManagerJobB>();
        second.Behavior = TestManagerJob.Mode.WaitDuringGather;
        second.Untouch();
        var run = StartRun(scene);
        PumpCoroutines();
        Expect.AreEqual(second, run.CurrentJob);
        run.Pause();

        // The run is done with the first job, so changing it doesn't matter.
        first.ShouldCheckReachable = !first.ShouldCheckReachable;
        first.IsSuspended = true;

        Expect.AreEqual(run, StartRun(scene));
        second.Released = true;
        PumpCoroutines();
        Expect.AreEqual(1, first.ExecuteCount);
        Expect.AreEqual(1, second.GatherCount);
        Expect.AreEqual(1, second.ExecuteCount);
    }

    [Test]
    public static void SuspendingTheSecondJobOfAPausedRunCancelsIt()
    {
        using var scene = new ManagerScene();
        var first = scene.AddJob<TestManagerJobA>();
        first.Behavior = TestManagerJob.Mode.NoWork;
        first.Untouch();
        var second = scene.AddJob<TestManagerJobB>();
        second.Behavior = TestManagerJob.Mode.WaitDuringGather;
        second.Untouch();
        var run = StartRun(scene);
        PumpCoroutines();
        run.Pause();

        second.IsSuspended = true;

        ExpectCancelled(scene, run);
    }

    // Cancelling

    [Test]
    public static void DeletingTheJobCancelsAPausedRun()
    {
        using var scene = new ManagerScene();
        var (job, run) = PausedRun(scene);

        scene.Manager.JobTracker.Delete(job);

        ExpectCancelled(scene, run);
    }

    [Test]
    public static void SuspendingTheJobCancelsAPausedRun()
    {
        using var scene = new ManagerScene();
        var (job, run) = PausedRun(scene);

        job.IsSuspended = true;

        ExpectCancelled(scene, run);
    }

    [Test]
    public static void ForcingAnUpdateCancelsAPausedRun()
    {
        using var scene = new ManagerScene();
        var (job, run) = PausedRun(scene);

        job.Untouch();

        ExpectCancelled(scene, run);
        Expect.IsTrue(job.ShouldDoNow, "The job is still due.");
    }

    [Test]
    public static void RemovingTheMapCancelsAPausedRun()
    {
        using var scene = new ManagerScene();
        var (_, run) = PausedRun(scene);

        scene.Manager.MapRemoved();

        ExpectCancelled(scene, run);
    }

    [Test]
    public static void ARunPausedForADayIsCancelledOnTheNextTick()
    {
        using var scene = new ManagerScene();
        var (job, run) = PausedRun(scene);

        scene.SkipTicks(JobTracker.MaxPausedTicks);
        scene.Manager.MapComponentTick();

        ExpectCancelled(scene, run);
        Expect.IsTrue(job.ShouldDoNow, "The job is still due.");
    }

    [Test]
    public static void EditingTheJobStartsANewRun() =>
        AssertEditStartsANewRun(job => job.ShouldCheckReachable = !job.ShouldCheckReachable);

    [Test]
    public static void EditingASettingLeftOutOfExportStartsANewRun() =>
        AssertEditStartsANewRun(job => job.SettingLeftOutOfExport = new object());

    private static void AssertEditStartsANewRun(Action<TestManagerJob> edit)
    {
        using var scene = new ManagerScene();
        var (job, run) = PausedRun(scene);

        edit(job);
        var newRun = StartRun(scene);
        PumpCoroutines();

        Expect.IsTrue(run.IsCompleted, "The paused run was cancelled.");
        Expect.AreNotEqual(run, newRun);
        Expect.AreEqual(2, job.GatherCount);
    }

    [Test]
    public static void PausingARunOfAJobSuspendedForAnErrorCancelsIt()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        var run = StartRun(scene);
        PumpCoroutines();
        job.SuspendForError(new InvalidOperationException("Failed on purpose"));
        Expect.IsFalse(run.IsCompleted, "The run can still go on to the next job.");

        run.Pause();

        ExpectCancelled(scene, run);
    }

    // Stopping a job that is being worked on

    [Test]
    public static void DeletingAJobBeingGatheredForStopsTheWork() =>
        AssertStopsTheWork(
            TestManagerJob.Mode.WaitDuringGather,
            (scene, job) => scene.Manager.JobTracker.Delete(job)
        );

    [Test]
    public static void DeletingAJobBeingExecutedStopsTheWork() =>
        AssertStopsTheWork(
            TestManagerJob.Mode.WaitDuringExecute,
            (scene, job) => scene.Manager.JobTracker.Delete(job)
        );

    [Test]
    public static void SuspendingAJobBeingGatheredForStopsTheWork() =>
        AssertStopsTheWork(
            TestManagerJob.Mode.WaitDuringGather,
            (_, job) => job.IsSuspended = true
        );

    [Test]
    public static void SuspendingAJobBeingExecutedStopsTheWork() =>
        AssertStopsTheWork(
            TestManagerJob.Mode.WaitDuringExecute,
            (_, job) => job.IsSuspended = true
        );

    private static void AssertStopsTheWork(
        TestManagerJob.Mode mode,
        Action<ManagerScene, TestManagerJob> stop
    )
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = mode;
        job.Untouch();
        var run = StartRun(scene);
        PumpCoroutines();
        var executeCount = mode == TestManagerJob.Mode.WaitDuringExecute ? 1 : 0;
        Expect.AreEqual(1, job.GatherCount);
        Expect.AreEqual(executeCount, job.ExecuteCount, "The run reached the phase it waits in.");

        stop(scene, job);
        job.Released = true;
        PumpCoroutines();

        Expect.AreEqual(executeCount, job.ExecuteCount, "Nothing more is executed.");
        Expect.AreEqual(0, scene.NewLogs.Count(l => l.IsForJob(job)), "The run isn't logged.");
        Expect.IsTrue(job.IsForceUpdatePending, "The job isn't marked as updated.");
        ExpectCancelled(scene, run);
        Expect.IsNull(scene.Manager.JobTracker.Run);
    }

    [Test]
    public static void SuspendingAnotherJobLeavesTheRunAlone()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        var other = scene.AddJob<TestManagerJobB>();
        _ = StartRun(scene);
        PumpCoroutines();

        other.IsSuspended = true;
        job.Released = true;
        PumpCoroutines();

        Expect.AreEqual(1, job.ExecuteCount);
    }

    [Test]
    public static void ForcingAnUpdateOfAJobBeingWorkedOnLetsTheRunFinish()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        _ = StartRun(scene);
        PumpCoroutines();

        job.Untouch();
        job.Released = true;
        PumpCoroutines();

        Expect.AreEqual(1, job.GatherCount);
        Expect.AreEqual(1, job.ExecuteCount);
    }

    [Test]
    [ErrorsAllowed("Suspending manager job")]
    [WarningsAllowed("caused exception on coroutine")]
    public static void ARunGoesOnToTheNextJobWhenGatheringThrows() =>
        AssertErrorLetsTheRunGoOn(TestManagerJob.Mode.ThrowMidGather);

    [Test]
    [ErrorsAllowed("Suspending manager job")]
    public static void ARunGoesOnToTheNextJobWhenSettingUpGatheringThrows() =>
        AssertErrorLetsTheRunGoOn(TestManagerJob.Mode.ThrowOnGatherSetup);

    [Test]
    [ErrorsAllowed("Suspending manager job")]
    [WarningsAllowed("caused exception on coroutine")]
    public static void ARunGoesOnToTheNextJobWhenExecutingThrows() =>
        AssertErrorLetsTheRunGoOn(TestManagerJob.Mode.ThrowOnExecute);

    [Test]
    [ErrorsAllowed("implements neither")]
    public static void ARunGoesOnToTheNextJobWhenAJobCannotDoAnyWork() =>
        AssertErrorLetsTheRunGoOn(TestManagerJob.Mode.NoApi);

    private static void AssertErrorLetsTheRunGoOn(TestManagerJob.Mode mode)
    {
        using var scene = new ManagerScene();
        var failing = scene.AddJob<TestManagerJobA>();
        failing.Behavior = mode;
        failing.Untouch();
        var next = scene.AddJob<TestManagerJobB>();
        next.Untouch();
        var run = StartRun(scene);

        for (var i = 0; i < 5 && !run.IsCompleted; i++)
        {
            PumpCoroutines();
        }

        Expect.IsTrue(run.IsCompleted, "The run finished.");
        Expect.IsTrue(failing.IsSuspended);
        Expect.IsNotNull(failing.CausedException);
        Expect.AreEqual(1, next.ExecuteCount, "The same run did the next job.");
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void WorkStartedOutsideARunCancelsAPausedRun()
    {
        using var scene = new ManagerScene();
        var (job, run) = PausedRun(scene);
        job.Released = true;

        ManagerScene.RunToCompletion(scene.Manager.TryDoWork());

        ExpectCancelled(scene, run);
        Expect.AreEqual(2, job.GatherCount);
        Expect.AreEqual(1, job.ExecuteCount);
    }

    // Snapshots of the built-in jobs' settings

    private static void ExpectSameSettingsAfter(ManagerJob job, Action action)
    {
        var snapshot = ManagerJobSnapshot.TryTake(job);
        Expect.IsNotNull(snapshot);
        action();
        Expect.IsTrue(
            snapshot!.Equals(ManagerJobSnapshot.TryTake(job)),
            $"{job.Def.defName}'s settings are the same."
        );
    }

    private static void ExpectChangedSettingsAfter(ManagerJob job, Action action)
    {
        var snapshot = ManagerJobSnapshot.TryTake(job);
        Expect.IsNotNull(snapshot);
        action();
        Expect.IsFalse(
            snapshot!.Equals(ManagerJobSnapshot.TryTake(job)),
            $"{job.Def.defName}'s settings are different."
        );
    }

    [Test]
    [TestCase("CM_ForestryManager")]
    [TestCase("CM_ForagingManager")]
    [TestCase("CM_HuntingManager")]
    [TestCase("CM_MiningManager")]
    [TestCase("CM_ProductionManager")]
    [TestCase("CM_TradingManager")]
    [TestCase("CM_PowerManager")]
    [TestCase("CM_LivestockManager")]
    public static void TimeAndUpdatesDoNotChangeABuiltInJobsSettings(string managerDefName)
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob>(managerDefName);
        if (job is ManagerJob_Livestock livestock)
        {
            livestock.TriggerPawnKind.pawnKind = PawnKindDefOf.Muffalo;
        }

        ExpectSameSettingsAfter(
            job,
            () =>
            {
                scene.SkipTicks(GenDate.TicksPerDay);
                job.Touch();
                if (job.CompOfType<CompManagerJobHistory>() is { } history)
                {
                    var chapters = history.History._chapters.Count;
                    history.History.Update(
                        0,
                        [.. Enumerable.Repeat(7, chapters)],
                        [.. Enumerable.Repeat(9, chapters)]
                    );
                }
            }
        );
    }

    [Test]
    public static void RecordingPowerHistoryDoesNotChangeThePowerJobsSettings()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        var chapters = job.tradingHistory._chapters.Count;
        Expect.IsTrue(chapters > 0, "The Power job records history.");

        ExpectSameSettingsAfter(
            job,
            () =>
                job.tradingHistory.Update(
                    0,
                    [.. Enumerable.Repeat(7, chapters)],
                    [.. Enumerable.Repeat(9, chapters)]
                )
        );
    }

    [Test]
    public static void ChoosingAWorkbenchChangesAProductionJobsSettings()
    {
        using var scene = new ManagerScene();
        var stove = (Building_WorkTable)
            scene.SpawnBuilding(
                DefDatabase<ThingDef>.GetNamed("FueledStove"),
                scene.Cells(1, 1, offsetX: -10, offsetZ: -6).First()
            );
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");

        ExpectChangedSettingsAfter(job, () => _ = job.SpecificWorkbenches.Add(stove));
    }

    [Test]
    public static void ChoosingAMasterChangesALivestockJobsSettings()
    {
        using var scene = new ManagerScene();
        var pawn = scene.SpawnColonist(scene.Cells(1, 1).First());
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = PawnKindDefOf.Muffalo;

        ExpectChangedSettingsAfter(job, () => job.Master = pawn);
    }
}
