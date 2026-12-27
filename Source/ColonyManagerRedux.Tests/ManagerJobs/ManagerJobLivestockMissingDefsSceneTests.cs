// ManagerJobLivestockMissingDefsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Livestock jobs whose animal or trainables are defs that aren't loaded, such as those of a mod
/// that was removed mid-save.
/// </summary>
[TestFixture(TestType.Playing)]
[ErrorsAllowed(MissingAnimalError)]
internal sealed class ManagerJobLivestockMissingDefsSceneTests
{
    private const string MissingAnimalError = "Loaded Livestock job without a valid pawn kind";
    private const string MissingTrainableWarning = "no longer trains .* no longer loaded";
    private const string MissingDef = "RemovedMod_Def";

    private static readonly PawnKindDef Kind = PawnKindDefOf.Muffalo;

    private static string SaveJobs(ManagerScene scene) =>
        ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(scene.Manager, scene.Manager.JobTracker)
        );

    /// <summary>
    /// Loads the manager's jobs from <paramref name="xml"/>, in place. Returns the warnings and
    /// errors logged while loading.
    /// </summary>
    private static List<string> LoadJobs(ManagerScene scene, string xml) =>
        [
            .. LogCapture
                .Run(() =>
                    ScribeRoundTrip.Load(
                        xml,
                        new ScribeRoundTrip.ManagerHarness(scene.Manager, scene.Manager.JobTracker)
                    )
                )
                .Where(m => m.Type != LogType.Log)
                .Select(m => m.Message),
        ];

    /// <summary>Replaces the saved animal <paramref name="from"/>, which must be there once.</summary>
    private static string RenameAnimal(string xml, string from, string to)
    {
        var saved = $"<pawnKind>{from}</pawnKind>";
        var count = xml.Split([saved], StringSplitOptions.None).Length - 1;
        Expect.AreEqual(1, count, $"Saved {saved}");
        return xml.Replace(saved, $"<pawnKind>{to}</pawnKind>", StringComparison.Ordinal);
    }

    private static ManagerJob_Livestock SingleJob(ManagerScene scene) =>
        scene.Manager.JobTracker.JobsOfType<ManagerJob_Livestock>().Single();

    /// <summary>A job loaded from a save whose animal isn't loaded.</summary>
    private static ManagerJob_Livestock LoadJobWithMissingAnimal(
        ManagerScene scene,
        bool suspended = false
    )
    {
        var saved = ManagerJobLivestockSceneTests.NewJob(scene);
        saved.TryTameMore = true;
        saved.TriggerPawnKind.CountTargets[0] = 17;
        saved.IsSuspended = suspended;
        saved.Untouch();
        _ = LoadJobs(scene, RenameAnimal(SaveJobs(scene), Kind.defName, MissingDef));
        return SingleJob(scene);
    }

    /// <summary>Saves the jobs and loads them with the missing animal available again.</summary>
    private static ManagerJob_Livestock SaveAndBringTheAnimalBack(ManagerScene scene)
    {
        var problems = LoadJobs(scene, RenameAnimal(SaveJobs(scene), MissingDef, Kind.defName));
        Expect.IsEmpty(problems, string.Join(" | ", problems));
        return SingleJob(scene);
    }

    private static void ExpectWorks(ManagerScene scene, ManagerJob_Livestock job)
    {
        Expect.AreEqual(Kind, job.TriggerPawnKind.pawnKind);
        Expect.AreEqual(17, job.TriggerPawnKind.CountTargets[0]);
        Expect.IsFalse(job.IsSuspended, "The job is suspended");
        Expect.IsNull(job.CausedException, $"{job.CausedException}");
        if (job.CausedException != null)
        {
            return;
        }

        scene.RunJob(job);

        Expect.IsNull(job.CausedException, $"{job.CausedException}");
        Expect.IsFalse(job.ShouldDoNow, "The job was worked on");
    }

    [Test]
    public static void LoadedJobIsKeptWithASingleErrorThatNamesTheAnimal()
    {
        using var scene = new ManagerScene();
        _ = ManagerJobLivestockSceneTests.NewJob(scene);

        var problems = LoadJobs(scene, RenameAnimal(SaveJobs(scene), Kind.defName, MissingDef));

        Expect.AreEqual(1, problems.Count, string.Join(" | ", problems));
        Expect.IsTrue(problems.All(p => p.Contains(MissingDef, StringComparison.Ordinal)));
        var job = SingleJob(scene);
        Expect.IsNull(job.TriggerPawnKind.pawnKind);
        Expect.IsNotNull(job.CausedException);
        Expect.IsFalse(job.IsSuspended);
    }

    [Test]
    public static void ManagersSkipTheJobAndWorkOnTheOthers()
    {
        using var scene = new ManagerScene();
        _ = LoadJobWithMissingAnimal(scene);
        var healthy = scene.AddJob<TestManagerJobA>();
        healthy.Behavior = TestManagerJob.Mode.Work;
        healthy.Untouch();
        var tracker = scene.Manager.JobTracker;

        Expect.AreEqual<ManagerJob?>(healthy, tracker.NextJob);
        if (tracker.NextJob != healthy)
        {
            // Working on a job that can't be worked on, yet stays the next job, never ends.
            return;
        }
        ManagerScene.RunToCompletion(scene.Manager.TryDoWork());

        Expect.AreEqual(1, healthy.ExecuteCount);
        Expect.IsFalse(tracker.HasWork, "There is nothing left to do");
    }

    [Test]
    public static void TextsNameTheMissingAnimalInWordsForPlayers()
    {
        using var scene = new ManagerScene();
        var job = LoadJobWithMissingAnimal(scene);

        foreach (
            var text in new[]
            {
                job.Label,
                job.FullLabel,
                ManagerTab_Livestock.GetMasterLabel(job),
                job.TriggerPawnKind.StatusTooltip,
                job.CausedException!.Message,
            }
        )
        {
            Expect.IsTrue(text.Contains(MissingDef, StringComparison.Ordinal), text);
            Expect.IsFalse(Regex.IsMatch(text, "pawn ?kind", RegexOptions.IgnoreCase), text);
        }
        Expect.IsTrue(job.TriggerPawnKind.Counts.All(count => count == 0));
    }

    // Past bug: the job's label had a second line of counts, which were all 0, so the alert showed
    // the reason after them instead of after the job's name.
    [Test]
    public static void AlertShowsTheReasonRightAfterTheJobsName()
    {
        using var scene = new ManagerScene();
        var job = LoadJobWithMissingAnimal(scene);
        var settings = ColonyManagerReduxMod.Settings;
        AlertMapsSceneTests.ShowAlert(
            scene,
            () => settings.ShowJobsErroredAlert,
            v => settings.ShowJobsErroredAlert = v
        );
        var alert = new Alert_JobsErrored();
        Expect.IsTrue(alert.GetReport().active);

        var text = alert.GetExplanation().RawText;

        var expected = $"  - {job.Label} ({job.TriggerPawnKind.StatusTooltip})";
        Expect.IsTrue(text.Contains(expected, StringComparison.Ordinal), text);
    }

    [Test]
    public static void ErrorIsInThePlayersLanguage()
    {
        using var scene = new ManagerScene();
        using var error = new ReplacedTranslation(
            LanguageData.Keys.Livestock.MissingAnimal.Error,
            "Replaced error {0}"
        );

        var job = LoadJobWithMissingAnimal(scene);

        Expect.AreEqual(
            $"Replaced error {job.TriggerPawnKind.ExpectedPawnKindName}",
            job.CausedException!.Message
        );
    }

    [TestCase(false)]
    [TestCase(true)]
    public static void ErrorIsExplainedWithoutBlamingAnException(bool suspendedByThePlayer)
    {
        using var scene = new ManagerScene();

        var job = LoadJobWithMissingAnimal(scene, suspendedByThePlayer);

        string explanation = LanguageData.Livestock.MissingAnimal.Error(
            job.TriggerPawnKind.ExpectedPawnKindName
        );
        Expect.AreEqual(suspendedByThePlayer, job.IsSuspended);
        Expect.AreEqual(explanation, job.CausedExceptionText, "The text in the job's tab");
        Expect.AreEqual(explanation, job.CausedExceptionTooltip, "The tooltip of the job's row");
        Expect.AreEqual(
            job.IsSuspendedTooltip,
            job.IsSuspendedDueToExceptionTooltip,
            "The tooltip of the suspended stamp"
        );
    }

    [Test]
    public static IEnumerator TabsDraw()
    {
        using var scene = new ManagerScene();
        var job = LoadJobWithMissingAnimal(scene);

        yield return UiSmoke.DrawManagerTab(scene, job.Tab, job, "the Livestock tab");
        ((ManagerTab_Livestock)job.Tab).ShowJobList();
        yield return UiSmoke.DrawManagerTab(scene, job.Tab, job, "the Livestock tab's job list");
        yield return UiSmoke.DrawManagerTab(
            scene,
            scene.Manager.Tabs.OfType<ManagerTab_Overview>().Single(),
            job,
            "the Overview tab"
        );
        yield return UiSmoke.DrawManagerTab(
            scene,
            scene.Manager.Tabs.OfType<ManagerTab_ImportExport>().Single(),
            null,
            "the Import/Export tab"
        );
    }

    [Test]
    public static IEnumerator ProgressBarsDraw()
    {
        using var scene = new ManagerScene();
        var trigger = LoadJobWithMissingAnimal(scene).TriggerPawnKind;

        yield return UiSmoke.Draw(
            rect =>
            {
                trigger.DrawVerticalProgressBars(rect.LeftHalf(), active: true);
                trigger.DrawHorizontalProgressBars(rect.RightHalf(), active: true);
            },
            "the progress bars"
        );
    }

    [Test]
    public static IEnumerator ImportWindowDraws()
    {
        using var scene = new ManagerScene();
        var copy = ManagerJobCopy.Copy(LoadJobWithMissingAnimal(scene));
        var dialog = new Dialog_ImportJobs(scene.Manager, [copy]);

        yield return UiSmoke.DrawWindow(
            dialog,
            () => Find.WindowStack.Add(dialog),
            "the import window"
        );
    }

    [Test]
    public static void DeletingTheJobLogsNoErrors()
    {
        using var scene = new ManagerScene();
        var job = LoadJobWithMissingAnimal(scene);

        var errors = ManagerScene.CaptureErrors(() => scene.Manager.JobTracker.Delete(job));

        Expect.IsEmpty(errors, string.Join(" | ", errors));
        Expect.IsFalse(scene.Manager.JobTracker.HasJob(job));
    }

    [Test]
    public static void CopyKeepsTheNameOfTheMissingAnimal()
    {
        using var scene = new ManagerScene();

        var copy = ManagerJobCopy.Copy(LoadJobWithMissingAnimal(scene));

        Expect.AreEqual(MissingDef, copy.TriggerPawnKind.ExpectedPawnKindNameRaw);
        Expect.AreEqual(17, copy.TriggerPawnKind.CountTargets[0]);
    }

    [TestCase(1)]
    [TestCase(3)]
    public static void JobWorksAgainOnceTheAnimalIsBack(int savesWithoutTheAnimal)
    {
        using var scene = new ManagerScene();
        _ = LoadJobWithMissingAnimal(scene);
        for (var i = 1; i < savesWithoutTheAnimal; i++)
        {
            _ = LoadJobs(scene, SaveJobs(scene));
        }

        ExpectWorks(scene, SaveAndBringTheAnimalBack(scene));
    }

    [Test]
    public static void JobResumedByThePlayerFailsAgainButWorksOnceTheAnimalIsBack()
    {
        using var scene = new ManagerScene();
        var job = LoadJobWithMissingAnimal(scene);
        job.IsSuspended = true;
        job.IsSuspended = false;
        Expect.IsNull(job.CausedException);

        scene.RunJob(job);

        Expect.IsNotNull(job.CausedException);
        Expect.IsFalse(scene.Manager.JobTracker.HasWork, "There is nothing left to do");
        ExpectWorks(scene, SaveAndBringTheAnimalBack(scene));
    }

    [Test]
    public static void JobSuspendedByThePlayerStaysSuspendedWithoutAnErrorOnceTheAnimalIsBack()
    {
        using var scene = new ManagerScene();
        _ = LoadJobWithMissingAnimal(scene, suspended: true);

        var job = SaveAndBringTheAnimalBack(scene);

        Expect.IsTrue(job.IsSuspended);
        Expect.IsNull(job.CausedException, $"{job.CausedException}");
    }

    [Test]
    public static void TemplateKeepsTheMissingAnimalSoTheAppliedJobWorksOnceItIsBack()
    {
        using var scene = new ManagerScene();
        var tracker = scene.Manager.JobTracker;
        var saved = LoadJobWithMissingAnimal(scene);
        var name = scene.NewTemplateName();
        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [saved]);
        tracker.Delete(saved);
        int? added = null;

        ManagerJobTemplates.ApplyTemplate(scene.Manager, name, count => added = count);

        Expect.AreEqual(1, added);
        var applied = SingleJob(scene);
        Expect.AreEqual(MissingDef, applied.TriggerPawnKind.ExpectedPawnKindNameRaw);
        Expect.IsNotNull(applied.CausedException, "The applied job shows what is wrong");
        applied.Untouch();
        Expect.IsFalse(tracker.HasWork, "Managers skip the applied job");
        ExpectWorks(scene, SaveAndBringTheAnimalBack(scene));
    }

    // Trainables

    private static TrainableDef Trainable(string name) => DefDatabase<TrainableDef>.GetNamed(name);

    [Test]
    [WarningsAllowed(MissingTrainableWarning)]
    public static void MissingTrainableIsDroppedWithAWarningAndTheOthersAreKept()
    {
        using var scene = new ManagerScene();
        var saved = ManagerJobLivestockSceneTests.NewJob(scene);
        saved.Training[Trainable("Release")] = true;
        saved.Training[Trainable("Haul")] = true;
        saved.Training.AnimalLimit = 7;
        var id = saved.GetUniqueLoadID();
        var xml = SaveJobs(scene);
        const string Haul = "<li>Haul</li>";
        Expect.IsTrue(xml.Contains(Haul, StringComparison.Ordinal));

        var problems = LoadJobs(
            scene,
            xml.Replace(Haul, $"<li>{MissingDef}</li>", StringComparison.Ordinal)
        );

        Expect.AreEqual(1, problems.Count, string.Join(" | ", problems));
        Expect.IsTrue(
            problems.All(p =>
                p.Contains(MissingDef, StringComparison.Ordinal)
                && p.Contains(id, StringComparison.Ordinal)
                && Regex.IsMatch(p, MissingTrainableWarning)
            ),
            string.Join(" | ", problems)
        );
        var job = SingleJob(scene);
        Expect.IsTrue(job.Training[Trainable("Release")]);
        Expect.IsTrue(job.Training[Trainable("Obedience")]);
        Expect.IsFalse(job.Training[Trainable("Haul")]);
        Expect.AreEqual(7, job.Training.AnimalLimit);
        scene.RunJob(job);
        Expect.IsNull(job.CausedException, $"{job.CausedException}");
    }

    // Saves from 0.28.0 and earlier have the targets by position, one for each trainable that was
    // loaded then.
    [Test]
    public static void TargetsSavedByPositionWithATrainableTooManyLoad()
    {
        using var scene = new ManagerScene();
        _ = ManagerJobLivestockSceneTests.NewJob(scene);
        var count = ManagerJob_Livestock.TrainingTracker.TrainableDefs.Count;
        var values = string.Concat(
            Enumerable.Range(0, count + 1).Select(i => $"<li>{i == 0 || i == count}</li>")
        );
        var xml = SaveJobs(scene);
        var positional = Regex.Replace(
            xml,
            @"<enabledTargets\s*/>|<enabledTargets>.*?</enabledTargets>",
            $"<trainingTargets><vals>{values}</vals></trainingTargets>",
            RegexOptions.Singleline
        );
        Expect.AreNotEqual(xml, positional);

        var problems = LoadJobs(scene, positional);

        Expect.IsEmpty(problems, string.Join(" | ", problems));
        var job = SingleJob(scene);
        Expect.AreEqual(count, job.Training.Count);
        Expect.AreEqual(
            1,
            ManagerJob_Livestock.TrainingTracker.TrainableDefs.Count(d => job.Training[d])
        );
        scene.RunJob(job);
        Expect.IsNull(job.CausedException, $"{job.CausedException}");
    }
}
