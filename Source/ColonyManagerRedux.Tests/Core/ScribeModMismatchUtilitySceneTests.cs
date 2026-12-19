// ScribeModMismatchUtilitySceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Mod-list checks on template files whose meta header matches the active mods, lists a mod that
/// isn't running, or can't be read. Every template uses a unique <c>CMRTest-</c> name so the
/// player's own templates are never touched.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ScribeModMismatchUtilitySceneTests
{
    private const string LoadingVarsWarning = "during LoadingVars";
    private const string MetaHeaderInitError = "Exception while init loading meta header";
    private const string MetaHeaderPeekWarning = "Exception peeking meta header";
    private const string HeaderText = "CMRTest header";

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void MatchingFileIsNoMismatch()
    {
        using var scene = new ManagerScene();
        var path = SaveTemplate(scene);

        var mismatch = ScribeModMismatchUtility.TryDetectModMismatch(
            path,
            out var loadedModIds,
            out var loadedModNames
        );

        Expect.IsFalse(mismatch);
        Expect.AreEqual(0, loadedModIds.Count);
        Expect.AreEqual(0, loadedModNames.Count);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void MismatchedFileReportsTheFilesModList()
    {
        using var scene = new ManagerScene();
        var path = SaveTemplate(scene);
        ModMismatchFiles.AddNotRunningMod(path);
        var runningIds = LoadedModManager.RunningMods.Select(m => m.PackageId).ToList();

        var mismatch = ScribeModMismatchUtility.TryDetectModMismatch(
            path,
            out var loadedModIds,
            out var loadedModNames
        );

        Expect.IsTrue(mismatch);
        Expect.AreEqual(runningIds.Count + 1, loadedModIds.Count);
        Expect.AreEqual(loadedModIds.Count, loadedModNames.Count);
        Expect.AreEqual(ModMismatchFiles.NotRunningModId, loadedModIds.FirstOrDefault());
        Expect.AreEqual(ModMismatchFiles.NotRunningModName, loadedModNames.FirstOrDefault());
        Expect.IsTrue(
            runningIds.All(id => loadedModIds.Contains(id, StringComparer.OrdinalIgnoreCase)),
            $"File's mod list: {string.Join(", ", loadedModIds)}"
        );
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    [ErrorsAllowed(MetaHeaderInitError)]
    [WarningsAllowed(MetaHeaderPeekWarning)]
    public static void CorruptFileIsNoMismatchAndStopsScribing()
    {
        using var scene = new ManagerScene();
        var path = WriteCorruptTemplate(scene);

        var mismatch = true;
        List<string> loadedModIds = ["unset"];
        List<string> loadedModNames = ["unset"];
        var log = LogCapture.Run(() =>
            mismatch = ScribeModMismatchUtility.TryDetectModMismatch(
                path,
                out loadedModIds,
                out loadedModNames
            )
        );

        Expect.IsFalse(mismatch);
        Expect.AreEqual(0, loadedModIds.Count);
        Expect.AreEqual(0, loadedModNames.Count);
        ExpectLoggedOnce(log, LogType.Error, MetaHeaderInitError);
        ExpectLoggedOnce(log, LogType.Warning, MetaHeaderPeekWarning);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void MatchingFileLoadsWithoutADialog()
    {
        using var scene = new ManagerScene();
        var path = SaveTemplate(scene);
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            var loads = 0;
            ScribeModMismatchUtility.LoadWithModMismatchConfirmation(
                path,
                HeaderText,
                () => loads++
            );

            Expect.AreEqual(1, loads);
            Expect.IsNull(OpenedWindow(windowsBefore), "No dialog is shown");
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void MismatchedFileLoadsOnlyOnceThePlayerConfirms()
    {
        using var scene = new ManagerScene();
        var path = SaveTemplate(scene);
        ModMismatchFiles.AddNotRunningMod(path);
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            var loads = 0;
            ScribeModMismatchUtility.LoadWithModMismatchConfirmation(
                path,
                HeaderText,
                () => loads++
            );

            var dialog = OpenedWindow(windowsBefore) as Dialog_ScribeModMismatch;
            Expect.IsNotNull(dialog);
            Expect.AreEqual(0, loads, "Nothing is loaded before the player confirms");

            dialog?.LoadAnyway();

            Expect.AreEqual(1, loads);
            Expect.IsNull(OpenedWindow(windowsBefore), "Confirming closes the dialog");
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    [Test]
    [ErrorsAllowed(MetaHeaderInitError)]
    [WarningsAllowed(MetaHeaderPeekWarning)]
    public static void CorruptFileIsHandedToTheLoaderWithoutADialog()
    {
        using var scene = new ManagerScene();
        var path = WriteCorruptTemplate(scene);
        var windowsBefore = Find.WindowStack.Windows.ToHashSet();
        try
        {
            var loads = 0;
            var scribeModeAtLoad = LoadSaveMode.LoadingVars;
            ScribeModMismatchUtility.LoadWithModMismatchConfirmation(
                path,
                HeaderText,
                () =>
                {
                    loads++;
                    scribeModeAtLoad = Scribe.mode;
                }
            );

            Expect.AreEqual(1, loads);
            Expect.AreEqual(LoadSaveMode.Inactive, scribeModeAtLoad);
            Expect.IsNull(OpenedWindow(windowsBefore), "No dialog is shown");
        }
        finally
        {
            CloseOpenedWindows(windowsBefore);
        }
    }

    [Test]
    public static void LoadWithModMismatchConfirmationRejectsNullArguments()
    {
        _ = Expect.Throws<ArgumentNullException>(() =>
            ScribeModMismatchUtility.LoadWithModMismatchConfirmation("unused", null!, () => { })
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            ScribeModMismatchUtility.LoadWithModMismatchConfirmation("unused", HeaderText, null!)
        );
    }

    /// <summary>Saves a template of one job and returns its path.</summary>
    private static string SaveTemplate(ManagerScene scene)
    {
        var name = scene.NewTemplateName();
        var job = scene.AddJob<TestManagerJobA>();
        ManagerJobTemplates.SaveTemplate(scene.Manager, name, [job]);
        return ManagerJobTemplates.FilePath(name);
    }

    /// <summary>Writes a template file that isn't valid XML and returns its path.</summary>
    private static string WriteCorruptTemplate(ManagerScene scene)
    {
        var path = ManagerJobTemplates.FilePath(scene.NewTemplateName());
        File.WriteAllText(path, "<this is not><valid xml");
        return path;
    }

    private static void ExpectLoggedOnce(
        List<(string Message, LogType Type)> log,
        LogType type,
        string pattern
    )
    {
        var messages = log.Where(m => m.Type == type).Select(m => m.Message).ToList();
        Expect.AreEqual(
            1,
            messages.Count,
            $"{type} messages logged: {string.Join(" | ", messages)}"
        );
        Expect.IsTrue(
            messages.All(m => m.Contains(pattern, StringComparison.Ordinal)),
            $"{type} should contain '{pattern}': {string.Join(" | ", messages)}"
        );
    }

    private static Window? OpenedWindow(HashSet<Window> windowsBefore) =>
        Find.WindowStack.Windows.FirstOrDefault(w => !windowsBefore.Contains(w));

    private static void CloseOpenedWindows(HashSet<Window> windowsBefore)
    {
        foreach (
            var window in Find.WindowStack.Windows.Where(w => !windowsBefore.Contains(w)).ToList()
        )
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }
    }
}
