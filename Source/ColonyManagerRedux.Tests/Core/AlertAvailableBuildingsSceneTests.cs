// AlertAvailableBuildingsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The alerts about missing workspaces and managers only suggest buildings the colony has
/// researched.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class AlertAvailableBuildingsSceneTests
{
    [OneTimeTearDown]
    public static void RemoveExtraMaps() => ExtraMapPool.RemoveAll();

    private const string SettlementName = "CMR alert buildings test settlement";
    private const string OtherSettlementName = "CMR alert buildings other settlement";

    /// <summary>The managing research projects, lowest tier first.</summary>
    private static readonly string[] ResearchTiers =
    [
        "CMR_ManagingSpot",
        "CMR_ManagingDesk",
        "ManagingSoftware",
        "AdvancedManagingSoftware",
    ];

    private static string LabelOf(string defName) => DefDatabase<ThingDef>.GetNamed(defName).label;

    private static string AIManagerLabel => LabelOf("CM_AIManager");

    /// <summary>
    /// Finishes the <paramref name="finishedTiers"/> lowest tiers of managing research and
    /// unfinishes the others, until the scene is disposed.
    /// </summary>
    private static void SetResearch(ManagerScene scene, int finishedTiers)
    {
        var progress = Find.ResearchManager.progress;
        for (var i = 0; i < ResearchTiers.Length; i++)
        {
            var research = DefDatabase<ResearchProjectDef>.GetNamed(ResearchTiers[i]);
            var hadProgress = progress.TryGetValue(research, out var previousProgress);
            scene.OnDispose(() =>
            {
                if (hadProgress)
                {
                    progress[research] = previousProgress;
                }
                else
                {
                    _ = progress.Remove(research);
                }
            });
            progress[research] = i < finishedTiers ? research.Cost : 0f;
            Expect.AreEqual(i < finishedTiers, research.IsFinished, ResearchTiers[i]);
        }
    }

    private static Alert_NoTable ActiveNoTableAlert(ManagerScene scene, int finishedTiers)
    {
        var settings = ColonyManagerReduxMod.Settings;
        AlertMapsSceneTests.ShowAlert(
            scene,
            () => settings.ShowNoTableAlert,
            v => settings.ShowNoTableAlert = v
        );
        SetResearch(scene, finishedTiers);
        var alert = new Alert_NoTable();
        Expect.IsTrue(alert.GetReport().active, "The alert is shown");
        return alert;
    }

    private static void SpawnPersonaCore(ManagerScene scene)
    {
        var cell = scene.Map.Center;
        scene.Map.fogGrid.Unfog(cell);
        _ = scene.SpawnThing(ThingDefOf.AIPersonaCore, cell);
    }

    private static void ExpectContains(string text, string expected) =>
        Expect.IsTrue(
            text.Contains(expected, StringComparison.Ordinal),
            $"'{text}' contains '{expected}'"
        );

    private static void ExpectNotContains(string text, string unexpected) =>
        Expect.IsFalse(
            text.Contains(unexpected, StringComparison.Ordinal),
            $"'{text}' contains '{unexpected}'"
        );

    private static string ClickToBuild(string defName) =>
        LanguageData.Alerts.NoTable.ClickToBuild(LabelOf(defName)).RawText;

    [Test]
    public static void NoTableDoesNotSuggestAnyBuildingBeforeResearch()
    {
        using var scene = new ManagerScene();
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();

        var alert = ActiveNoTableAlert(scene, finishedTiers: 0);

        ExpectNotContains(alert.GetLabel(), AIManagerLabel);
        ExpectNotContains(alert.GetExplanation().RawText, AIManagerLabel);
        ExpectContains(
            alert.GetExplanation().RawText,
            LanguageData.Alerts.NoTable.NoTableResearched.RawText
        );
    }

    [TestCase(1, "CMR_ManagingSpot")]
    [TestCase(2, "CM_BasicManagerStation")]
    [TestCase(3, "CM_ManagerStation")]
    public static void NoTableNamesOnlyTheBestResearchedWorkspace(int finishedTiers, string defName)
    {
        using var scene = new ManagerScene();
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();

        var alert = ActiveNoTableAlert(scene, finishedTiers);
        var explanation = alert.GetExplanation().RawText;

        ExpectContains(alert.GetLabel(), LabelOf(defName));
        ExpectNotContains(alert.GetLabel(), AIManagerLabel);
        ExpectNotContains(explanation, AIManagerLabel);
        ExpectContains(explanation, ClickToBuild(defName));
    }

    [Test]
    public static void NoTableNamesBothButBuildsTheDeskWithoutAPersonaCore()
    {
        using var scene = new ManagerScene();
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();

        var alert = ActiveNoTableAlert(scene, finishedTiers: 4);

        ExpectContains(alert.GetLabel(), LabelOf("CM_ManagerStation"));
        ExpectContains(alert.GetLabel(), AIManagerLabel);
        ExpectContains(alert.GetExplanation().RawText, ClickToBuild("CM_ManagerStation"));
    }

    [Test]
    public static void NoTableBuildsTheAIManagerWithAPersonaCoreOnTheMap()
    {
        using var scene = new ManagerScene();
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();
        SpawnPersonaCore(otherScene);

        var alert = ActiveNoTableAlert(scene, finishedTiers: 4);

        ExpectContains(alert.GetLabel(), LabelOf("CM_ManagerStation"));
        ExpectContains(alert.GetLabel(), AIManagerLabel);
        ExpectContains(alert.GetExplanation().RawText, ClickToBuild("CM_AIManager"));
    }

    [Test]
    public static void NoTableIgnoresAPersonaCoreOnAnotherMap()
    {
        using var scene = new ManagerScene();
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();
        using var coreScene = new ManagerScene(scene.AddExtraMap(OtherSettlementName));
        SpawnPersonaCore(coreScene);

        var alert = ActiveNoTableAlert(scene, finishedTiers: 4);

        ExpectContains(alert.GetExplanation().RawText, ClickToBuild("CM_ManagerStation"));
    }

    [Test]
    public static void NoTableDoesNotRevealAFoggedPersonaCore()
    {
        using var scene = new ManagerScene();
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();
        SpawnPersonaCore(otherScene);
        otherScene.Fog(otherScene.Map.Center);

        var alert = ActiveNoTableAlert(scene, finishedTiers: 4);

        ExpectContains(alert.GetExplanation().RawText, ClickToBuild("CM_ManagerStation"));
    }

    [TestCase(3, false)]
    [TestCase(4, true)]
    public static void NoManagerMentionsTheAIManagerOnlyOnceResearched(
        int finishedTiers,
        bool mentioned
    )
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        AlertMapsSceneTests.ShowAlert(
            scene,
            () => settings.ShowNoManagerAlert,
            v => settings.ShowNoManagerAlert = v
        );
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();
        SetResearch(scene, finishedTiers);

        var alert = new Alert_NoManager();

        Expect.IsTrue(alert.GetReport().active, "The alert is shown");
        var explanation = alert.GetExplanation().RawText;
        ExpectContains(explanation, SettlementName);
        Expect.AreEqual(
            mentioned,
            explanation.Contains(AIManagerLabel, StringComparison.Ordinal),
            explanation
        );
    }
}
