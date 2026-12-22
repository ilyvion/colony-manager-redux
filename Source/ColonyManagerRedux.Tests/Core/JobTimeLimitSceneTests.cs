// JobTimeLimitSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The limit on how long managers work on one job, with the coroutines pumped by hand and the game
/// clock moved forward without ticking.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class JobTimeLimitSceneTests
{
    private const string OverLimitLog = "over the time limit";
    private const int DefaultLimitTicks = 12 * GenDate.TicksPerHour;

    private static void PumpCoroutines()
    {
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
        for (var i = 0; i < 10; i++)
        {
            coroutines.GameComponentTick();
        }
    }

    private static T AddDueJob<T>(ManagerScene scene, TestManagerJob.Mode mode)
        where T : TestManagerJob
    {
        var job = scene.AddJob<T>();
        job.Behavior = mode;
        job.Untouch();
        return job;
    }

    private static ManagerRun StartRun(ManagerScene scene, bool mayExecute = true)
    {
        var run =
            scene.Manager.JobTracker.ContinueOrStartRun(mayExecute)
            ?? throw new InvalidOperationException("No run was started.");
        PumpCoroutines();
        return run;
    }

    private static void Work(ManagerScene scene, int ticks)
    {
        scene.SkipTicks(ticks);
        scene.Manager.MapComponentTick();
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    [TestCase(TestManagerJob.Mode.WaitDuringGather)]
    [TestCase(TestManagerJob.Mode.WaitDuringExecute)]
    public static void AJobOverTheLimitIsStoppedAndWaitsForItsNextUpdate(TestManagerJob.Mode mode)
    {
        using var scene = new ManagerScene();
        var job = AddDueJob<TestManagerJobA>(scene, mode);
        var run = StartRun(scene);

        Work(scene, DefaultLimitTicks);
        Expect.IsFalse(run.IsCompleted, "The job may take as long as the limit.");
        Work(scene, 1);

        Expect.IsTrue(run.IsCancelled, "The run was stopped.");
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
        Expect.IsFalse(job.ShouldDoNow, "The job waits for its next update.");
        Expect.IsFalse(job.IsSuspended);
    }

    // Starts a run of a due job that waits forever, and works on it until it is over the limit.
    internal static void GoOverTheLimit(ManagerScene scene, TestManagerJob job)
    {
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        var run = StartRun(scene);
        Expect.AreEqual<ManagerJob>(job, run.CurrentJob);
        Work(scene, DefaultLimitTicks + 1);
        Expect.IsTrue(run.IsCancelled, "The run was stopped.");
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    [ErrorsAllowed(OverLimitLog)]
    public static void AJobOverTheLimitTwiceInARowIsSuspendedWithAnExplanation()
    {
        using var scene = new ManagerScene();
        var job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        GoOverTheLimit(scene, job);

        GoOverTheLimit(scene, job);

        Expect.IsTrue(job.IsSuspended);
        Expect.IsNotNull(job.CausedException);
        string settingLabel = LanguageData.ManagerSettings.NoJobTimeLimit;
        var settingName = settingLabel.Split(':')[0];
        Expect.IsTrue(
            job.CausedExceptionText!.Contains(settingName, StringComparison.Ordinal),
            $"The explanation names the setting: {job.CausedExceptionText}"
        );
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    [ErrorsAllowed(OverLimitLog)]
    [TestCase(false)]
    [TestCase(true)]
    public static void TheStampTooltipOfAJobOverTheLimitDoesNotBlameAnException(bool reload)
    {
        using var scene = new ManagerScene();
        ManagerJob job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        GoOverTheLimit(scene, (TestManagerJob)job);
        GoOverTheLimit(scene, (TestManagerJob)job);
        if (reload)
        {
            job = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])[0];
        }

        Expect.IsNotNull(job.CausedException);
        Expect.AreNotEqual(
            LanguageData.Job.JobHasBeenSuspendedDueToExceptionTooltip.ToString(),
            job.IsSuspendedDueToExceptionTooltip
        );
        Expect.AreEqual(
            job.CausedExceptionText,
            job.CausedExceptionTooltip,
            "The row's tooltip is the explanation alone"
        );
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    public static void AJobThatFailsAfterGoingOverTheLimitOnceIsSuspendedForItsError()
    {
        using var scene = new ManagerScene();
        ManagerJob job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        GoOverTheLimit(scene, (TestManagerJob)job);

        job.SuspendForError(new InvalidOperationException("Failed on purpose"));

        foreach (var copy in new[] { job, ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])[0] })
        {
            Expect.AreEqual(
                LanguageData.Job.JobHasBeenSuspendedDueToExceptionTooltip.ToString(),
                copy.IsSuspendedDueToExceptionTooltip
            );
            Expect.AreEqual(
                LanguageData.Job.CausedException(copy.CausedExceptionText).Resolve(),
                copy.CausedExceptionTooltip
            );
        }
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    public static void AJobThatFinishesInBetweenIsNotSuspended()
    {
        using var scene = new ManagerScene();
        var job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        GoOverTheLimit(scene, job);

        job.Behavior = TestManagerJob.Mode.Work;
        job.Untouch();
        _ = StartRun(scene);
        Expect.AreEqual(1, job.ExecuteCount, "The run in between finished.");
        GoOverTheLimit(scene, job);

        Expect.IsFalse(job.IsSuspended);
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    [ErrorsAllowed(OverLimitLog)]
    public static void UnsuspendingAJobGivesItTwoRunsAgain()
    {
        using var scene = new ManagerScene();
        var job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        GoOverTheLimit(scene, job);
        GoOverTheLimit(scene, job);

        job.IsSuspended = false;
        GoOverTheLimit(scene, job);

        Expect.IsFalse(job.IsSuspended);
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    public static void OtherDueJobsGetTheirTurn()
    {
        using var scene = new ManagerScene();
        var slow = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        var next = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.Work);
        GoOverTheLimit(scene, slow);

        _ = StartRun(scene);

        Expect.AreEqual(1, next.ExecuteCount);
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    public static void EachJobOfARunHasTheWholeLimit()
    {
        using var scene = new ManagerScene();
        var first = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        var second = AddDueJob<TestManagerJobB>(scene, TestManagerJob.Mode.WaitDuringGather);
        var run = StartRun(scene);
        Work(scene, DefaultLimitTicks);
        first.Behavior = TestManagerJob.Mode.NoWork;
        first.Released = true;
        PumpCoroutines();
        Expect.AreEqual<ManagerJob>(second, run.CurrentJob);

        Work(scene, DefaultLimitTicks);
        Expect.IsFalse(run.IsCompleted, "The second job may take as long as the limit.");
        Work(scene, 1);

        Expect.IsTrue(run.IsCancelled);
        Expect.AreEqual(0, first.RunsOverTimeLimit);
        Expect.AreEqual(1, second.RunsOverTimeLimit);
    }

    [Test]
    public static void PausedTimeDoesNotCount()
    {
        using var scene = new ManagerScene();
        _ = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        var run = StartRun(scene);
        Work(scene, DefaultLimitTicks);

        run.Pause();
        Work(scene, 1000);
        Expect.AreEqual(run, StartRun(scene));
        Work(scene, 0);

        Expect.IsFalse(run.IsCompleted);
        Expect.AreEqual(DefaultLimitTicks, run.TicksWorkedOnCurrentJob);
    }

    [Test]
    public static void WaitingForTheColonistsProgressDoesNotCount()
    {
        using var scene = new ManagerScene();
        var job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.Work);
        var run = StartRun(scene, mayExecute: false);
        Expect.IsTrue(run.HasGathered);

        Work(scene, DefaultLimitTicks + 1);
        run.Pause();
        Expect.AreEqual(run, StartRun(scene, mayExecute: false));
        Work(scene, DefaultLimitTicks + 1);
        Expect.IsFalse(run.IsCompleted, "The gathered work is still waiting.");
        run.MayExecute = true;
        PumpCoroutines();

        Expect.AreEqual(1, job.ExecuteCount);
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    public static void ChangingTheSettingAppliesToTheRunInProgress()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        _ = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringGather);
        var run = StartRun(scene);

        // The scene brings the setting back.
        settings.JobTimeLimitHours = 0;
        Work(scene, GenDate.TicksPerDay * 10);
        Expect.IsFalse(run.IsCompleted, "Zero means no limit.");
        settings.JobTimeLimitHours = 300;
        Work(scene, 0);
        Expect.IsFalse(run.IsCompleted, "The run is within the raised limit.");
        settings.JobTimeLimitHours = 1;
        Work(scene, 0);

        Expect.IsTrue(run.IsCancelled);
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    public static void AJobUsingTheObsoleteSinglePhaseMethodIsStoppedToo()
    {
        using var scene = new ManagerScene();
        var job = AddDueJob<TestManagerJobA>(scene, TestManagerJob.Mode.WaitDuringLegacy);
        var run = StartRun(scene);
        Expect.AreEqual(1, job.LegacyCount);

        Work(scene, DefaultLimitTicks + 1);

        Expect.IsTrue(run.IsCancelled);
        Expect.IsFalse(job.ShouldDoNow, "The job waits for its next update.");
    }
}
