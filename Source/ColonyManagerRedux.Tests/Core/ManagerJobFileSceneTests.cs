// ManagerJobFileSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving, loading and listing manager job files through real files, using the template
/// <see cref="ManagerJobFile"/>. Every file uses a unique <c>CMRTest-</c> name so the player's
/// own files are never touched.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobFileSceneTests
{
    private const string LoadingVarsWarning = "during LoadingVars";

    private static ManagerJobFile JobFile => ManagerJobTemplates.JobFile;

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void SavedJobsLoadBack()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var job = scene.AddJob<TestManagerJobA>();

        Expect.IsTrue(JobFile.Save(scene.Manager, name, [job]));
        Expect.IsTrue(JobFile.Exists(name));

        List<ManagerJob>? loaded = null;
        Exception? failure = null;
        JobFile.Load(scene.Manager, name, jobs => loaded = jobs, ex => failure = ex);

        Expect.IsNull(failure);
        Expect.IsNotNull(loaded);
        Expect.AreEqual(1, loaded?.Count ?? 0);
        Expect.IsTrue(loaded?[0] is TestManagerJobA);
        Expect.IsTrue(scene.Manager.ScribeSameGameData);
        Expect.IsTrue(scene.Manager.ScribeSameMapData);
    }

    [Test]
    [ErrorsAllowed(".*")]
    [WarningsAllowed(".*")]
    public static void FailedLoadReportsTheFailureAndRestoresScribingFlags()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        File.WriteAllText(JobFile.FilePath(name), "<this is not><valid xml");

        var loadedCalled = false;
        Exception? failure = null;
        JobFile.Load(scene.Manager, name, _ => loadedCalled = true, ex => failure = ex);

        Expect.IsFalse(loadedCalled);
        Expect.IsNotNull(failure);
        Expect.IsTrue(scene.Manager.ScribeSameGameData);
        Expect.IsTrue(scene.Manager.ScribeSameMapData);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void SaveRestoresThePreviousScribingFlags()
    {
        using var scene = new ManagerScene();
        var name = scene.NewTemplateName();
        var job = scene.AddJob<TestManagerJobA>();
        scene.Manager.ScribeSameMapData = false;
        try
        {
            _ = JobFile.Save(scene.Manager, name, [job]);

            Expect.IsFalse(scene.Manager.ScribeSameMapData);
            Expect.IsTrue(scene.Manager.ScribeSameGameData);
        }
        finally
        {
            scene.Manager.ScribeSameMapData = true;
        }
    }

    [Test]
    [ErrorsAllowed("Exception while init saving file")]
    public static void FailedSaveShowsAnErrorDialogAndReturnsFalse()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            // The folder part of the name doesn't exist, so the file can't be created.
            var name = "CMRTest-" + Guid.NewGuid().ToString("N") + "/x";

            Expect.IsFalse(JobFile.Save(scene.Manager, name, [job]));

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
        }
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void GetSaveFilesListsSavedFilesNewestFirst()
    {
        using var scene = new ManagerScene();
        var older = scene.NewTemplateName("older");
        var newer = scene.NewTemplateName("newer");
        var job = scene.AddJob<TestManagerJobA>();
        _ = JobFile.Save(scene.Manager, newer, [job]);
        _ = JobFile.Save(scene.Manager, older, [job]);
        File.SetLastWriteTime(JobFile.FilePath(older), DateTime.Now.AddDays(-1));

        var names = JobFile
            .GetSaveFiles()
            .Select(f => Path.GetFileNameWithoutExtension(f.FileInfo.Name))
            .ToList();

        Expect.IsTrue(names.Contains(older) && names.Contains(newer));
        Expect.IsTrue(names.IndexOf(newer) < names.IndexOf(older));
    }
}
