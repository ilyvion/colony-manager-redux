// AlertJobsErroredSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.Playing)]
internal sealed class AlertJobsErroredSceneTests
{
    private const string SuspendedLog = "Suspending manager job";
    private const string OverLimitLog = "over the time limit";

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

    private static void SuspendForTimeLimit(ManagerScene scene, TestManagerJob job)
    {
        JobTimeLimitSceneTests.GoOverTheLimit(scene, job);
        JobTimeLimitSceneTests.GoOverTheLimit(scene, job);
        Expect.IsNotNull(job.CausedException, "The job was suspended");
    }

    private static Alert_JobsErrored ShownAlert(ManagerScene scene)
    {
        var settings = ColonyManagerReduxMod.Settings;
        AlertMapsSceneTests.ShowAlert(
            scene,
            () => settings.ShowJobsErroredAlert,
            v => settings.ShowJobsErroredAlert = v
        );
        var alert = new Alert_JobsErrored();
        Expect.IsTrue(alert.GetReport().active);
        return alert;
    }

    private static int Occurrences(string text, string part) =>
        text.Split([part], StringSplitOptions.None).Length - 1;

    [Test]
    [WarningsAllowed(OverLimitLog)]
    [ErrorsAllowed(OverLimitLog)]
    public static void AlertForAJobOverTheTimeLimitDoesNotDescribeAnError()
    {
        using var scene = new ManagerScene();
        SuspendForTimeLimit(scene, scene.AddJob<TestManagerJobA>());

        var alert = ShownAlert(scene);

        Expect.AreNotEqual(LanguageData.Alerts.JobsErroredLabel.ToString(), alert.GetLabel());
        var text = alert.GetExplanation().RawText;
        Expect.AreEqual(1, Occurrences(text, "  - "), text);
        Expect.IsFalse(text.Contains("error", StringComparison.OrdinalIgnoreCase), text);
        Expect.IsFalse(text.Contains("report", StringComparison.OrdinalIgnoreCase), text);
    }

    [Test]
    public static void AlertForAJobWithAnErrorAsksToReportIt()
    {
        using var scene = new ManagerScene();
        scene
            .AddJob<TestManagerJobA>()
            .SuspendForError(new InvalidOperationException("Failed on purpose"));

        var alert = ShownAlert(scene);

        Expect.AreEqual(LanguageData.Alerts.JobsErroredLabel.ToString(), alert.GetLabel());
        var text = alert.GetExplanation().RawText;
        Expect.AreEqual(1, Occurrences(text, "  - "), text);
        Expect.IsTrue(text.Contains("please report it", StringComparison.Ordinal), text);
        Expect.IsFalse(text.Contains("time limit", StringComparison.Ordinal), text);
    }

    // Past bug: the alert listed a Livestock job with its lines of animal counts.
    [Test]
    public static void AlertListsALivestockJobInOneLine()
    {
        using var scene = new ManagerScene();
        var job = ManagerJobLivestockSceneTests.NewJob(scene);
        job.SuspendForError(new InvalidOperationException("Failed on purpose"));

        var text = ShownAlert(scene).GetExplanation().RawText;

        Expect.IsTrue(text.Contains($"\n  - {job.Label}\n\n", StringComparison.Ordinal), text);
    }

    private static string? _gatherLogLabel;

    private static void RecordLogLabel(ManagerLog jobLog) => _gatherLogLabel = jobLog.LogLabel;

