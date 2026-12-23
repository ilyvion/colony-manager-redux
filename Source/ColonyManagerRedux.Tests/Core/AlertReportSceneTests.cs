// AlertReportSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// When each manager alert's <see cref="Alert.GetReport"/> is active: its setting, the days
/// threshold, and which culprits it points at.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class AlertReportSceneTests
{
    [OneTimeTearDown]
    public static void RemoveExtraMaps() => ExtraMapPool.RemoveAll();

    private const string SettlementName = "CMR alert report test settlement";
    private const string OtherSettlementName = "CMR alert report other settlement";
    private const string SuspendedLog = "Suspending manager job";

    private static ThingDef AIManager => DefDatabase<ThingDef>.GetNamed("CM_AIManager");

    private static ThingDef ManagerStation => DefDatabase<ThingDef>.GetNamed("CM_ManagerStation");

    private static Building SpawnAIManager(ManagerScene scene) =>
        scene.SpawnBuilding(AIManager, scene.Map.Center);

    private static Building SpawnManagerStation(ManagerScene scene) =>
        scene.SpawnBuilding(ManagerStation, scene.Map.Center + new IntVec3(5, 0, 0));

    [Test]
    public static void NoManagerIsHiddenWhileItsSettingIsOff()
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
        Expect.IsTrue(new Alert_NoManager().GetReport().active, "Shown while the setting is on");

        settings.ShowNoManagerAlert = false;

        Expect.IsFalse(new Alert_NoManager().GetReport().active);
    }

    [Test]
    public static void JobsNotUpdatingIsHiddenWhileItsSettingIsOff()
    {
        using var scene = new ManagerScene();
        AlertMapsSceneTests.SetUpJobsNotUpdatingAlert(scene, showNoManagerAlert: true);
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = SpawnAIManager(otherScene);
        _ = AlertMapsSceneTests.AddOverdueJob(otherScene);
        Expect.IsTrue(
            new Alert_JobsNotUpdating().GetReport().active,
            "Shown while the setting is on"
        );

        ColonyManagerReduxMod.Settings.ShowJobsNotUpdatingAlert = false;

        Expect.IsFalse(new Alert_JobsNotUpdating().GetReport().active);
    }

    [Test]
    public static void JobsNotUpdatingWaitsUntilAJobIsOverdueByTheSetNumberOfDays()
    {
        using var scene = new ManagerScene();
        AlertMapsSceneTests.SetUpJobsNotUpdatingAlert(scene, showNoManagerAlert: true);
        var settings = ColonyManagerReduxMod.Settings;
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = SpawnAIManager(otherScene);
        // Three days overdue.
        _ = AlertMapsSceneTests.AddOverdueJob(otherScene);

        settings.DaysBeforeShowingAlert = 3.5f;
        Expect.IsFalse(
            new Alert_JobsNotUpdating().GetReport().active,
            "Hidden while the job is overdue by less than the threshold"
        );

        settings.DaysBeforeShowingAlert = 2.5f;
        Expect.IsTrue(
            new Alert_JobsNotUpdating().GetReport().active,
            "Shown once the job is overdue by more than the threshold"
        );
    }

    [Test]
    public static void JobsNotUpdatingStillReportsAManagedMapWhileAnotherMapNeedsAManager()
    {
        using var scene = new ManagerScene();
        AlertMapsSceneTests.SetUpJobsNotUpdatingAlert(scene, showNoManagerAlert: true);
        using var managedScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = SpawnAIManager(managedScene);
        _ = AlertMapsSceneTests.AddOverdueJob(managedScene);
        using var unmanagedScene = new ManagerScene(scene.AddExtraMap(OtherSettlementName));
        _ = AlertMapsSceneTests.AddOverdueJob(unmanagedScene);
        Expect.IsTrue(new Alert_NoManager().GetReport().active, "The no manager alert is shown");

        var alert = new Alert_JobsNotUpdating();

        Expect.IsTrue(alert.GetReport().active);
        var explanation = alert.GetExplanation().RawText;
        Expect.IsTrue(
            explanation.Contains(SettlementName, StringComparison.Ordinal),
            "Names the map that has a manager"
        );
        Expect.IsFalse(
            explanation.Contains(OtherSettlementName, StringComparison.Ordinal),
            "Leaves out the map the no manager alert covers"
        );
    }

    [Test]
    public static void NoTableIsHiddenWhileItsSettingIsOff()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        AlertMapsSceneTests.ShowAlert(
            scene,
            () => settings.ShowNoTableAlert,
            v => settings.ShowNoTableAlert = v
        );
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();
        Expect.IsTrue(new Alert_NoTable().GetReport().active, "Shown while the setting is on");

        settings.ShowNoTableAlert = false;

        Expect.IsFalse(new Alert_NoTable().GetReport().active);
    }

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    public static void JobsErroredIsHiddenWhileItsSettingIsOff()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        AlertMapsSceneTests.ShowAlert(
            scene,
            () => settings.ShowJobsErroredAlert,
            v => settings.ShowJobsErroredAlert = v
        );
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        var thrower = otherScene.AddJob<TestManagerJobA>();
        thrower.Behavior = TestManagerJob.Mode.ThrowOnGatherSetup;
        thrower.Untouch();
        ManagerScene.RunToCompletion(otherScene.Manager.TryDoWork());
        Expect.IsTrue(new Alert_JobsErrored().GetReport().active, "Shown while the setting is on");

        settings.ShowJobsErroredAlert = false;

        Expect.IsFalse(new Alert_JobsErrored().GetReport().active);
    }

    [Test]
    public static void TableAndAIIsHiddenWhileItsSettingIsOff()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        AlertMapsSceneTests.ShowAlert(
            scene,
            () => settings.ShowNoTableNeededAlert,
            v => settings.ShowNoTableNeededAlert = v
        );
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = SpawnAIManager(otherScene);
        _ = SpawnManagerStation(otherScene);
        Expect.IsTrue(new Alert_TableAndAI().GetReport().active, "Shown while the setting is on");

        settings.ShowNoTableNeededAlert = false;

        Expect.IsFalse(new Alert_TableAndAI().GetReport().active);
    }

    [Test]
    public static void TableAndAIPointsOnlyAtStationsOnMapsWithAnAIManager()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        AlertMapsSceneTests.ShowAlert(
            scene,
            () => settings.ShowNoTableNeededAlert,
            v => settings.ShowNoTableNeededAlert = v
        );
        using var aiScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        var aiManager = SpawnAIManager(aiScene);
        var redundantStation = SpawnManagerStation(aiScene);
        using var stationOnlyScene = new ManagerScene(scene.AddExtraMap(OtherSettlementName));
        var neededStation = SpawnManagerStation(stationOnlyScene);

        var culprits = new Alert_TableAndAI().GetReport().AllCulprits.ToList();

        Expect.IsTrue(culprits.Contains(redundantStation), "The station next to an AI manager");
        Expect.IsFalse(
            culprits.Contains(neededStation),
            "Not the station on a map without an AI manager"
        );
        Expect.IsFalse(culprits.Contains(aiManager), "Not the AI manager itself");
    }
}
