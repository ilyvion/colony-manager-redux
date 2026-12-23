// ManagerJobTemplatesSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving, loading and applying manager job templates through real files. Every template uses a
/// unique <c>CMRTest-</c> name so the player's own templates are never touched.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobTemplatesSceneTests
{
    private const string LoadingVarsWarning = "during LoadingVars";

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void SavedTemplateExistsAndIsListedInOrder()
    {
        using var scene = new ManagerScene();
        var second = scene.NewTemplateName("b");
        var first = scene.NewTemplateName("a");
        var job = scene.AddJob<TestManagerJobA>();

        ManagerJobTemplates.SaveTemplate(scene.Manager, second, [job]);
        ManagerJobTemplates.SaveTemplate(scene.Manager, first, [job]);

        Expect.IsTrue(ManagerJobTemplates.TemplateExists(first));
        var names = ManagerJobTemplates.GetTemplateNames();
        Expect.IsTrue(names.Contains(first) && names.Contains(second));
        Expect.IsTrue(names.IndexOf(first) < names.IndexOf(second));
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void LoadedTemplateJobsAreResetToTemplateState()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var a = scene.AddJob<TestManagerJobA>();
        var b = scene.AddJob<TestManagerJobB>();
        a.IsSuspended = true;
        a.State = ManagerJobState.Completed;

        ManagerJobTemplates.SaveTemplate(scene.Manager, name, scene.Manager.JobTracker.Jobs);
        List<ManagerJob>? loaded = null;
        ManagerJobTemplates.LoadTemplateJobs(scene.Manager, name, jobs => loaded = jobs);

        Expect.IsNotNull(loaded);
        if (loaded == null)
        {
            return;
        }
        Expect.AreEqual(2, loaded.Count);
        Expect.IsTrue(loaded[0] is TestManagerJobA && loaded[1] is TestManagerJobB);
        Expect.All(loaded, j => !j.IsSuspended && j.JobState == ManagerJobState.Active);
        Expect.All(loaded, j => j.Priority == 0);
        Expect.IsFalse(scene.Manager.JobTracker.HasJob(loaded[0]), "Loading does not add jobs");
        Expect.IsTrue(a.IsSuspended, "The source job is untouched");
        _ = b;
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void ApplyTemplateAddsEveryJobAsManaged()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var a = scene.AddJob<TestManagerJobA>();
        var b = scene.AddJob<TestManagerJobB>();
        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [a, b]);
        scene.Manager.JobTracker.Delete(a);
        scene.Manager.JobTracker.Delete(b);

        int? count = null;
        ManagerJobTemplates.ApplyTemplate(scene.Manager, name, added => count = added);

        Expect.AreEqual(2, count);
        Expect.AreEqual(2, scene.Manager.JobTracker.Jobs.Count());
        Expect.All(scene.Manager.JobTracker.Jobs, j => j.IsManaged);
        Expect.AreEqual(2, scene.Manager.JobTracker.MaxPriority + 1);
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void TemplateKeepsAPerColonistTarget()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var job = scene.AddJob<TestManagerJobA>();
        var trigger = new Trigger_Threshold(job)
        {
            TargetMode = Trigger_Threshold.TargetModes.Scaled,
            TargetPerUnit = 2.5f,
            TargetBase = 4,
        };
        ((TargetScaler_Colonists)trigger.Scaler).CountsGuests = true;
        job.SetTrigger(trigger);

        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [job]);
        List<ManagerJob>? loaded = null;
        ManagerJobTemplates.LoadTemplateJobs(scene.Manager, name, jobs => loaded = jobs);

        var loadedTrigger = loaded?.Single().Trigger as Trigger_Threshold;
        Expect.IsNotNull(loadedTrigger);
        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, loadedTrigger!.TargetMode);
        Expect.AreEqual(2.5f, loadedTrigger.TargetPerUnit);
        Expect.AreEqual(4, loadedTrigger.TargetBase);
        var colonists = loadedTrigger.Scaler as TargetScaler_Colonists;
        Expect.IsNotNull(colonists);
        Expect.IsFalse(colonists!.CountsPrisoners);
        Expect.IsTrue(colonists.CountsGuests);
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void TemplateKeepsATargetScaledWithBeds()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var job = scene.AddJob<TestManagerJobA>();
        var trigger = new Trigger_Threshold(job);
        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Beds);
        trigger.TargetPerUnit = 3f;
        var beds = (TargetScaler_Beds)trigger.Scaler;
        beds.Counted = TargetScaler_Beds.BedKinds.Prisoner | TargetScaler_Beds.BedKinds.Medical;
        job.SetTrigger(trigger);

        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [job]);
        List<ManagerJob>? loaded = null;
        ManagerJobTemplates.LoadTemplateJobs(scene.Manager, name, jobs => loaded = jobs);

        var loadedTrigger = loaded?.Single().Trigger as Trigger_Threshold;
        Expect.IsNotNull(loadedTrigger);
        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, loadedTrigger!.TargetMode);
        Expect.AreEqual(3f, loadedTrigger.TargetPerUnit);
        var loadedBeds = loadedTrigger.Scaler as TargetScaler_Beds;
        Expect.IsNotNull(loadedBeds);
        Expect.AreEqual(TargetScalerDefOf.CM_TargetScaler_Beds, loadedBeds!.def);
        Expect.AreEqual(
            TargetScaler_Beds.BedKinds.Prisoner | TargetScaler_Beds.BedKinds.Medical,
            loadedBeds.Counted
        );
    }

    [TestCase(false)]
    [TestCase(true)]
    [WarningsAllowed(LoadingVarsWarning, RemovedModScaler.Warning)]
    public static void TemplateScaledByARemovedModsScalerLoadsScaledWithColonistsWithoutErrors(
        bool classIsLoaded
    )
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var job = scene.AddJob<TestManagerJobA>();
        var trigger = new Trigger_Threshold(job);
        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Beds);
        trigger.TargetPerUnit = 3f;
        job.SetTrigger(trigger);
        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [job]);
        var path = ManagerJobTemplates.FilePath(name);
        File.WriteAllText(
            path,
            RemovedModScaler.ReplaceScalersIn(File.ReadAllText(path), classIsLoaded)
        );

        List<ManagerJob>? loaded = null;
        var errors = ManagerScene.CaptureErrors(() =>
            ManagerJobTemplates.LoadTemplateJobs(scene.Manager, name, jobs => loaded = jobs)
        );

        Expect.AreEqual("", string.Join("\n", errors));
        var loadedTrigger = loaded?.Single().Trigger as Trigger_Threshold;
        Expect.IsNotNull(loadedTrigger);
        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, loadedTrigger!.TargetMode);
        Expect.AreEqual(3f, loadedTrigger.TargetPerUnit);
        Expect.ReferencesAreEqual(
            TargetScalerDefOf.CM_TargetScaler_Colonists,
            loadedTrigger.Scaler.def
        );
    }

    [Test]
    public static void MissingTemplateReportsFileNotFoundWithoutError()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var loadedCalled = false;
        var appliedCalled = false;
        Exception? loadFailure = null;
        Exception? applyFailure = null;

        Expect.IsFalse(ManagerJobTemplates.TemplateExists(name));
        ManagerJobTemplates.LoadTemplateJobs(
            scene.Manager,
            name,
            _ => loadedCalled = true,
            ex => loadFailure = ex
        );
        ManagerJobTemplates.ApplyTemplate(
            scene.Manager,
            name,
            _ => appliedCalled = true,
            ex => applyFailure = ex
        );

        Expect.IsFalse(loadedCalled);
        Expect.IsFalse(appliedCalled);
        Expect.IsTrue(loadFailure is FileNotFoundException);
        Expect.IsTrue(applyFailure is FileNotFoundException);
        Expect.IsTrue(scene.Manager.JobTracker.HasNoJobs);
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void SaveTemplateRestoresScribingFlags()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var job = scene.AddJob<TestManagerJobA>();

        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [job]);
        Expect.IsTrue(scene.Manager.ScribeSameGameData);
        Expect.IsTrue(scene.Manager.ScribeSameMapData);

        ManagerJobTemplates.LoadTemplateJobs(scene.Manager, name, _ => { });
        Expect.IsTrue(scene.Manager.ScribeSameGameData);
        Expect.IsTrue(scene.Manager.ScribeSameMapData);
    }

    [Test]
    [ErrorsAllowed(MetaHeaderInitError, InitLoadingError, TemplateLoadError)]
    [WarningsAllowed(MetaHeaderPeekWarning)]
    public static void CorruptTemplateReportsFailureAndRestoresScribingFlags()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        File.WriteAllText(ManagerJobTemplates.FilePath(name), "<this is not><valid xml");

        List<ManagerJob>? loaded = null;
        Exception? failure = null;
        var log = LogCapture.Run(() =>
            ManagerJobTemplates.LoadTemplateJobs(
                scene.Manager,
                name,
                jobs => loaded = jobs,
                ex => failure = ex
            )
        );

        Expect.IsNull(loaded);
        Expect.IsTrue(failure is XmlException, $"Failure passed to onFailed: {failure}");
        ExpectLogged(log, LogType.Error, MetaHeaderInitError, InitLoadingError, TemplateLoadError);
        ExpectLogged(log, LogType.Warning, MetaHeaderPeekWarning);
        Expect.IsTrue(scene.Manager.ScribeSameGameData);
        Expect.IsTrue(scene.Manager.ScribeSameMapData);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    private const string MetaHeaderInitError = "Exception while init loading meta header";
    private const string MetaHeaderPeekWarning = "Exception peeking meta header";
    private const string InitLoadingError = "Exception while init loading file";
    private const string TemplateLoadError = "Exception while loading ";

    /// <summary>
    /// Expects the messages of <paramref name="type"/> in <paramref name="log"/> to be exactly
    /// one per pattern, in order, each containing its pattern.
    /// </summary>
    private static void ExpectLogged(
        List<(string Message, LogType Type)> log,
        LogType type,
        params string[] patterns
    )
    {
        var messages = log.Where(m => m.Type == type).Select(m => m.Message).ToList();
        Expect.AreEqual(
            patterns.Length,
            messages.Count,
            $"{type} messages logged: {string.Join(" | ", messages)}"
        );
        for (var i = 0; i < Math.Min(patterns.Length, messages.Count); i++)
        {
            Expect.IsTrue(
                messages[i].Contains(patterns[i], StringComparison.Ordinal),
                $"{type} {i} should contain '{patterns[i]}': {messages[i]}"
            );
        }
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void ApplyTemplateWithModMismatchAppliesOnlyOnceThePlayerConfirms()
    {
        using var scene = new ManagerScene();
        var name = SaveMismatchedTemplate(scene);
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            int? count = null;
            Exception? failure = null;
            ManagerJobTemplates.ApplyTemplate(
                scene.Manager,
                name,
                added => count = added,
                ex => failure = ex
            );

            var dialog = OpenedMismatchDialog(windowsBefore);
            Expect.IsNotNull(dialog);
            Expect.IsTrue(count == null, "Nothing is applied before the player confirms");
            Expect.IsTrue(scene.Manager.JobTracker.HasNoJobs);

            dialog?.LoadAnyway();

            Expect.AreEqual(2, count);
            Expect.IsNull(failure);
            Expect.AreEqual(2, scene.Manager.JobTracker.Jobs.Count());
            Expect.IsNull(OpenedMismatchDialog(windowsBefore), "Confirming closes the dialog");
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void LoadTemplateJobsWithModMismatchRunsNoCallbackWhenThePlayerCancels()
    {
        using var scene = new ManagerScene();
        var name = SaveMismatchedTemplate(scene);
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            var loadedCalled = false;
            var failedCalled = false;
            ManagerJobTemplates.LoadTemplateJobs(
                scene.Manager,
                name,
                _ => loadedCalled = true,
                _ => failedCalled = true
            );

            var dialog = OpenedMismatchDialog(windowsBefore);
            Expect.IsNotNull(dialog);
            if (dialog != null)
            {
                _ = Find.WindowStack.TryRemove(dialog, doCloseSound: false);
            }

            Expect.IsFalse(loadedCalled);
            Expect.IsFalse(failedCalled);
            Expect.IsTrue(scene.Manager.JobTracker.HasNoJobs);
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void ObsoleteApplyTemplateWithModMismatchAppliesOnceThePlayerConfirms()
    {
        using var scene = new ManagerScene();
        var name = SaveMismatchedTemplate(scene);
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
#pragma warning disable CS0618 // Type or member is obsolete
            var count = ManagerJobTemplates.ApplyTemplate(scene.Manager, name);
#pragma warning restore CS0618 // Type or member is obsolete

            Expect.IsTrue(count == null, "The result isn't known until the player confirms");
            OpenedMismatchDialog(windowsBefore)?.LoadAnyway();

            Expect.AreEqual(2, scene.Manager.JobTracker.Jobs.Count());
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    /// <summary>
    /// Saves a template of two jobs whose meta header lists an extra mod that isn't running, and
    /// removes the jobs from the manager.
    /// </summary>
    private static string SaveMismatchedTemplate(ManagerScene scene)
    {
        var name = scene.NewTemplateName();
        var a = scene.AddJob<TestManagerJobA>();
        var b = scene.AddJob<TestManagerJobB>();
        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [a, b]);
        scene.Manager.JobTracker.Delete(a);
        scene.Manager.JobTracker.Delete(b);

        ModMismatchFiles.AddNotRunningMod(ManagerJobTemplates.FilePath(name));
        return name;
    }

    private static Dialog_ScribeModMismatch? OpenedMismatchDialog(HashSet<Window> windowsBefore) =>
        Find
            .WindowStack.Windows.Where(w => !windowsBefore.Contains(w))
            .OfType<Dialog_ScribeModMismatch>()
            .FirstOrDefault();

    private static void CloseOpenedWindows(HashSet<Window> windowsBefore)
    {
        foreach (
            var window in Find.WindowStack.Windows.Where(w => !windowsBefore.Contains(w)).ToList()
        )
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }
    }

    [Test]
    [ErrorsAllowed(PreExportError)]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void ThrowingPreExportIsLoggedAndEveryJobIsStillSaved()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var failing = scene.Register(new TestTransferJob(scene.Manager));
        var other = scene.Register(new TestTransferJob(scene.Manager));
        failing.ThrowOnPreExport = true;
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            var saved = ManagerJobTemplates.JobFile.Save(scene.Manager, name, [failing, other]);

            Expect.IsTrue(saved);
            Expect.IsNull(OpenedWindow(windowsBefore), "No error dialog is shown");
            Expect.IsTrue(failing.Calls.Contains(nameof(ManagerJob.PostExport)));
            Expect.IsTrue(other.Calls.SequenceEqual(ExportCalls));
            List<ManagerJob>? loaded = null;
            ManagerJobTemplates.LoadTemplateJobs(scene.Manager, name, jobs => loaded = jobs);
            Expect.AreEqual(2, loaded?.Count);
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    [Test]
    [ErrorsAllowed(ExposeDataError)]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void FailedSaveKeepsTheExistingFileAndFinishesEveryExport()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var good = scene.AddJob<TestManagerJobA>();
        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [good]);
        var path = ManagerJobTemplates.FilePath(name);
        var before = File.ReadAllText(path);
        var exported = scene.Register(new TestTransferJob(scene.Manager));
        var failing = scene.Register(new TestTransferJob(scene.Manager));
        failing.BreakWriterOnExposeData = true;
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            var saved = ManagerJobTemplates.JobFile.Save(scene.Manager, name, [exported, failing]);

            Expect.IsFalse(saved);
            Expect.IsTrue(OpenedWindow(windowsBefore) is Dialog_MessageBox);
            Expect.AreEqual(before, File.ReadAllText(path), "The existing file is untouched");
            Expect.That(() => !LeftoverFiles(path).Any(), "No partial file is left behind");
            Expect.IsTrue(exported.Calls.SequenceEqual(ExportCalls));
            Expect.IsTrue(failing.Calls.SequenceEqual(ExportCalls));
            Expect.IsTrue(scene.Manager.ScribeSameGameData);
            Expect.IsTrue(scene.Manager.ScribeSameMapData);
            Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    [Test]
    [ErrorsAllowed(ExposeDataError)]
    public static void FailedSaveOfANewFileLeavesNoFileBehind()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var failing = scene.Register(new TestTransferJob(scene.Manager));
        failing.BreakWriterOnExposeData = true;
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            var saved = ManagerJobTemplates.JobFile.Save(scene.Manager, name, [failing]);

            Expect.IsFalse(saved);
            Expect.IsFalse(ManagerJobTemplates.TemplateExists(name));
            Expect.That(() => !LeftoverFiles(ManagerJobTemplates.FilePath(name)).Any());
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    private const string PreExportError = "during PreExport";
    private const string ExposeDataError = "TestTransferJob.ExposeData";

    private static readonly string[] ExportCalls =
    [
        nameof(ManagerJob.PreExport),
        nameof(ManagerJob.PostExport),
    ];

    /// <summary>
    /// Files in the template folder whose name starts with <paramref name="path"/>'s file name,
    /// other than the file itself.
    /// </summary>
    private static IEnumerable<string> LeftoverFiles(string path) =>
        Directory
            .GetFiles(ManagerJobTemplates.JobFile.Folder, Path.GetFileName(path) + "*")
            .Where(f => f != path);

    private static Window? OpenedWindow(HashSet<Window> windowsBefore) =>
        Find.WindowStack.Windows.FirstOrDefault(w => !windowsBefore.Contains(w));

    [Test]
    public static void SaveTemplateWithNullNameThrows()
    {
        using var scene = new ManagerScene();
        _ = Expect.Throws<ArgumentNullException>(() =>
            ManagerJobTemplates.SaveTemplate(scene.Manager, null!, [])
        );
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void DeleteRemovesTheFileAndIsANoOpTheSecondTime()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var job = scene.AddJob<TestManagerJobA>();
        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [job]);

        ManagerJobTemplates.DeleteTemplate(name);
        Expect.IsFalse(ManagerJobTemplates.TemplateExists(name));

        ManagerJobTemplates.DeleteTemplate(name);
        Expect.IsFalse(ManagerJobTemplates.TemplateExists(name));
    }

    [Test]
    public static void SaveTemplateWithAnEmptyNameShowsAnErrorDialogAndSavesNothing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        var namesBefore = ManagerJobTemplates.GetTemplateNames();
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            ManagerJobTemplates.SaveTemplate(scene.Manager, "", [job]);

            var opened = Find.WindowStack.Windows.Where(w => !windowsBefore.Contains(w)).ToList();
            Expect.AreEqual(1, opened.Count);
            Expect.IsTrue(opened.All(w => w is Dialog_MessageBox));
            Expect.That(() => ManagerJobTemplates.GetTemplateNames().SequenceEqual(namesBefore));
            Expect.IsTrue(scene.Manager.ScribeSameGameData);
            Expect.IsTrue(scene.Manager.ScribeSameMapData);
            Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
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
        }
    }
}
