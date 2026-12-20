// UiSmoke.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Opens windows in the live game and lets them draw a few frames, for smoke tests of IMGUI code.
/// A draw that throws fails the test: <see cref="Window"/> logs the exception as an error.
/// </summary>
internal static class UiSmoke
{
    /// <summary>Completed repaint passes a window must draw.</summary>
    public const int RepaintsToDraw = 3;

    private const int MaxFrames = 300;

    private static Window? _watched;
    private static int _repaints;

    private static void CountRepaint(Window __instance)
    {
        if (__instance == _watched && Event.current.type == EventType.Repaint)
        {
            _repaints++;
        }
    }

    /// <summary>
    /// Opens <paramref name="window"/> with <paramref name="open"/>, waits until it has drawn
    /// <see cref="RepaintsToDraw"/> repaint passes without throwing, and closes it again.
    /// </summary>
    public static IEnumerator DrawWindow(Window window, Action open, string what)
    {
        _watched = window;
        _repaints = 0;
        using var hook = new ScopedMethodHook(
            AccessTools.Method(window.GetType(), nameof(Window.DoWindowContents)),
            postfix: new HarmonyMethod(typeof(UiSmoke), nameof(CountRepaint))
        );
        try
        {
            open();
            for (var frame = 0; frame < MaxFrames && _repaints < RepaintsToDraw; frame++)
            {
                yield return null;
            }
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            _watched = null;
        }

        Expect.IsTrue(
            _repaints >= RepaintsToDraw,
            $"{what} drew {RepaintsToDraw} frames without throwing (it drew {_repaints})"
        );
    }

    /// <summary>
    /// Draws <paramref name="draw"/> as the contents of a plain window for a few frames.
    /// </summary>
    public static IEnumerator Draw(Action<Rect> draw, string what)
    {
        var window = new HostWindow(draw);
        return DrawWindow(window, () => Find.WindowStack.Add(window), what);
    }

    /// <summary>
    /// Enables every manager for the life of <paramref name="scene"/>: which manager tabs and Job
    /// Defaults pages are shown depends on the managers disabled in the mod settings.
    /// </summary>
    public static void EnableAllManagers(ManagerScene scene)
    {
        var disabled = ColonyManagerReduxMod.Settings.DisabledManagers;
        HashSet<ManagerDef> before = [.. disabled];
        scene.OnDispose(() =>
        {
            disabled.Clear();
            disabled.UnionWith(before);
        });
        disabled.Clear();
    }

    /// <summary>
    /// Opens the manager window through its main button on <paramref name="tab"/>, with
    /// <paramref name="selected"/> selected if given, and lets it draw a few frames.
    /// </summary>
    public static IEnumerator DrawManagerTab(
        ManagerScene scene,
        ManagerTab tab,
        ManagerJob? selected,
        string what
    )
    {
        scene.Set(
            () => MainTabWindow_Manager.CurrentTab,
            v => MainTabWindow_Manager.CurrentTab = v,
            tab
        );
        if (selected != null)
        {
            scene.Set(() => tab.Selected, v => tab.Selected = v, selected);
        }

        var button = DefDatabase<MainButtonDef>.GetNamed("ColonyManagerRedux_Manager");
        yield return DrawWindow(
            button.TabWindow,
            () => Find.MainTabsRoot.SetCurrentTab(button, playSound: false),
            what
        );

        Expect.ReferencesAreEqual(
            tab,
            MainTabWindow_Manager.CurrentTab,
            $"The window stayed on {what} instead of moving to another tab."
        );
    }

    /// <summary>
    /// Makes the mod settings' tab list rebuild from <paramref name="scene"/>'s manager settings
    /// on first use, and puts the list and its selected tab back when the scene is disposed.
    /// </summary>
    public static void IsolateSettingsTabs(ManagerScene scene)
    {
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(() => settings.TabList, v => settings.TabList = v, null);
        var current = settings.TabList[0].CurrentTab;
        var previous = current();
        scene.OnDispose(() => current() = previous);
    }

    /// <summary>
    /// Selects <paramref name="record"/> in the mod settings and draws them for a few frames, in a
    /// plain window rather than the mod settings dialog, which writes the settings to disk when it
    /// closes.
    /// </summary>
    public static IEnumerator DrawSettingsTab(ilyvion.Laboratory.UI.TabRecord record)
    {
        record.CurrentTab() = record.Tab;
        return Draw(
            ColonyManagerReduxMod.Settings.DoSettingsWindowContents,
            $"the {record.Tab.Title} settings tab"
        );
    }

    private sealed class HostWindow(Action<Rect> draw) : Window
    {
        public override Vector2 InitialSize => new(900f, 700f);

        public override void DoWindowContents(Rect inRect) => draw(inRect);
    }
}
