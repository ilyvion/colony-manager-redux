// ManagerTabImportExportSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Exporting and importing job saves through the Import/Export tab, with real files under the
/// job save folder. Every file uses a unique <c>CMRTest-</c> name and is deleted afterwards.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabImportExportSceneTests
{
    private const string SaveExtension = ".cmr";

    private static string JobSaveFolder => GenFilePaths.FolderUnderSaveData("ManagerJobs");

    private static string NewSaveName() => "CMRTest-" + Guid.NewGuid().ToString("N");

    private static string ExportedMessage(int count) =>
        "ColonyManagerRedux.ManagerJobsExported".Translate(count);

    [Test]
    public static void SuccessfulExportWritesTheFileAndReportsSuccess()
    {
        var path = Path.Combine(JobSaveFolder, NewSaveName() + SaveExtension);
        try
        {
            using var scene = new ManagerScene();
            var tab = new ManagerTab_ImportExport(scene.Manager);
            tab.PreOpen();
            try
            {
                tab.DoExport(Path.GetFileNameWithoutExtension(path));

                Expect.IsTrue(File.Exists(path), "The save file was written");
                Expect.IsTrue(
                    Messages.liveMessages.Any(m => m.text == ExportedMessage(0)),
                    "A success message was shown"
                );
            }
            finally
            {
                tab.PostClose();
                Messages.Clear();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [ErrorsAllowed(".*")]
    public static void FailedExportShowsAnErrorDialogAndNoSuccessMessage()
    {
        using var scene = new ManagerScene();
        var tab = new ManagerTab_ImportExport(scene.Manager);
        tab.PreOpen();
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        Messages.Clear();
        try
        {
            // The folder part of the name doesn't exist, so the file can't be created.
            tab.DoExport(NewSaveName() + "/" + NewSaveName());

            var opened = Find.WindowStack.Windows.Where(w => !windowsBefore.Contains(w)).ToList();
            Expect.AreEqual(1, opened.Count);
            Expect.IsTrue(opened.All(w => w is Dialog_MessageBox));
            Expect.IsFalse(
                Messages.liveMessages.Any(m => m.text == ExportedMessage(0)),
                "No success message after a failed export"
            );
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
            tab.PostClose();
            Messages.Clear();
        }
    }

    [Test]
    public static void TemplateModeExportWritesATemplate()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var tab = new ManagerTab_ImportExport(scene.Manager);
        tab.PreOpen();
        try
        {
            tab.SetMode(true);
            tab.DoExport(name);

            Expect.IsTrue(ManagerJobTemplates.TemplateExists(name));
            Expect.IsFalse(
                File.Exists(Path.Combine(JobSaveFolder, name + SaveExtension)),
                "No job save was written"
            );
        }
        finally
        {
            tab.PostClose();
            Messages.Clear();
        }
    }

    [Test]
    [WarningsAllowed("during LoadingVars")]
    public static void ImportOfASavedJobSaveOpensTheImportDialog()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        var name = NewSaveName();
        var path = Path.Combine(JobSaveFolder, name + SaveExtension);
        var tab = new ManagerTab_ImportExport(scene.Manager);
        tab.PreOpen();
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            Expect.IsTrue(ManagerTab_ImportExport.JobSaveFile.Save(scene.Manager, name, [job]));
            Expect.IsTrue(File.Exists(path), "The job save was written to the job save folder");

            tab.DoImport(new SaveFileInfo(new FileInfo(path)));

            var opened = Find.WindowStack.Windows.Where(w => !windowsBefore.Contains(w)).ToList();
            Expect.AreEqual(1, opened.Count);
            Expect.IsTrue(opened.All(w => w is Dialog_ImportJobs));
            Expect.IsTrue(scene.Manager.ScribeSameGameData);
            Expect.IsTrue(scene.Manager.ScribeSameMapData);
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
            File.Delete(path);
        }
    }

    private static ManagerJob_Trading AddConfiguredTradingJob(ManagerScene scene)
    {
        var job = scene.AddJob<ManagerJob_Trading>("CM_TradingManager");
        job.SellEntries.Add(new(ThingDefOf.Steel, TradeDirection.Sell) { Count = 50 });
        job.BuyEntries.Add(new(ThingDefOf.MedicineIndustrial, TradeDirection.Buy) { Count = 20 });
        job.Mode = TradeMode.AutoTrade;
        job.ReserveSilver = 123;
        job.ExcludeImpairedPawns = false;
        job.SendAutoTradeLetter = true;
        return job;
    }

    /// <summary>
    /// Expects the map's only Trading job to be another one than <paramref name="exported"/>,
    /// set up as <see cref="AddConfiguredTradingJob"/> does.
    /// </summary>
    private static void ExpectImportedTradingJob(ManagerScene scene, ManagerJob_Trading exported)
    {
        var jobs = scene.Manager.JobTracker.JobsOfType<ManagerJob_Trading>().ToList();
        Expect.AreEqual(1, jobs.Count);
        if (jobs.Count != 1)
        {
            return;
        }
        var job = jobs[0];
        Expect.IsFalse(ReferenceEquals(exported, job));
        Expect.IsTrue(job.IsManaged);
        Expect.IsTrue(
            job.AllEntries.Select(e => (e.Thing, e.Direction, e.Count))
                .SequenceEqual([
                    (ThingDefOf.Steel, TradeDirection.Sell, 50),
                    (ThingDefOf.MedicineIndustrial, TradeDirection.Buy, 20),
                ])
        );
        Expect.AreEqual(TradeMode.AutoTrade, job.Mode);
        Expect.AreEqual(123, job.ReserveSilver);
        Expect.IsFalse(job.ExcludeImpairedPawns);
        Expect.IsTrue(job.SendAutoTradeLetter);
    }

    [Test]
    [WarningsAllowed("during LoadingVars")]
    public static void TradingJobExportedAsAJobSaveIsImportedWithItsEntriesAndSettings()
    {
        using var scene = new ManagerScene();
        var job = AddConfiguredTradingJob(scene);
        var name = NewSaveName();
        var path = Path.Combine(JobSaveFolder, name + SaveExtension);
        var tab = new ManagerTab_ImportExport(scene.Manager);
        tab.PreOpen();
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            Expect.IsTrue(tab._jobs.Contains(job), "The Trading job is offered for export");
            tab._selectedJobs = [.. tab._jobs.Select(_ => MultiCheckboxState.On)];
            tab.DoExport(name);
            scene.Manager.JobTracker.Delete(job);

            tab.DoImport(new SaveFileInfo(new FileInfo(path)));
            Find.WindowStack.Windows.OfType<Dialog_ImportJobs>()
                .Single(w => !windowsBefore.Contains(w))
                .OnAccept();

            ExpectImportedTradingJob(scene, job);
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

    [Test]
    [WarningsAllowed("during LoadingVars")]
    public static void TradingJobSavedInATemplateIsAppliedWithItsEntriesAndSettings()
    {
        using var scene = new ManagerScene();
        var job = AddConfiguredTradingJob(scene);
        var name = scene.NewTemplateName();
        var tab = new ManagerTab_ImportExport(scene.Manager);
        tab.PreOpen();
        try
        {
            tab.SetMode(true);
            Expect.IsTrue(tab._jobs.Contains(job), "The Trading job is offered for templates");
            tab._selectedJobs = [.. tab._jobs.Select(_ => MultiCheckboxState.On)];
            tab.DoExport(name);
            scene.Manager.JobTracker.Delete(job);

            ManagerJobTemplates.ApplyTemplate(scene.Manager, name, _ => { });

            ExpectImportedTradingJob(scene, job);
        }
        finally
        {
            tab.PostClose();
            Messages.Clear();
        }
    }

    [Test]
    [ErrorsAllowed(".*")]
    [WarningsAllowed(".*")]
    public static void FailedImportShowsAnErrorDialogAndOpensNoImportDialog()
    {
        using var scene = new ManagerScene();
        var tab = new ManagerTab_ImportExport(scene.Manager);
        tab.PreOpen();
        _ = Directory.CreateDirectory(JobSaveFolder);
        var path = Path.Combine(JobSaveFolder, NewSaveName() + SaveExtension);
        File.WriteAllText(path, "<this is not><valid xml");
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            tab.DoImport(new SaveFileInfo(new FileInfo(path)));

            var opened = Find.WindowStack.Windows.Where(w => !windowsBefore.Contains(w)).ToList();
            Expect.AreEqual(1, opened.Count);
            Expect.IsTrue(opened.All(w => w is Dialog_MessageBox));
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
            tab.PostClose();
            File.Delete(path);
        }
    }
}