    // Past bug: the log of a Livestock job that failed before it had set a label of its own had
    // lines of animal counts in its label.
    [Test]
    public static void TheLogOfALivestockJobStartsWithAOneLineLabel()
    {
        using var scene = new ManagerScene();
        var job = ManagerJobLivestockSceneTests.NewJob(scene);
        using var hook = new ScopedMethodHook(
            AccessTools.Method(
                typeof(ManagerJob_Livestock),
                "GatherJobDataCoroutine",
                [
                    typeof(ManagerLog),
                    typeof(ilyvion.Laboratory.AnyBoxed<ManagerJob_Livestock.LivestockWorkData>),
                ]
            ),
            prefix: new HarmonyMethod(typeof(AlertJobsErroredSceneTests), nameof(RecordLogLabel))
        );
        _gatherLogLabel = null;

        scene.RunJob(job);

        Expect.AreEqual(job.Label, _gatherLogLabel);
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    [ErrorsAllowed(OverLimitLog)]
    public static void AlertListsErrorsAndJobsOverTheTimeLimitSeparately()
    {
        using var scene = new ManagerScene();
        SuspendForTimeLimit(scene, scene.AddJob<TestManagerJobA>());
        scene
            .AddJob<TestManagerJobB>()
            .SuspendForError(new InvalidOperationException("Failed on purpose"));

        var alert = ShownAlert(scene);

        Expect.AreEqual(LanguageData.Alerts.JobsErroredLabel.ToString(), alert.GetLabel());
        var text = alert.GetExplanation().RawText;
        var sections = text.Split(["please report it"], StringSplitOptions.None);
        Expect.AreEqual(2, sections.Length, text);
        Expect.AreEqual(1, Occurrences(sections[0], "  - "), text);
        Expect.AreEqual(1, Occurrences(sections[1], "  - "), text);
        Expect.IsTrue(sections[1].Contains("time limit", StringComparison.Ordinal), text);
        string clickToOpen = LanguageData.Alerts.JobsErrored.ClickToOpen;
        Expect.AreEqual(1, Occurrences(text, clickToOpen), text);
        Expect.IsTrue(text.EndsWith(clickToOpen, StringComparison.Ordinal), text);
    }

    private const string Problem = "Its animal is missing";

    [Test]
    public static void AlertForAJobWithAProblemDoesNotSayItWasSuspended()
    {
        using var scene = new ManagerScene();
        scene.AddJob<TestManagerJobA>().CausedException = new JobProblemException(Problem);

        var alert = ShownAlert(scene);

        var label = alert.GetLabel();
        Expect.IsFalse(label.Contains("suspended", StringComparison.OrdinalIgnoreCase), label);
        var text = alert.GetExplanation().RawText;
        Expect.AreEqual(1, Occurrences(text, "  - "), text);
        Expect.IsFalse(text.Contains("suspend", StringComparison.OrdinalIgnoreCase), text);
        Expect.IsFalse(text.Contains("report", StringComparison.OrdinalIgnoreCase), text);
    }

    [Test]
    public static void AlertListsErrorsAndJobsWithAProblemSeparately()
    {
        using var scene = new ManagerScene();
        scene.AddJob<TestManagerJobA>().CausedException = new JobProblemException(Problem);
        scene
            .AddJob<TestManagerJobB>()
            .SuspendForError(new InvalidOperationException("Failed on purpose"));

        var alert = ShownAlert(scene);

        Expect.AreEqual(LanguageData.Alerts.JobsErroredLabel.ToString(), alert.GetLabel());
        var text = alert.GetExplanation().RawText;
        var sections = text.Split(["please report it"], StringSplitOptions.None);
        Expect.AreEqual(2, sections.Length, text);
        Expect.AreEqual(1, Occurrences(sections[0], "  - "), text);
        Expect.AreEqual(1, Occurrences(sections[1], "  - "), text);
        Expect.IsFalse(sections[1].Contains("suspend", StringComparison.OrdinalIgnoreCase), text);
    }

    [Test]
    [WarningsAllowed(OverLimitLog)]
    [ErrorsAllowed(OverLimitLog)]
    public static void AlertForAProblemAndAJobOverTheTimeLimitDoesNotDescribeAnError()
    {
        using var scene = new ManagerScene();
        SuspendForTimeLimit(scene, scene.AddJob<TestManagerJobA>());
        scene.AddJob<TestManagerJobB>().CausedException = new JobProblemException(Problem);

        var alert = ShownAlert(scene);

        var label = alert.GetLabel();
        Expect.IsFalse(label.Contains("suspended", StringComparison.OrdinalIgnoreCase), label);
        var text = alert.GetExplanation().RawText;
        Expect.AreEqual(2, Occurrences(text, "  - "), text);
        Expect.IsTrue(text.Contains("time limit", StringComparison.Ordinal), text);
        Expect.IsFalse(text.Contains("report", StringComparison.OrdinalIgnoreCase), text);
    }
}
