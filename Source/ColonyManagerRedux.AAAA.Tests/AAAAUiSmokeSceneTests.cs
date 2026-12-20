// AAAAUiSmokeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.AAAA.Core;
using ColonyManagerRedux.Managers;
using ColonyManagerRedux.Tests;
using DevTools.Testing;

namespace ColonyManagerRedux.AAAA.Tests;

/// <summary>
/// Draws, for a few frames, the manager tabs that show AAAA's evacuation toggles, the Job Defaults
/// pages with its evacuation section, and the Shared settings tab with the integration active: any
/// exception in their drawing code fails the test.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class AAAAUiSmokeSceneTests
{
    private static readonly string[] AreaJobDefNames =
    [
        "CM_HuntingManager",
        "CM_ForestryManager",
        "CM_LivestockManager",
        "CM_ForagingManager",
        "CM_MiningManager",
    ];

    private static ManagerScene NewScene()
    {
        var scene = new ManagerScene();
        UiSmoke.EnableAllManagers(scene);
        return scene;
    }

    private static TTab Tab<TTab>(ManagerScene scene)
        where TTab : ManagerTab => scene.Manager.Tabs.OfType<TTab>().Single();

    private static List<AAAAManagerJobCompField> Fields(ManagerJob job) =>
        [.. job.CompsOfType<AAAAManagerJobComp>().SelectMany(c => c.Fields)];

    // Draws a ticked toggle next to the unticked ones.
    private static void TurnOnFirstField(ManagerJob job)
    {
        var fields = Fields(job);
        Expect.IsTrue(fields.Count > 0, $"{job.Def.defName} has no AAAA evacuation fields");
        fields[0].UseAAAAEvacuation = true;
    }

    [Test]
    public static IEnumerator HuntingTabDrawsTheEvacuationToggle()
    {
        using var scene = NewScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        TurnOnFirstField(job);

        yield return UiSmoke.DrawManagerTab(
            scene,
            Tab<ManagerTab_Hunting>(scene),
            job,
            "the Hunting tab"
        );
    }

    [Test]
    public static IEnumerator ForestryTabDrawsTheEvacuationTogglesOfEachJobType()
    {
        using var scene = NewScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        TurnOnFirstField(job);
        var tab = Tab<ManagerTab_Forestry>(scene);

        foreach (var type in Enum.GetValues<ManagerJob_Forestry.ForestryJobType>())
        {
            job.Type = type;
            yield return UiSmoke.DrawManagerTab(scene, tab, job, $"the Forestry tab ({type})");
        }
    }

    [Test]
    public static IEnumerator LivestockTabDrawsEveryEvacuationToggle()
    {
        using var scene = NewScene();
        var husky = DefDatabase<PawnKindDef>.GetNamed("Husky");
        var tab = Tab<ManagerTab_Livestock>(scene);
        var job = scene.Register((ManagerJob_Livestock)tab.MakeNewJob(husky)!);
        job.TryTameMore = true;
        job.RestrictToArea = true;
        job.SendToCullingArea = true;
        job.SendToMilkingArea = true;
        job.SendToShearingArea = true;
        job.SendToTrainingArea = true;
        job.SendToTrainedArea = true;
        // Some fields on and some off, so the "all areas" toggle is drawn partially ticked.
        TurnOnFirstField(job);
        Expect.IsFalse(job.CompsOfType<AAAAManagerJobComp>().Single().AllShownFieldsUseEvacuation);

        yield return UiSmoke.DrawManagerTab(scene, tab, job, "the Livestock tab");
    }

    [Test]
    public static IEnumerator ForagingTabDrawsTheEvacuationToggle()
    {
        using var scene = NewScene();
        var job = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");
        TurnOnFirstField(job);

        yield return UiSmoke.DrawManagerTab(
            scene,
            Tab<ManagerTab_Foraging>(scene),
            job,
            "the Foraging tab"
        );
    }

    [Test]
    public static IEnumerator MiningTabDrawsTheEvacuationToggle()
    {
        using var scene = NewScene();
        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");
        TurnOnFirstField(job);

        yield return UiSmoke.DrawManagerTab(
            scene,
            Tab<ManagerTab_Mining>(scene),
            job,
            "the Mining tab"
        );
    }

    [Test]
    public static IEnumerator JobDefaultsPagesDrawTheEvacuationSection()
    {
        using var scene = NewScene();

        foreach (var defName in AreaJobDefNames)
        {
            var defaults = ManagerScene.DefaultSettings<ManagerDefaultSettings>(defName);
            var evacuation = defaults
                .CompDefaultSettings.OfType<AAAAManagerJobCompDefaultSettings>()
                .Single();
            evacuation.SetUseEvacuationFor(evacuation.Props.fields[0], true);

            yield return UiSmoke.Draw(defaults.DoTabContents, $"the job defaults of {defName}");
        }
    }

    [Test]
    public static IEnumerator SharedSettingsTabDrawsTheActiveIntegration()
    {
        using var scene = NewScene();
        UiSmoke.IsolateSettingsTabs(scene);
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.AAAA.Status);

        yield return UiSmoke.DrawSettingsTab(ColonyManagerReduxMod.Settings.TabList[0]);
    }
}
