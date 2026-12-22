// SavedManagerRunSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving and loading a <see cref="ManagerRun"/> along with its <see cref="JobTracker"/>, with the
/// coroutines pumped by hand. The loaded tracker is a second one for the same map.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class SavedManagerRunSceneTests
{
    private const string RunNode = "<run>";
    private const string StartsOver = "The job will start over";

    private static void PumpCoroutines()
    {
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
        for (var i = 0; i < 10; i++)
        {
            coroutines.GameComponentTick();
        }
    }

    // A run that has gathered TestWorkData and waits in the middle of executing it.
    private static (TestManagerJobA Job, ManagerRun Run) ExecutingRun(ManagerScene scene)
    {
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringExecute;
        job.GatheredData = new TestWorkData { Value = "plan" };
        return (job, StartRun(scene, job, mayExecute: true));
    }

    private static ManagerRun StartRun(ManagerScene scene, TestManagerJob job, bool mayExecute)
    {
        job.Untouch();
        var run =
            scene.Manager.JobTracker.ContinueOrStartRun(mayExecute)
            ?? throw new InvalidOperationException("No run was started.");
        PumpCoroutines();
        return run;
    }

    private static string Save(ManagerScene scene, params ILoadReferenceable[] references) =>
        ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.DeepHarness<JobTracker>(scene.Manager)
                {
                    Value = scene.Manager.JobTracker,
                },
                references
            )
        );

    private static JobTracker Load(
        ManagerScene scene,
        string xml,
        params ILoadReferenceable[] references
    )
    {
        var loaded = new ScribeRoundTrip.DeepHarness<JobTracker>(scene.Manager);
        ScribeRoundTrip.Load(
            xml,
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, references)
        );
        var tracker =
            loaded.Value ?? throw new InvalidOperationException("The job tracker didn't load.");
        scene.OnDispose(() => tracker.CancelRun("the test is over"));
        tracker.RestoreRun();
        return tracker;
    }

    private static TestManagerJobA OnlyJob(JobTracker tracker) =>
        (TestManagerJobA)tracker.Jobs.Single();

    private static void ExpectNoRun(JobTracker tracker)
    {
        Expect.IsNull(tracker.Run);
        Expect.IsFalse(tracker.HasPausedRun);
        Expect.IsFalse(tracker.IsRunningJobs);
    }

    private static void ExpectStartsOver(JobTracker tracker)
    {
        ExpectNoRun(tracker);
        var job = OnlyJob(tracker);
        Expect.IsTrue(job.ShouldDoNow, "The job is still due.");
        Expect.IsFalse(job.IsSuspended);

        _ = tracker.ContinueOrStartRun(mayExecute: true);
        PumpCoroutines();

        Expect.AreEqual(1, job.GatherCount);
        Expect.AreEqual(1, job.ExecuteCount);
    }

    [Test]
    public static void ARunSavedWhileExecutingFinishesWithoutGatheringAgain()
    {
        using var scene = new ManagerScene();
        var (_, run) = ExecutingRun(scene);
        Expect.IsTrue(run.IsExecuting);

        var tracker = Load(scene, Save(scene));

        var job = OnlyJob(tracker);
        Expect.IsTrue(tracker.HasPausedRun);
        Expect.IsFalse(tracker.IsRunningJobs, "Nobody is working on it.");
        Expect.AreEqual(0, job.ExecuteCount);

        // The execute phase had started, so it doesn't have to wait for the colonist again.
        var loadedRun = tracker.ContinueOrStartRun(mayExecute: false);
        PumpCoroutines();

        Expect.AreEqual(0, job.GatherCount);
        Expect.AreEqual(1, job.ExecuteCount);
        Expect.AreEqual("plan", (job.ExecutedData as TestWorkData)?.Value);
        Expect.IsTrue(loadedRun!.IsCompleted);
        Expect.IsFalse(job.ShouldDoNow, "The job is updated.");
        ExpectNoRun(tracker);
        Expect.AreEqual(1, scene.NewLogs.Count(l => l.IsForJob(job)), "The run is logged.");
    }

    [Test]
    public static void ARunSavedWhileWaitingToExecuteKeepsWaiting()
    {
        using var scene = new ManagerScene();
        var saved = scene.AddJob<TestManagerJobA>();
        saved.GatheredData = new TestWorkData { Value = "plan" };
        _ = StartRun(scene, saved, mayExecute: false);

        var tracker = Load(scene, Save(scene));
        var run = tracker.ContinueOrStartRun(mayExecute: false);
        PumpCoroutines();

        Expect.IsTrue(run!.HasGathered);
        Expect.IsFalse(run.IsExecuting);
        Expect.IsTrue(tracker.IsRunningJobs);
        Expect.AreEqual(0, OnlyJob(tracker).ExecuteCount);

        run.MayExecute = true;
        PumpCoroutines();

        Expect.AreEqual(0, OnlyJob(tracker).GatherCount);
        Expect.AreEqual(1, OnlyJob(tracker).ExecuteCount);
    }

    [Test]
    public static void ALoadedRunKeepsItsProgress()
    {
        using var scene = new ManagerScene();
        var (job, run) = ExecutingRun(scene);
        run.WorkProgress = 0.5f;
        scene.SkipTicks(100);
        run.Pause();
        var pausedAtTick = Find.TickManager.TicksGame;
        scene.SkipTicks(1000);
        run.PendingWork!.Log.AddDetail("Already done", job.Manager.map.Center);

        var tracker = Load(scene, Save(scene));

        var loaded = tracker.Run!;
        Expect.AreEqual(run.TicksWorked, loaded.TicksWorked);
        Expect.IsTrue(loaded.TicksWorked >= 100);
        Expect.AreEqual(run.TicksWorkedOnCurrentJob, loaded.TicksWorkedOnCurrentJob);
        Expect.AreEqual(0.5f, loaded.WorkProgress);
        Expect.AreEqual(pausedAtTick, loaded.PausedAtTick);
        Expect.IsTrue(loaded.PendingWork!.WorkDone.Value, "Work had been done.");
        Expect.AreEqual("Already done", loaded.PendingWork.Log.Details.Single().Text);

        _ = tracker.ContinueOrStartRun(mayExecute: true);
        scene.SkipTicks(10);
        Expect.AreEqual(run.TicksWorked + 10, loaded.TicksWorked);
    }

    [Test]
    [TestCase(true)]
    [TestCase(false)]
    public static void ALoadedRunKnowsWhetherTheJobWasCompleted(bool wasCompleted)
    {
        using var scene = new ManagerScene();
        var saved = scene.AddJob<TestManagerJobA>();
        saved.Behavior = TestManagerJob.Mode.WaitDuringExecute;
        saved.GatheredData = new TestWorkData();
        saved.State = wasCompleted ? ManagerJobState.Completed : ManagerJobState.Active;
        _ = StartRun(scene, saved, mayExecute: true);

        var tracker = Load(scene, Save(scene));

        Expect.AreEqual(wasCompleted, tracker.Run!.PendingWork!.WasCompleted);
    }

    [Test]
    public static void ARunOnItsSecondJobIsSavedWithThatJob()
    {
        using var scene = new ManagerScene();
        var first = scene.AddJob<TestManagerJobA>();
        first.Behavior = TestManagerJob.Mode.NoWork;
        first.GatheredData = new TestWorkData { Value = "first" };
        first.Untouch();
        var second = scene.AddJob<TestManagerJobB>();
        second.Behavior = TestManagerJob.Mode.WaitDuringExecute;
        second.GatheredData = new TestWorkData { Value = "second" };
        _ = StartRun(scene, second, mayExecute: true);

        var tracker = Load(scene, Save(scene));
        _ = tracker.ContinueOrStartRun(mayExecute: true);
        PumpCoroutines();

        Expect.AreEqual(0, tracker.JobsOfType<TestManagerJobA>().Single().ExecuteCount);
        var loaded = tracker.JobsOfType<TestManagerJobB>().Single();
        Expect.AreEqual("second", (loaded.ExecutedData as TestWorkData)?.Value);
    }

    [Test]
    public static void ALoadedRunStillExpires()
    {
        using var scene = new ManagerScene();
        var (_, run) = ExecutingRun(scene);
        run.Pause();
        scene.SkipTicks(JobTracker.MaxPausedTicks - 1);

        var tracker = Load(scene, Save(scene));
        tracker.CancelExpiredRun();
        Expect.IsTrue(tracker.HasPausedRun, "It hasn't been paused for long enough yet.");
        scene.SkipTicks(1);
        tracker.CancelExpiredRun();

        ExpectNoRun(tracker);
    }

    [Test]
    [WarningsAllowed("was stopped because it was over the time limit")]
    public static void TimeWorkedBeforeSavingCountsTowardsTheTimeLimit()
    {
        using var scene = new ManagerScene();
        _ = ExecutingRun(scene);
        scene.SkipTicks(ColonyManagerReduxMod.Settings.JobTimeLimitTicks - 10);

        var tracker = Load(scene, Save(scene));
        _ = tracker.ContinueOrStartRun(mayExecute: true);
        tracker.StopRunOverTimeLimit();
        Expect.IsNotNull(tracker.Run, "It isn't over the limit yet.");
        scene.SkipTicks(20);
        tracker.StopRunOverTimeLimit();

        ExpectNoRun(tracker);
        Expect.AreEqual(1, OnlyJob(tracker).RunsOverTimeLimit);
    }

    [Test]
    public static void EditingTheJobAfterLoadingDiscardsTheRun()
    {
        using var scene = new ManagerScene();
        _ = ExecutingRun(scene);

        var tracker = Load(scene, Save(scene));
        var job = OnlyJob(tracker);
        job.ShouldCheckReachable = !job.ShouldCheckReachable;

        _ = tracker.ContinueOrStartRun(mayExecute: true);
        PumpCoroutines();
        Expect.AreEqual(1, job.GatherCount);
    }

    [Test]
    public static void SavingTheGameCancelsAPausedRunOfAnEditedJob()
    {
        using var scene = new ManagerScene();
        var (job, run) = ExecutingRun(scene);
        run.Pause();
        Verse_GameDataSaveLoader_SaveGame.Prefix();
        Expect.IsTrue(run.IsPaused, "The job hasn't been edited yet.");

        job.SettingLeftOutOfExport = new object();
        Verse_GameDataSaveLoader_SaveGame.Prefix();

        ExpectNoRun(scene.Manager.JobTracker);
        Expect.IsTrue(job.ShouldDoNow, "The job is still due.");
    }

    // What isn't saved

    [Test]
    public static void ARunThatIsStillGatheringIsNotSaved()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.GatheredData = new TestWorkData();
        _ = StartRun(scene, job, mayExecute: true);

        AssertNotSavedAndStartsOver(scene);
    }

    [Test]
    public static void ARunWhoseWorkDataCannotBeSavedIsNotSaved()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringExecute;
        _ = StartRun(scene, job, mayExecute: true);

        AssertNotSavedAndStartsOver(scene);
    }

    [Test]
    public static void ALegacyJobsRunIsNotSaved()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringLegacy;
        _ = StartRun(scene, job, mayExecute: true);

        AssertNotSavedAndStartsOver(scene);
    }

    // A save without a run is also what saves from before runs were saved look like. Any warning or
    // error while loading fails the test.
    private static void AssertNotSavedAndStartsOver(ManagerScene scene)
    {
        Expect.IsNotNull(scene.Manager.JobTracker.Run, "There is a run.");
        var xml = Save(scene);

        Expect.IsFalse(xml.Contains(RunNode, StringComparison.Ordinal), "No run is saved.");
        ExpectStartsOver(Load(scene, xml));
    }

    [Test]
    public static void ARunIsOnlySavedWithTheSameMap()
    {
        using var scene = new ManagerScene();
        _ = ExecutingRun(scene);
        Expect.IsTrue(Save(scene).Contains(RunNode, StringComparison.Ordinal));

        scene.Set(
            () => scene.Manager.ScribeSameMapData,
            v => scene.Manager.ScribeSameMapData = v,
            false
        );

        Expect.IsFalse(Save(scene).Contains(RunNode, StringComparison.Ordinal));
    }

    // Runs that can't be loaded

    [Test]
    [TestCase(LoadSaveMode.LoadingVars)]
    [TestCase(LoadSaveMode.ResolvingCrossRefs)]
    [TestCase(LoadSaveMode.PostLoadInit)]
    [WarningsAllowed(StartsOver, "Work data failed on purpose")]
    public static void ARunWhoseWorkDataFailsToLoadIsDropped(LoadSaveMode mode)
    {
        using var scene = new ManagerScene();
        _ = ExecutingRun(scene);
        var xml = Save(scene);
        scene.Set(() => TestWorkData.ThrowIn, v => TestWorkData.ThrowIn = v, mode);

        ExpectStartsOver(Load(scene, xml));
    }

    [Test]
    [WarningsAllowed(StartsOver, "There is no type named")]
    public static void ARunWhoseWorkDataTypeIsGoneIsDropped()
    {
        using var scene = new ManagerScene();
        _ = ExecutingRun(scene);

        ExpectStartsOver(Load(scene, Replaced(Save(scene), nameof(TestWorkData), "GoneWorkData")));
    }

    [Test]
    [WarningsAllowed(StartsOver)]
    public static void ARunInAnUnknownFormatIsDropped()
    {
        using var scene = new ManagerScene();
        _ = ExecutingRun(scene);

        ExpectStartsOver(
            Load(scene, Replaced(Save(scene), "<version>1</version>", "<version>999</version>"))
        );
    }

    [Test]
    [WarningsAllowed(StartsOver, "Could not resolve reference")]
    [ErrorsAllowed("Could not resolve reference")]
    public static void ARunWhoseJobIsGoneIsDropped()
    {
        using var scene = new ManagerScene();
        var (job, _) = ExecutingRun(scene);
        var id = job.GetUniqueLoadID();

        var tracker = Load(scene, Replaced(Save(scene), $"<job>{id}</job>", $"<job>{id}999</job>"));

        ExpectStartsOver(tracker);
    }

    private static string Replaced(string xml, string from, string to)
    {
        Expect.IsTrue(xml.Contains(from, StringComparison.Ordinal), $"The save contains {from}");
        return xml.Replace(from, to, StringComparison.Ordinal);
    }
}
