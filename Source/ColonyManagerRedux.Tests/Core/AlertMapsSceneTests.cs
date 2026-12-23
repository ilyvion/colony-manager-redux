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
    [OneTimeTearDown]
    public static void RemoveExtraMaps() => ExtraMapPool.RemoveAll();

    private const string SettlementName = "CMR alert test settlement";
    private const string SuspendedLog = "Suspending manager job";

    internal static void ShowAlert(ManagerScene scene, Func<bool> get, Action<bool> set) =>
        scene.Set(get, set, true);

    /// <summary>
    /// Shows the jobs not updating alert for jobs one day overdue, and the no manager alert when
    /// <paramref name="showNoManagerAlert"/> is set.
    /// </summary>
    internal static void SetUpJobsNotUpdatingAlert(ManagerScene scene, bool showNoManagerAlert)
    {
        var settings = ColonyManagerReduxMod.Settings;
        ShowAlert(
            scene,
            () => settings.ShowJobsNotUpdatingAlert,
            v => settings.ShowJobsNotUpdatingAlert = v
        );
        scene.Set(
            () => settings.DaysBeforeShowingAlert,
            v => settings.DaysBeforeShowingAlert = v,
            1f
        );
        scene.Set(
            () => settings.ShowNoManagerAlert,
            v => settings.ShowNoManagerAlert = v,
            showNoManagerAlert
        );
    }

    /// <summary>A job on another home map that is three days past its update.</summary>
    internal static TestManagerJobA AddOverdueJob(ManagerScene scene)
    {
        var job = scene.AddJob<TestManagerJobA>();
        var tick =
            Find.TickManager.TicksGame - job.UpdateInterval.Ticks - (GenDate.TicksPerDay * 3);
        job._lastActionTick = tick;
        job._jobCreatedTick = tick;
        Expect.IsTrue(job.ShouldDoNow, "The backdated job is due");
        return job;
    }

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
    public static void JobsNotUpdatingReportsAnOverdueJobOnAnotherHomeMap()
    {
        using var scene = new ManagerScene();
        SetUpJobsNotUpdatingAlert(scene, showNoManagerAlert: true);
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = otherScene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("CM_AIManager"),
            otherScene.Map.Center
        );
        _ = AddOverdueJob(otherScene);

        var alert = new Alert_JobsNotUpdating();

        Expect.IsTrue(alert.GetReport().active);
        Expect.IsTrue(
            alert.GetExplanation().RawText.Contains(SettlementName, StringComparison.Ordinal)
        );
    }

    [Test]
    public static void JobsNotUpdatingSkipsAMapWithoutAManagerWhileTheNoManagerAlertIsOn()
    {
        using var scene = new ManagerScene();
        SetUpJobsNotUpdatingAlert(scene, showNoManagerAlert: true);
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = AddOverdueJob(otherScene);
        Expect.IsTrue(new Alert_NoManager().GetReport().active, "The no manager alert is shown");

        Expect.IsFalse(new Alert_JobsNotUpdating().GetReport().active);
    }

    [Test]
    public static void JobsNotUpdatingReportsAMapWithoutAManagerWhileTheNoManagerAlertIsOff()
    {
        using var scene = new ManagerScene();
        SetUpJobsNotUpdatingAlert(scene, showNoManagerAlert: false);
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        _ = AddOverdueJob(otherScene);

        var alert = new Alert_JobsNotUpdating();

        Expect.IsTrue(alert.GetReport().active);
        Expect.IsTrue(
            alert.GetExplanation().RawText.Contains(SettlementName, StringComparison.Ordinal)
        );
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

    // An error found while loading leaves the job unsuspended, but managers can't work on it.
    [Test]
    public static void OnlyTheErrorAlertReportsAnUnsuspendedJobWithAnError()
    {
        using var scene = new ManagerScene();
        SetUpJobsNotUpdatingAlert(scene, showNoManagerAlert: true);
        var settings = ColonyManagerReduxMod.Settings;
        ShowAlert(scene, () => settings.ShowNoTableAlert, v => settings.ShowNoTableAlert = v);
        ShowAlert(
            scene,
            () => settings.ShowJobsErroredAlert,
            v => settings.ShowJobsErroredAlert = v
        );
        using var otherScene = new ManagerScene(scene.AddExtraMap(SettlementName));
        AddOverdueJob(otherScene).CausedException = new InvalidOperationException("Found on load");

        Expect.IsFalse(new Alert_NoManager().GetReport().active, "No manager");
        Expect.IsFalse(new Alert_NoTable().GetReport().active, "No table");
        Expect.IsFalse(new Alert_JobsNotUpdating().GetReport().active, "Jobs not updating");
        Expect.IsTrue(new Alert_JobsErrored().GetReport().active, "Jobs errored");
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
        var configs = otherMap.autoSlaughterManager.configs;
        var config = new AutoSlaughterConfig { animal = cow.race, maxTotal = 5 };
        configs.Add(config);
        otherScene.OnDispose(() => _ = configs.Remove(config));
        var job = otherScene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = cow;

        var alert = new Alert_AutoslaughterOverlap();

        Expect.IsTrue(alert.GetReport().active);
        Expect.IsTrue(
            alert.GetExplanation().RawText.Contains(SettlementName, StringComparison.Ordinal)
        );
    }
}
