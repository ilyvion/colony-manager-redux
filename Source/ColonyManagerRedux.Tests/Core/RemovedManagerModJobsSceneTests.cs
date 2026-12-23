// RemovedManagerModJobsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text;
using System.Xml.Linq;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading saved jobs of a manager feature whose mod is no longer active, between jobs that load
/// fine, in every place jobs are loaded.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class RemovedManagerModJobsSceneTests
{
    /// <summary>What of the job is no longer loaded.</summary>
    public enum Missing
    {
        Class,
        Def,
    }

    private const string MissingName = "RemovedMod.ManagerJob_Turrets";
    private const string NotLoadedWarning = "no longer loaded";
    private const string LoadingVarsWarning = "during LoadingVars";
    private const string LeavingOutWarning = "Leaving out a job of";

    /// <summary>
    /// Makes the single saved <see cref="TestManagerJobA"/> in <paramref name="xml"/> one of a
    /// mod that isn't active.
    /// </summary>
    private static string RemoveMod(string xml, Missing missing)
    {
        // Saved text can start with a byte order mark, which Parse doesn't accept.
        var document = XDocument.Parse(xml.TrimStart('\uFEFF'));
        var job = document
            .Descendants("li")
            .Single(e => (string?)e.Attribute("Class") == typeof(TestManagerJobA).FullName);
        if (missing == Missing.Class)
        {
            job.SetAttributeValue("Class", MissingName);
        }
        else
        {
            job.SetElementValue("def", MissingName);
        }
        return document.ToString();
    }

    private static void RemoveModFromFile(string path, Missing missing) =>
        File.WriteAllText(path, RemoveMod(File.ReadAllText(path), missing));

    /// <summary>The job of the removed mod, with a job that loads fine on either side.</summary>
    private static List<ManagerJob> AddJobs(ManagerScene scene) =>
        [
            scene.AddJob<TestManagerJobB>(),
            scene.AddJob<TestManagerJobA>(),
            scene.AddJob<TestManagerJobB>(),
        ];

    private static void DeleteAllJobs(ManagerScene scene)
    {
        foreach (var job in scene.Manager.JobTracker.Jobs.ToList())
        {
            scene.Manager.JobTracker.Delete(job);
        }
    }

    private static string SaveTemplate(ManagerScene scene, Missing missing)
    {
        var name = scene.NewTemplateName();
        ManagerJobTemplates.SaveTemplate(scene.Manager, name, AddJobs(scene));
        RemoveModFromFile(ManagerJobTemplates.FilePath(name), missing);
        DeleteAllJobs(scene);
        return name;
    }

    private static List<(string Message, LogType Type)> Problems(Action action) =>
        [
            .. LogCapture
                .Run(action)
                .Where(m =>
                    m.Type != LogType.Log
                    && !m.Message.Contains(LoadingVarsWarning, StringComparison.Ordinal)
                ),
        ];

    private static void ExpectOnlyTheOtherJobs(ManagerScene scene)
    {
        var jobs = scene.Manager.JobTracker.Jobs.ToList();
        Expect.AreEqual(2, jobs.Count);
        Expect.IsTrue(jobs.All(j => j is TestManagerJobB));
        Expect.IsTrue(jobs.Select(j => j.Priority).SequenceEqual([0, 1]));
    }

    private static void ExpectOneWarningNamingWhatIsMissing(
        List<(string Message, LogType Type)> problems
    )
    {
        Expect.AreEqual(1, problems.Count, string.Join(" | ", problems.Select(m => m.Message)));
        Expect.IsTrue(
            problems.All(m =>
                m.Type == LogType.Warning
                && m.Message.Contains(MissingName, StringComparison.Ordinal)
            )
        );
    }

    private static bool WasShown(string message) =>
        Messages.liveMessages.Any(m => m.text == message);

    private static string LeftOutOfTemplate(string name, int count) =>
        "ColonyManagerRedux.Templates.JobsLeftOut".Translate(
            count,
            ManagerJobTemplates.JobFile.FileTypeLabel,
            name
        );

    private static string LeftOutOfGravship(int count) =>
        "ColonyManagerRedux.Gravship.JobsLeftOut".Translate(count);

    [TestCase(Missing.Class)]
    [TestCase(Missing.Def)]
    [WarningsAllowed(NotLoadedWarning, LoadingVarsWarning)]
    public static void ApplyingATemplateAddsTheOtherJobsAndTellsThePlayer(Missing missing)
    {
        using var scene = new ManagerScene();
        var name = SaveTemplate(scene, missing);
        int? added = null;
        Messages.Clear();
        try
        {
            var problems = Problems(() =>
                ManagerJobTemplates.ApplyTemplate(scene.Manager, name, count => added = count)
            );

            Expect.AreEqual(2, added);
            ExpectOnlyTheOtherJobs(scene);
            ExpectOneWarningNamingWhatIsMissing(problems);
            Expect.IsTrue(WasShown(LeftOutOfTemplate(name, 1)));
        }
        finally
        {
            Messages.Clear();
        }
    }

    [TestCase(Missing.Class)]
    [TestCase(Missing.Def)]
    [WarningsAllowed(NotLoadedWarning, LoadingVarsWarning)]
    public static void TheDefaultTemplateAddsTheOtherJobsAndTellsThePlayer(Missing missing)
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        var manager = scene.Manager;
        var name = SaveTemplate(scene, missing);
        scene.Set(() => settings.DefaultTemplateName, v => settings.DefaultTemplateName = v, name);
        scene.Set(
            () => settings.AutoApplyDefaultTemplateOnFirstStation,
            v => settings.AutoApplyDefaultTemplateOnFirstStation = v,
            true
        );
        scene.Set(
            () => manager._hasCheckedDefaultTemplate,
            v => manager._hasCheckedDefaultTemplate = v,
            false
        );
        Messages.Clear();
        try
        {
            var problems = Problems(manager.TryApplyDefaultTemplateOnFirstManagerStation);

            ExpectOnlyTheOtherJobs(scene);
            ExpectOneWarningNamingWhatIsMissing(problems);
            Expect.IsTrue(WasShown(LeftOutOfTemplate(name, 1)));
        }
        finally
        {
            Messages.Clear();
        }
    }

    [TestCase(Missing.Class)]
    [TestCase(Missing.Def)]
    [WarningsAllowed(NotLoadedWarning, LoadingVarsWarning)]
    public static void ImportingAJobSaveOffersTheOtherJobsAndTellsThePlayer(Missing missing)
    {
        using var scene = new ManagerScene();
        var jobFile = ManagerTab_ImportExport.JobSaveFile;
        var name = "CMRTest-" + Guid.NewGuid().ToString("N");
        var path = jobFile.FilePath(name);
        var tab = new ManagerTab_ImportExport(scene.Manager);
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        Messages.Clear();
        try
        {
            Expect.IsTrue(jobFile.Save(scene.Manager, name, AddJobs(scene)));
            RemoveModFromFile(path, missing);
            DeleteAllJobs(scene);

            var problems = Problems(() => tab.DoImport(new SaveFileInfo(new FileInfo(path))));
            var leftOutShown = WasShown(
                "ColonyManagerRedux.Templates.JobsLeftOut".Translate(1, jobFile.FileTypeLabel, name)
            );
            Find.WindowStack.Windows.OfType<Dialog_ImportJobs>()
                .Single(w => !windowsBefore.Contains(w))
                .OnAccept();

            ExpectOnlyTheOtherJobs(scene);
            ExpectOneWarningNamingWhatIsMissing(problems);
            Expect.IsTrue(leftOutShown);
        }
        finally
        {
            foreach (
                var window in Find
                    .WindowStack.Windows.Where(w => !windowsBefore.Contains(w))
                    .ToList()
            )
            {
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            }
            tab.PostClose();
            Messages.Clear();
            File.Delete(path);
        }
    }

    [TestCase(Missing.Class)]
    [TestCase(Missing.Def)]
    [WarningsAllowed(NotLoadedWarning, LoadingVarsWarning)]
    public static void LoadingASavedGameKeepsTheOtherJobs(Missing missing)
    {
        using var scene = new ManagerScene();
        _ = AddJobs(scene);
        var harness = new ScribeRoundTrip.ManagerHarness(scene.Manager, scene.Manager.JobTracker);
        var xml = RemoveMod(ScribeRoundTrip.Save(harness), missing);

        var problems = Problems(() => ScribeRoundTrip.Load(xml, harness));

        ExpectOnlyTheOtherJobs(scene);
        ExpectOneWarningNamingWhatIsMissing(problems);
    }

    /// <summary>Loads jobs a gravship carries, saved as <paramref name="xml"/>.</summary>
    private static List<ManagerJob> LoadGravshipJobs(ManagerScene scene, string xml)
    {
        var thing = ThingMaker.MakeThing(
            DefDatabase<ThingDef>.GetNamedSilentFail("CM_ManagerDatabase")
        );
        var comp = thing.TryGetComp<CompManagerDatabase>();
        comp.JobTransferData = Encoding.UTF8.GetBytes(xml);
        return Verse_WorldComponent_GravshipController_LandingEnded.LoadJobs(comp, scene.Manager);
    }

    private static string SaveGravshipJobs(ManagerScene scene)
    {
        using var stream = new MemoryStream(
            Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(scene.Manager)
        );
        return XDocument.Load(stream).ToString();
    }

    [TestCase(Missing.Class)]
    [TestCase(Missing.Def)]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    [WarningsAllowed(NotLoadedWarning, LoadingVarsWarning)]
    public static void ALandingGravshipBringsTheOtherJobsAndTellsThePlayer(Missing missing)
    {
        using var scene = new ManagerScene();
        _ = AddJobs(scene);
        var xml = RemoveMod(SaveGravshipJobs(scene), missing);
        DeleteAllJobs(scene);
        List<ManagerJob> loaded = [];
        Messages.Clear();
        try
        {
            var problems = Problems(() => loaded = LoadGravshipJobs(scene, xml));

            Expect.AreEqual(2, loaded.Count);
            Expect.IsTrue(loaded.All(j => j is TestManagerJobB));
            ExpectOneWarningNamingWhatIsMissing(problems);
            Expect.IsTrue(WasShown(LeftOutOfGravship(1)));
        }
        finally
        {
            Messages.Clear();
        }
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    [WarningsAllowed(LeavingOutWarning, LoadingVarsWarning)]
    public static void ALandingGravshipLeavesOutAJobThatIsInvalid()
    {
        using var scene = new ManagerScene();
        scene.AddJob<ManagerJob_Production>("CM_ProductionManager").Recipe =
            DefDatabase<RecipeDef>.GetNamed("CookMealSimple");
        _ = scene.AddJob<TestManagerJobB>();
        var xml = SaveGravshipJobs(scene)
            .Replace(">CookMealSimple<", $">{MissingName}<", StringComparison.Ordinal);
        DeleteAllJobs(scene);
        List<ManagerJob> loaded = [];
        Messages.Clear();
        try
        {
            var problems = Problems(() => loaded = LoadGravshipJobs(scene, xml));

            Expect.AreEqual(1, loaded.Count);
            Expect.IsTrue(loaded.All(j => j is TestManagerJobB));
            ExpectOneWarningNamingWhatIsMissing(problems);
            Expect.IsTrue(WasShown(LeftOutOfGravship(1)));
        }
        finally
        {
            Messages.Clear();
        }
    }

    [Test]
    public static void AJobWithoutADefIsInvalid()
    {
        using var scene = new ManagerScene();
        var job = new TestManagerJobA(scene.Manager);
        Expect.IsTrue(job.IsValid);

        job._def = null!;

        Expect.IsFalse(job.IsValid);
    }

    [Test]
    public static void TheImportWindowDoesNotImportAnInvalidJob()
    {
        using var scene = new ManagerScene();
        var invalid = new TestManagerJobA(scene.Manager) { _manager = null! };
        var valid = new TestManagerJobB(scene.Manager);
        int? imported = null;
        var dialog = new Dialog_ImportJobs(
            scene.Manager,
            [invalid, valid],
            count => imported = count
        );
        Find.WindowStack.Add(dialog);
        try
        {
            // Read before OnAccept, which would fail on the invalid job.
            var selected = dialog.SelectedJobs.ToList();
            Expect.IsTrue(selected.SequenceEqual([valid]));
            if (selected.Count == 1)
            {
                dialog.OnAccept();
                Expect.AreEqual(1, imported);
            }
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(dialog, doCloseSound: false);
        }
    }
}
