// AlertMapsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The manager alerts check every player home map, not only the one being viewed.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class AlertMapsSceneTests
{
    private const string SettlementName = "CMR alert test settlement";
    private const string SuspendedLog = "Suspending manager job";

    private static void ShowAlert(ManagerScene scene, Func<bool> get, Action<bool> set) =>
        scene.Set(get, set, true);

    [Test]
    public static void NoManagerReportsAnotherHomeMap()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        ShowAlert(scene, () => settings.ShowNoManagerAlert, v => settings.ShowNoManagerAlert = v);
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();

        var alert = new Alert_NoManager();

        Expect.IsTrue(alert.GetReport().active);
        Expect.IsTrue(
            alert.GetExplanation().RawText.Contains(SettlementName, StringComparison.Ordinal)
        );
    }

    [Test]
    public static void NoManagerIgnoresAMapThatIsNotAHome()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        ShowAlert(scene, () => settings.ShowNoManagerAlert, v => settings.ShowNoManagerAlert = v);
        using var otherScene = new ManagerScene(scene.AddExtraMap());
        _ = otherScene.AddJob<TestManagerJobA>();

        Expect.IsFalse(new Alert_NoManager().GetReport().active);
    }

    [Test]
    public static void NoTableReportsAnotherHomeMap()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        ShowAlert(scene, () => settings.ShowNoTableAlert, v => settings.ShowNoTableAlert = v);
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.AddJob<TestManagerJobA>();

        var alert = new Alert_NoTable();

        Expect.IsTrue(alert.GetReport().active);
        Expect.IsTrue(
            alert.GetExplanation().RawText.Contains(SettlementName, StringComparison.Ordinal)
        );
    }

    [Test]
    [ErrorsAllowed(SuspendedLog)]
    public static void JobsErroredListsAJobOnAnotherHomeMap()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        ShowAlert(
            scene,
            () => settings.ShowJobsErroredAlert,
            v => settings.ShowJobsErroredAlert = v
        );
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        var thrower = otherScene.AddJob<TestManagerJobA>();
        thrower.Behavior = TestManagerJob.Mode.ThrowOnGatherSetup;
        thrower.Untouch();
        ManagerScene.RunToCompletion(otherScene.Manager.TryDoWork());

        var alert = new Alert_JobsErrored();

        Expect.IsTrue(alert.GetReport().active);
        Expect.IsTrue(
            alert.GetExplanation().RawText.Contains(SettlementName, StringComparison.Ordinal)
        );
    }

    [Test]
    public static void TableAndAIPointsAtAStationOnAnotherHomeMap()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        ShowAlert(
            scene,
            () => settings.ShowNoTableNeededAlert,
            v => settings.ShowNoTableNeededAlert = v
        );
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("CM_AIManager"),
            otherScene.Map.Center
        );
        var station = otherScene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("CM_ManagerStation"),
            otherScene.Map.Center + new IntVec3(5, 0, 0)
        );

        var report = new Alert_TableAndAI().GetReport();

        Expect.IsTrue(report.active);
        Expect.IsTrue(report.AllCulprits.Contains(station));
    }

    [Test]
    public static void AutoslaughterOverlapReportsAnotherHomeMap()
    {
        using var scene = new ManagerScene();
        var otherMap = scene.AddExtraMap(SettlementName);
        using var otherScene = new ManagerScene(otherMap);
        var cow = DefDatabase<PawnKindDef>.GetNamed("Cow");
        otherMap.autoSlaughterManager.configs.Add(
            new AutoSlaughterConfig { animal = cow.race, maxTotal = 5 }
        );
        var job = otherScene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = cow;

        var alert = new Alert_AutoslaughterOverlap();

        Expect.IsTrue(alert.GetReport().active);
        Expect.IsTrue(
            alert.GetExplanation().RawText.Contains(SettlementName, StringComparison.Ordinal)
        );
    }
}
