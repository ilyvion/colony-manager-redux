// ManagerLogSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="ManagerLog"/> details, labels, job association and how a log saves the job it
/// belongs to.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerLogSceneTests
{
    private sealed class LogAndJobsHarness(Manager manager, List<ManagerJob> jobs, ManagerLog? log)
        : IExposable
    {
        public List<ManagerJob> Jobs = jobs;
        public ManagerLog? Log = log;

        public void ExposeData()
        {
            Scribe_Collections.Look(ref Jobs, "jobs", LookMode.Deep, manager);
            Scribe_Deep.Look(ref Log, "log");
        }
    }

    [Test]
    public static void LogWithoutWorkOrDetailsShowsOnePlaceholder()
    {
        using var scene = new ManagerScene();
        var log = new ManagerLog(scene.AddJob<TestManagerJobA>());

        Expect.AreEqual(1, log.Details.Count());
    }

    [Test]
    public static void AddingADetailReplacesThePlaceholder()
    {
        using var scene = new ManagerScene();
        var log = new ManagerLog(scene.AddJob<TestManagerJobA>());
        var placeholder = log.Details.Single().Text;

        log.AddDetail("did a thing");

        var detail = log.Details.Single();
        Expect.AreEqual("did a thing", detail.Text);
        Expect.AreNotEqual(placeholder, detail.Text);
    }

    [Test]
    public static void LogThatDidWorkWithoutDetailsShowsNone()
    {
        using var scene = new ManagerScene();
        var log = new ManagerLog(scene.AddJob<TestManagerJobA>()) { _workDone = true };

        Expect.IsEmpty(log.Details);
    }

    [Test]
    public static void LogLabelFallsBackToTheJobLabelUntilSet()
    {
        using var scene = new ManagerScene();
        var log = new ManagerLog(scene.AddJob<TestManagerJobA>());
        Expect.AreEqual(log.JobLabel, log.LogLabel);

        log.LogLabel = "Custom";

        Expect.AreEqual("Custom", log.LogLabel);
    }

    [Test]
    public static void LogKnowsWhetherItsJobIsStillTracked()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        var log = new ManagerLog(job);
        Expect.IsTrue(log.IsForJob(job));
        Expect.IsTrue(log.HasJob);

        scene.Manager.JobTracker.Delete(job);

        Expect.IsTrue(log.IsForJob(job));
        Expect.IsFalse(log.HasJob);
    }

    [Test]
    public static void ForgettingAnotherJobDoesNothingAndForgettingItsOwnJobReleasesIt()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        var other = scene.AddJob<TestManagerJobB>();
        var log = new ManagerLog(job);

        log.ForgetJob(other);
        Expect.IsTrue(log.IsForJob(job));

        log.ForgetJob(job);
        Expect.IsFalse(log.IsForJob(job));
        Expect.IsFalse(log.HasJob);
    }

    // Regression guard: saving a log whose job has been deleted raised a 'referenced but not
    // saved' warning; the reference must be dropped instead.
    [Test]
    public static void LogOfADeletedJobIsSavedWithoutAJobReference()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        var log = new ManagerLog(job);
        scene.Manager.JobTracker.Delete(job);

        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.DeepHarness<ManagerLog> { Value = log }
            )
        );
        var loaded = ScribeRoundTrip.RoundTripDeep(scene.Manager, log);

        Expect.IsFalse(xml.Contains(job.GetUniqueLoadID(), StringComparison.Ordinal));
        Expect.IsNotNull(loaded);
        Expect.IsFalse(loaded!.HasJob);
        Expect.IsFalse(loaded.IsForJob(job));
    }

    [Test]
    public static void LogOfATrackedJobKeepsItsJobReferenceAcrossASave()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        var log = new ManagerLog(job);
        var loaded = new LogAndJobsHarness(scene.Manager, [], null);

        ScribeRoundTrip.Run(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new LogAndJobsHarness(scene.Manager, [job], log)
            ),
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded)
        );

        Expect.AreEqual(1, loaded.Jobs.Count);
        Expect.IsNotNull(loaded.Log);
        Expect.IsTrue(loaded.Log!.IsForJob(loaded.Jobs[0]));
    }

    // The log of a job whose mod was removed

    /// <summary>
    /// Saves a log of a job, for loading without the job.
    /// </summary>
    private static string SaveLog(ManagerScene scene, ManagerLog log, params ManagerJob[] jobs) =>
        ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.DeepHarness<ManagerLog> { Value = log },
                jobs
            )
        );

    private static ManagerLog LoadLog(ManagerScene scene, string xml)
    {
        var loaded = new ScribeRoundTrip.DeepHarness<ManagerLog>();
        RemovedMod.ExpectNoProblems(() =>
            ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded))
        );
        return loaded.Value!;
    }

    private static ManagerLog LoadLogOfARemovedMod(ManagerScene scene, out ManagerDef def)
    {
        var job = scene.AddMiningJob();
        def = job.Def;
        var log = ManagerScene.NewLog(job);
        log.AddDetail("did a thing");
        return LoadLog(scene, RemovedMod.Rename(SaveLog(scene, log, job), def.defName));
    }

    [Test]
    public static IEnumerator LogOfARemovedModsJobIsKeptAndDraws()
    {
        using var scene = new ManagerScene();
        var log = LoadLogOfARemovedMod(scene, out _);

        Expect.IsFalse(log.HasJob);
        Expect.AreEqual("did a thing", log.Details.Single().Text);
        Expect.IsFalse(log.JobLabel.NullOrEmpty());
        Expect.IsFalse(log.JobLabelCap.NullOrEmpty());
        Expect.IsFalse(log.LogLabel.NullOrEmpty());
        Expect.IsNotNull(log.Icon);

        scene.Manager.CompsOfType<IJobLogger>().First().AddLog(log);
        yield return UiSmoke.DrawManagerTab(
            scene,
            scene.Manager.Tabs.OfType<ManagerTab_Logs>().Single(),
            null,
            "the Logs tab with a log of a removed mod's job"
        );
    }

    [Test]
    public static void LogOfARemovedModsJobGetsItsManagerBackWithTheMod()
    {
        using var scene = new ManagerScene();
        var log = LoadLogOfARemovedMod(scene, out var def);

        log = LoadLog(scene, SaveLog(scene, log));
        log = LoadLog(
            scene,
            RemovedMod.Rename(SaveLog(scene, log), RemovedMod.DefName, def.defName)
        );

        Expect.ReferencesAreEqual(def.icon, log.Icon);
        Expect.AreEqual(def.label, log.JobLabel);
    }

    // A game that was saved again after loading a log of a removed mod's job has no def for it.
    [Test]
    public static void LogSavedWithoutADefHasALabelAndAnIcon()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var def = $"<originatingDef>{job.Def.defName}</originatingDef>";
        var xml = SaveLog(scene, ManagerScene.NewLog(job), job);
        Expect.IsTrue(xml.Contains(def, StringComparison.Ordinal), xml);
        scene.Manager.JobTracker.Delete(job);

        var log = LoadLog(
            scene,
            xml.Replace(def, "", StringComparison.Ordinal)
                .Replace(job.GetUniqueLoadID(), "null", StringComparison.Ordinal)
        );

        Expect.IsFalse(log.JobLabel.NullOrEmpty());
        Expect.IsFalse(log.JobLabelCap.NullOrEmpty());
        Expect.IsNotNull(log.Icon);
    }
}
