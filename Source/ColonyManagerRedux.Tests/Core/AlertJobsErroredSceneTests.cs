// AlertJobsErroredSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.Playing)]
internal sealed class AlertJobsErroredSceneTests
{
    private const string SuspendedLog = "Suspending manager job";

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    public static void JobSuspendedByAnExceptionIsListed()
    {
        using var scene = new ManagerScene();
        var thrower = scene.AddJob<TestManagerJobA>();
        thrower.Behavior = TestManagerJob.Mode.ThrowOnGatherSetup;
        thrower.Untouch();
        var healthy = scene.AddJob<TestManagerJobB>();
        healthy.Behavior = TestManagerJob.Mode.Work;
        healthy.Untouch();

        ManagerScene.RunToCompletion(scene.Manager.TryDoWork());

        var errored = Alert_JobsErrored.ErroredJobs(scene.Manager.JobTracker.JobList);
        Expect.AreEqual(1, errored.Count);
        Expect.IsTrue(errored.Contains(thrower));
    }

    [Test]
    public static void JobSuspendedByThePlayerIsNotListed()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.IsSuspended = true;

        Expect.IsEmpty(Alert_JobsErrored.ErroredJobs(scene.Manager.JobTracker.JobList));
    }

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    public static void UnsuspendingAnErroredJobRemovesItFromTheList()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.ThrowOnGatherSetup;
        job.Untouch();

        ManagerScene.RunToCompletion(scene.Manager.TryDoWork());
        Expect.AreEqual(1, Alert_JobsErrored.ErroredJobs(scene.Manager.JobTracker.JobList).Count);

        job.IsSuspended = false;

        Expect.IsEmpty(Alert_JobsErrored.ErroredJobs(scene.Manager.JobTracker.JobList));
    }
}
