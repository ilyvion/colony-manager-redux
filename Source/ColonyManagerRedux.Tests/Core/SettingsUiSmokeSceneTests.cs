// SettingsUiSmokeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Draws each tab of the mod settings, and each manager's job defaults, for a few frames: any
/// exception in their drawing code fails the test. They are drawn in a plain window rather than
/// the mod settings dialog, which writes the settings to disk when it closes.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class SettingsUiSmokeSceneTests
{
    private static ManagerScene NewScene()
    {
        var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;

        var disabled = settings.DisabledManagers;
        HashSet<ManagerDef> before = [.. disabled];
        scene.OnDispose(() =>
        {
            disabled.Clear();
            disabled.UnionWith(before);
        });
        disabled.Clear();

        // Rebuilt from the scene's manager settings on first use, and put back on dispose.
        scene.Set(() => settings.TabList, v => settings.TabList = v, null);
        var current = settings.TabList[0].CurrentTab;
        var previous = current();
        scene.OnDispose(() => current() = previous);

        return scene;
    }

    private static IEnumerator DrawSettingsTab(ilyvion.Laboratory.UI.TabRecord record)
    {
        record.CurrentTab() = record.Tab;
        yield return UiSmoke.Draw(
            ColonyManagerReduxMod.Settings.DoSettingsWindowContents,
            $"the {record.Tab.Title} settings tab"
        );
    }

    [Test]
    public static IEnumerator EachSettingsTabDraws()
    {
        using var scene = NewScene();

        foreach (var record in ColonyManagerReduxMod.Settings.TabList)
        {
            yield return DrawSettingsTab(record);
        }
    }

    [Test]
    public static IEnumerator PerformanceTabDrawsTheAdvancedSettings()
    {
        using var scene = NewScene();
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(
            () => settings.ShowAdvancedPerformanceSettings,
            v => settings.ShowAdvancedPerformanceSettings = v,
            true
        );

        yield return DrawSettingsTab(
            settings.TabList.Single(r => r.Tab.GetType().Name == "PerformanceSettings")
        );
    }

    [Test]
    public static IEnumerator EachJobDefaultsPageDraws()
    {
        using var scene = NewScene();

        foreach (var defaultSettings in ColonyManagerReduxMod.Settings._managerDefaultSettings)
        {
            yield return UiSmoke.Draw(
                defaultSettings.DoTabContents,
                $"the job defaults of {defaultSettings.Def.defName}"
            );
        }
    }

    [Test]
    public static IEnumerator LivestockJobDefaultsDrawAnOverride()
    {
        using var scene = NewScene();
        var defaults = ManagerScene.DefaultSettings<ManagerDefaultSettings_Livestock>(
            "CM_LivestockManager"
        );
        var @override = new PawnKindSettings(PawnKindDefOf.Muffalo, defaults.defaults)
        {
            settings = defaults,
        };
        defaults.overrides[PawnKindDefOf.Muffalo] = @override;
        defaults._currentLivestockSettingsTab = 0;
        defaults.currentOverrideTab = @override;

        yield return UiSmoke.Draw(defaults.DoTabContents, "the Livestock job defaults override");
    }
}
