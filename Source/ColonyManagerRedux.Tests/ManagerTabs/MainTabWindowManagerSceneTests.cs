// MainTabWindowManagerSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="MainTabWindow_Manager.DefaultTab"/> and <see cref="MainTabWindow_Manager.PreOpen"/>
/// with managers disabled in the mod settings.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class MainTabWindowManagerSceneTests
{
    /// <summary>
    /// Disables every manager except <paramref name="keep"/> for the lifetime of
    /// <paramref name="scene"/>, and puts <see cref="MainTabWindow_Manager.CurrentTab"/> back on
    /// dispose.
    /// </summary>
    private static void DisableAllManagersExcept(ManagerScene scene, params ManagerTab[] keep)
    {
        var disabled = ColonyManagerReduxMod.Settings.DisabledManagers;
        HashSet<ManagerDef> before = [.. disabled];
        var originalTab = MainTabWindow_Manager.CurrentTab;
        scene.OnDispose(() =>
        {
            disabled.Clear();
            disabled.UnionWith(before);
            MainTabWindow_Manager.CurrentTab = originalTab;
        });

        disabled.Clear();
        disabled.UnionWith(
            DefDatabase<ManagerDef>.AllDefs.Where(d => !keep.Any(tab => tab.Def == d))
        );
    }

    private static ManagerTab Tab<TTab>(ManagerScene scene)
        where TTab : ManagerTab => scene.Manager.Tabs.OfType<TTab>().Single();

    [Test]
    public static void DefaultTabSkipsDisabledManagers()
    {
        using var scene = new ManagerScene();
        var hunting = Tab<ManagerTab_Hunting>(scene);
        DisableAllManagersExcept(scene, hunting);

        Expect.ReferencesAreEqual(hunting, MainTabWindow_Manager.DefaultTab);
    }

    [Test]
    public static void PreOpenMovesOffATabWhoseManagerIsDisabled()
    {
        using var scene = new ManagerScene();
        var hunting = Tab<ManagerTab_Hunting>(scene);
        var forestry = Tab<ManagerTab_Forestry>(scene);
        DisableAllManagersExcept(scene, hunting);
        MainTabWindow_Manager.CurrentTab = forestry;

        new MainTabWindow_Manager().PreOpen();

        Expect.ReferencesAreEqual(hunting, MainTabWindow_Manager.CurrentTab);
    }

    private sealed class NotEnabledTab(Manager manager) : ManagerTab(manager)
    {
        public override bool Enabled => false;
    }

    [Test]
    public static void PreOpenMovesOffATabThatIsNotEnabled()
    {
        using var scene = new ManagerScene();
        var hunting = Tab<ManagerTab_Hunting>(scene);
        DisableAllManagersExcept(scene, hunting);
        MainTabWindow_Manager.CurrentTab = new NotEnabledTab(scene.Manager);

        new MainTabWindow_Manager().PreOpen();

        Expect.ReferencesAreEqual(hunting, MainTabWindow_Manager.CurrentTab);
    }

    [Test]
    public static void PreOpenWithEveryManagerDisabledLeavesNoAvailableTab()
    {
        using var scene = new ManagerScene();
        DisableAllManagersExcept(scene);
        MainTabWindow_Manager.CurrentTab = Tab<ManagerTab_Hunting>(scene);

        new MainTabWindow_Manager().PreOpen();

        Expect.IsFalse(
            MainTabWindow_Manager.IsAvailable(MainTabWindow_Manager.CurrentTab),
            "no tab is available to show"
        );
    }
}
