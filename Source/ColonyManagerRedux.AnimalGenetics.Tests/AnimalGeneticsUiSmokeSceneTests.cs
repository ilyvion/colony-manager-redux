// AnimalGeneticsUiSmokeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.AnimalGenetics.Core;
using ColonyManagerRedux.Managers;
using ColonyManagerRedux.Tests;
using DevTools.Testing;

namespace ColonyManagerRedux.AnimalGenetics.Tests;

/// <summary>
/// Draws, for a few frames, the Livestock tab and Livestock Job Defaults page with Animal
/// Genetics' controls, and the Shared settings tab with the integration active: any exception in
/// their drawing code fails the test.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class AnimalGeneticsUiSmokeSceneTests
{
    private const string LivestockDefName = "CM_LivestockManager";

    private static ManagerScene NewScene()
    {
        var scene = new ManagerScene();
        UiSmoke.EnableAllManagers(scene);
        return scene;
    }

    private static ManagerJob_Livestock_AnimalGeneticsDefaultSettings Defaults() =>
        ManagerScene
            .DefaultSettings<ManagerDefaultSettings>(LivestockDefName)
            .CompDefaultSettings.OfType<ManagerJob_Livestock_AnimalGeneticsDefaultSettings>()
            .Single();

    // The gene bias section is only drawn while an override is on.
    private static readonly (bool taming, bool culling)[] OverrideStates =
    [
        (false, false),
        (true, false),
        (false, true),
    ];

    [Test]
    public static IEnumerator LivestockTabDrawsTheOverridesAndGeneBias()
    {
        using var scene = NewScene();
        _ = scene.SpawnAnimal(
            PawnKindDefOf.Muffalo,
            scene.Cells(1, 1, offsetX: -12, offsetZ: -12).First(),
            Faction.OfPlayer
        );
        var tab = scene.Manager.Tabs.OfType<ManagerTab_Livestock>().Single();
        var defaults = Defaults();

        foreach (var (taming, culling) in OverrideStates)
        {
            // A new job takes its overrides from the defaults.
            defaults.UseForTaming = taming;
            defaults.UseForCulling = culling;
            var job = scene.Register((ManagerJob_Livestock)tab.MakeNewJob(PawnKindDefOf.Muffalo)!);
            var comp = job.CompOfType<ManagerJob_Livestock_AnimalGenetics>();
            Expect.IsNotNull(comp, "The livestock job has no Animal Genetics comp");
            Expect.AreEqual(taming, comp!.UseForTaming);
            Expect.AreEqual(culling, comp.UseForCulling);

            yield return UiSmoke.DrawManagerTab(
                scene,
                tab,
                job,
                $"the Livestock tab (taming override {taming}, culling override {culling})"
            );
        }
    }

    [Test]
    public static IEnumerator LivestockJobDefaultsDrawTheOverridesAndGeneBias()
    {
        using var scene = NewScene();
        var settings = ManagerScene.DefaultSettings<ManagerDefaultSettings>(LivestockDefName);
        var defaults = Defaults();

        foreach (var (taming, culling) in OverrideStates)
        {
            defaults.UseForTaming = taming;
            defaults.UseForCulling = culling;

            yield return UiSmoke.Draw(
                settings.DoTabContents,
                $"the Livestock job defaults (taming override {taming}, culling override {culling})"
            );
        }
    }

    [Test]
    public static IEnumerator SharedSettingsTabDrawsTheActiveIntegration()
    {
        using var scene = NewScene();
        UiSmoke.IsolateSettingsTabs(scene);
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.AnimalGenetics.Status);

        yield return UiSmoke.DrawSettingsTab(ColonyManagerReduxMod.Settings.TabList[0]);
    }
}
