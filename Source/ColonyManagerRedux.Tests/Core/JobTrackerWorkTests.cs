// JobTrackerWorkTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The gather/execute state machine of <see cref="JobTracker"/>, driven with scripted jobs.
/// Coroutines are run to completion synchronously, so no game ticks are needed.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class JobTrackerWorkTests
{
    private const string SuspendedLog = "Suspending manager job";
    private const string CoroutineFailedLog = "caused exception on coroutine";
    private const string ResumeConditionFailedLog = "The resume condition of coroutine .* threw";

    private static T AddDueJob<T>(ManagerScene scene, TestManagerJob.Mode mode)
        where T : TestManagerJob
    {
        var job = scene.AddJob<T>();
        job.Behavior = mode;
        job.Untouch();
        return job;
    }

    private static void DoWork(ManagerScene scene) =>
        ManagerScene.RunToCompletion(scene.Manager.TryDoWork());

    private static void DoWorkThatThrows(ManagerScene scene) =>
        Expect.IsNotNull(
            ManagerScene.RunToCompletionAllowingExceptions(scene.Manager.TryDoWork()),
            "The job threw"
        );

    [Test]
    public static void SingleJobWithWorkIsExecutedTouchedAndLogged()
    {
        using var scene = new ManagerScene();
        var job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Work);

        DoWork(scene);

        Expect.AreEqual(1, job.GatherCount);
        Expect.AreEqual(1, job.ExecuteCount);
        Expect.IsFalse(job.IsForceUpdatePending, "Job was touched");
        Expect.IsTrue(job.HasBeenUpdated);
        Expect.IsFalse(job.ShouldDoNow, "Job is no longer due");
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
        var logs = scene.NewLogs.Where(l => l.IsForJob(job)).ToList();
        Expect.AreEqual(1, logs.Count);
        Expect.IsTrue(logs.Count == 1 && logs[0].WorkDone);
    }

    [Test]
    public static void NoDueJobsMeansNoWork()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Touch();

        Expect.IsNull(scene.Manager.TryDoWork());
        Expect.AreEqual(0, job.GatherCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void JobWithNoWorkFallsThroughToNextJob()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.NoWork);
        var b = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.Work);

        DoWork(scene);

        Expect.AreEqual(1, a.ExecuteCount);
        Expect.AreEqual(1, b.ExecuteCount);
        Expect.IsTrue(a.HasBeenUpdated && !a.ShouldDoNow, "A was touched");
        Expect.IsTrue(b.HasBeenUpdated && !b.ShouldDoNow, "B was touched");
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void OnlyTheHighestPriorityJobRunsWhenItDoesWork()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Work);
        var b = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.Work);

        DoWork(scene);

        Expect.AreEqual(1, a.ExecuteCount);
        Expect.AreEqual(0, b.GatherCount);
        Expect.AreEqual(0, b.ExecuteCount);
        Expect.IsTrue(b.ShouldDoNow, "B is still due");
    }

    [Test]
    public static void DoJobWorkRunsTheGivenJobBeforeAHigherPriorityDueJob()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Work);
        var b = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.Work);

        ManagerScene.RunToCompletion(scene.Manager.TryDoJobWork(b));

        Expect.AreEqual(1, b.ExecuteCount);
        Expect.AreEqual(0, a.GatherCount);
        Expect.IsTrue(a.ShouldDoNow, "A is still due");
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void DoJobWorkRunsTheGivenJobEvenWhenNotDue()
    {
        using var scene = new ManagerScene();
        var a = scene.AddJob<TestManagerJobA>();
        a.Behavior = TestManagerJob.Mode.Work;
        a.Touch();

        ManagerScene.RunToCompletion(scene.Manager.TryDoJobWork(a));

        Expect.AreEqual(1, a.ExecuteCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void DoJobWorkWithNoWorkFallsThroughToTheNextDueJob()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Work);
        var b = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.NoWork);

        ManagerScene.RunToCompletion(scene.Manager.TryDoJobWork(b));

        Expect.AreEqual(1, b.ExecuteCount);
        Expect.AreEqual(1, a.ExecuteCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void ThrowMidGatherSuspendsJobAndRunsNextOne()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.ThrowMidGather);
        var b = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.Work);

        DoWorkThatThrows(scene);

        Expect.IsTrue(a.IsSuspended);
        Expect.IsNotNull(a.CausedException);
        Expect.AreEqual(0, a.ExecuteCount);
        Expect.AreEqual(1, b.ExecuteCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    [WarningsAllowed(CoroutineFailedLog, ResumeConditionFailedLog)]
    public static void ThrowInTypedGatherSuspendsJobAndRunsNextOne()
    {
        using var scene = new ManagerScene();
        var a = scene.AddJob<TestTypedManagerJobThrowingMidGather>();
        a.Untouch();
        var b = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.Work);

        DoWorkThatThrows(scene);

        Expect.IsTrue(a.IsSuspended);
        Expect.IsTrue(a.CausedException is InvalidOperationException);
        Expect.AreEqual(0, a.ExecuteCount);
        Expect.AreEqual(1, b.ExecuteCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    public static void ThrowOnGatherSetupSuspendsJobAndRunsNextOne()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.ThrowOnGatherSetup);
        var b = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.Work);

        DoWork(scene);

        Expect.IsTrue(a.IsSuspended);
        Expect.IsNotNull(a.CausedException);
        Expect.AreEqual(1, b.ExecuteCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void ThrowMidGatherWithNoNextJobResetsRunningFlagAndYieldsNoPendingWork()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.ThrowMidGather);

        AnyBoxed<JobTracker.PendingJobWork?> pending = new(null);
        var gather = scene.Manager.TryGatherWork(pending);
        Expect.IsNotNull(gather);
        Expect.IsNotNull(ManagerScene.RunToCompletionAllowingExceptions(gather), "The job threw");

        Expect.IsTrue(a.IsSuspended);
        Expect.IsNull(pending.Value);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void ThrowOnExecuteSuspendsJobAndGathersAndExecutesNextJob()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.ThrowOnExecute);
        var b = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.Work);

        DoWorkThatThrows(scene);

        Expect.IsTrue(a.IsSuspended);
        Expect.IsNotNull(a.CausedException);
        Expect.AreEqual(1, b.GatherCount);
        Expect.AreEqual(1, b.ExecuteCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    [ErrorsAllowed("implements neither")]
    public static void JobWithNeitherApiIsSuspendedWithNotImplemented()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.NoApi);

        DoWork(scene);

        Expect.IsTrue(a.IsSuspended);
        Expect.IsTrue(a.CausedException is NotImplementedException);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void LegacyJobRunsOnlyInExecutePhase()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Legacy);

        AnyBoxed<JobTracker.PendingJobWork?> pending = new(null);
        ManagerScene.RunToCompletion(scene.Manager.TryGatherWork(pending));

        Expect.AreEqual(0, a.LegacyCount, "Nothing ran during gather");
        Expect.IsNotNull(pending.Value);
        if (pending.Value == null)
        {
            return;
        }

        ManagerScene.RunToCompletion(scene.Manager.TryExecuteWork(pending.Value));

        Expect.AreEqual(1, a.LegacyCount);
        Expect.AreEqual(0, a.GatherCount);
        Expect.AreEqual(0, a.ExecuteCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    // Starts the coroutine, lets it run until it waits, then cancels it the way an interrupted
    // managing job driver does. Returns whether the tracker reported running jobs right before.
    private static bool StartThenCancel(ManagerScene scene, Coroutine? coroutine)
    {
        Expect.IsNotNull(coroutine);
        var wasRunningBeforeCancel = false;
        var wasCompletedBeforeCancel = true;

        Coroutine Root()
        {
            var handle = MultiTickCoroutineManager.StartCoroutine(coroutine ?? []);
            yield return new ResumeAfterTicks(3);
            wasRunningBeforeCancel = scene.Manager.JobTracker.IsRunningJobs;
            wasCompletedBeforeCancel = handle.IsCompleted;
            handle.Cancel();
        }

        ManagerScene.RunToCompletion(Root());
        Expect.IsFalse(wasCompletedBeforeCancel, "The coroutine was still waiting when cancelled");
        return wasRunningBeforeCancel;
    }

    private static JobTracker.PendingJobWork? GatherToCompletion(ManagerScene scene)
    {
        AnyBoxed<JobTracker.PendingJobWork?> pending = new(null);
        ManagerScene.RunToCompletion(scene.Manager.TryGatherWork(pending));
        Expect.IsNotNull(pending.Value);
        return pending.Value;
    }

    [Test]
    public static void CancellingGatherResetsRunningFlag()
    {
        using var scene = new ManagerScene();
        _ = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);

        AnyBoxed<JobTracker.PendingJobWork?> pending = new(null);
        Expect.IsTrue(StartThenCancel(scene, scene.Manager.TryGatherWork(pending)));

        Expect.IsNull(pending.Value);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void CancellingExecuteResetsRunningFlag()
    {
        using var scene = new ManagerScene();
        _ = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringExecute);

        if (GatherToCompletion(scene) is not { } pending)
        {
            return;
        }
        Expect.IsTrue(StartThenCancel(scene, scene.Manager.TryExecuteWork(pending)));

        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void CancellingDoWorkAtAnyPointResetsRunningFlag()
    {
        using var scene = new ManagerScene();
        var job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringExecute);
        var stuckAfterTicks = new List<int>();

        for (var ticks = 1; ticks <= 10; ticks++)
        {
            var coroutine = scene.Manager.TryDoWork();
            Expect.IsNotNull(coroutine);
            var waitTicks = ticks;

            Coroutine Root()
            {
                var handle = MultiTickCoroutineManager.StartCoroutine(coroutine ?? []);
                yield return new ResumeAfterTicks(waitTicks);
                handle.Cancel();
            }

            ManagerScene.RunToCompletion(Root());
            if (scene.Manager.JobTracker.IsRunningJobs)
            {
                stuckAfterTicks.Add(ticks);
            }
        }

        Expect.IsTrue(job.ExecuteCount > 0, "Some runs were cancelled while executing");
        Expect.AreEqual(
            "",
            string.Join(", ", stuckAfterTicks),
            "Runs cancelled after these tick counts left the running flag set"
        );
    }

    [Test]
    public static void RunAfterCancelledGatherResetsRunningFlag()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        AnyBoxed<JobTracker.PendingJobWork?> pending = new(null);
        _ = StartThenCancel(scene, scene.Manager.TryGatherWork(pending));

        a.Behavior = TestManagerJob.Mode.Work;
        DoWork(scene);

        Expect.AreEqual(1, a.ExecuteCount);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void CancellingAConcurrentGatherKeepsRunningFlagOfTheFirst()
    {
        using var scene = new ManagerScene();
        _ = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        var runningAfterSecondCancelled = false;
        var bothWaitingWhenCancelled = false;

        Coroutine Root()
        {
            var first = MultiTickCoroutineManager.StartCoroutine(
                scene.Manager.TryGatherWork(new(null)) ?? []
            );
            yield return new ResumeAfterTicks(3);
            var second = MultiTickCoroutineManager.StartCoroutine(
                scene.Manager.TryGatherWork(new(null)) ?? []
            );
            yield return new ResumeAfterTicks(3);
            bothWaitingWhenCancelled = !first.IsCompleted && !second.IsCompleted;
            second.Cancel();
            runningAfterSecondCancelled = scene.Manager.JobTracker.IsRunningJobs;
            first.Cancel();
        }

        ManagerScene.RunToCompletion(Root());

        Expect.IsTrue(bothWaitingWhenCancelled, "Both gathers were still waiting");
        Expect.IsTrue(runningAfterSecondCancelled, "The first gather is still running");
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void AbandoningGatheredWorkResetsRunningFlagWithoutExecuting()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Work);
        if (GatherToCompletion(scene) is not { } pending)
        {
            return;
        }
        Expect.IsTrue(scene.Manager.JobTracker.IsRunningJobs);

        scene.Manager.AbandonWork(pending);

        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
        Expect.AreEqual(0, a.ExecuteCount);
    }

    [Test]
    public static void GatheredWorkOfASuspendedJobIsNotExecuted() =>
        AssertGatheredWorkIsNotExecutedAfter((_, job) => job.IsSuspended = true);

    [Test]
    public static void GatheredWorkOfADeletedJobIsNotExecuted() =>
        AssertGatheredWorkIsNotExecutedAfter((scene, job) => scene.Manager.JobTracker.Delete(job));

    private static void AssertGatheredWorkIsNotExecutedAfter(
        Action<ManagerScene, TestManagerJob> stop
    )
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Work);
        if (GatherToCompletion(scene) is not { } pending)
        {
            return;
        }

        stop(scene, a);
        ManagerScene.RunToCompletion(scene.Manager.TryExecuteWork(pending));

        Expect.AreEqual(0, a.ExecuteCount);
        Expect.AreEqual(0, scene.NewLogs.Count(l => l.IsForJob(a)));
        Expect.IsTrue(a.IsForceUpdatePending, "The job isn't marked as updated.");
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void AbandoningConcurrentlyGatheredWorkKeepsRunningFlagOfTheFirst()
    {
        using var scene = new ManagerScene();
        _ = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Work);
        if (
            GatherToCompletion(scene) is not { } first
            || GatherToCompletion(scene) is not { } second
        )
        {
            return;
        }

        scene.Manager.AbandonWork(second);
        Expect.IsTrue(scene.Manager.JobTracker.IsRunningJobs, "The first run is still pending");

        scene.Manager.AbandonWork(first);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void CompletedToCompletedRunsAreNotLogged()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.NoWork);
        a.State = ManagerJobState.Completed;
        a.StateAfterRun = ManagerJobState.Completed;

        DoWork(scene);

        Expect.AreEqual(1, a.ExecuteCount);
        Expect.AreEqual(0, scene.NewLogs.Count(l => l.IsForJob(a)));
    }

    [Test]
    public static void ActiveToCompletedRunsAreLogged()
    {
        using var scene = new ManagerScene();
        var a = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.NoWork);
        a.StateAfterRun = ManagerJobState.Completed;

        DoWork(scene);

        Expect.AreEqual(1, scene.NewLogs.Count(l => l.IsForJob(a)));
    }
}
