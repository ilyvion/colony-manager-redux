// SettingsResetTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class SettingsResetTests
{
    private static ManagerDef Def(string defName) => DefDatabase<ManagerDef>.GetNamed(defName);

    private static ManagerDef TradingDef => Def("CM_TradingManager");
    private static ManagerDef LogsDef => Def("CM_LogsManager");
    private static ManagerDef MiningDef => Def("CM_MiningManager");
    private static ManagerDef ForestryDef => Def("CM_ForestryManager");

    private static void ChangeSharedSettings(Settings settings)
    {
        settings.DefaultUpdateIntervalTicks = GenDate.TicksPerHour;
        settings.NewJobsAreImmediatelyOutdated = !settings.NewJobsAreImmediatelyOutdated;
        settings.RecordHistoricalData = !settings.RecordHistoricalData;
        settings.NewJobsShouldBeResourceLocked = !settings.NewJobsShouldBeResourceLocked;
        settings.MaxDesignationsPerJob = 150;
        settings.JobTimeLimitHours = 7;
        settings.ShowInfoCardButtonsWherePossible = !settings.ShowInfoCardButtonsWherePossible;
        settings.DefaultTarget.TargetCount = 1234;
        settings.DefaultTarget.TargetMode = Trigger_Threshold.TargetModes.Scaled;
        settings.DefaultCountAllOnMap = !settings.DefaultCountAllOnMap;
        settings.DefaultCountInstalledBuildings = !settings.DefaultCountInstalledBuildings;
        settings.DefaultShouldCheckReachable = !settings.DefaultShouldCheckReachable;
        settings.DefaultUsePathBasedDistance = !settings.DefaultUsePathBasedDistance;
        settings.CustomUpdateIntervalTickList = [7777];
        settings.ShowNoManagerAlert = !settings.ShowNoManagerAlert;
        settings.ShowNoTableAlert = !settings.ShowNoTableAlert;
        settings.ShowNoTableNeededAlert = !settings.ShowNoTableNeededAlert;
        settings.ShowJobsErroredAlert = !settings.ShowJobsErroredAlert;
        settings.ShowJobsNotUpdatingAlert = !settings.ShowJobsNotUpdatingAlert;
        settings.DaysBeforeShowingAlert = 3f;
        settings.DaysBeforeShowingHighAlert = 4f;
        settings.DaysBeforeShowingCriticalAlert = 5f;
        _ = settings.DisabledManagers.Add(TradingDef);
        settings.AutoApplyDefaultTemplateOnFirstStation =
            !settings.AutoApplyDefaultTemplateOnFirstStation;
        settings.DefaultTemplateName = "Some template";
#if !v1_5
        settings.GravshipJobConflictResolution = GravshipJobConflictResolution.MergeJobs;
#endif // !v1_5
    }

    private static void ExpectDefaultSharedSettings(Settings settings)
    {
        var fresh = new Settings();
        Expect.AreEqual(fresh.DefaultUpdateIntervalTicks, settings.DefaultUpdateIntervalTicks);
        Expect.AreEqual(
            fresh.NewJobsAreImmediatelyOutdated,
            settings.NewJobsAreImmediatelyOutdated
        );
        Expect.AreEqual(fresh.RecordHistoricalData, settings.RecordHistoricalData);
        Expect.AreEqual(
            fresh.NewJobsShouldBeResourceLocked,
            settings.NewJobsShouldBeResourceLocked
        );
        Expect.AreEqual(fresh.MaxDesignationsPerJob, settings.MaxDesignationsPerJob);
        Expect.AreEqual(fresh.JobTimeLimitHours, settings.JobTimeLimitHours);
        Expect.AreEqual(
            fresh.ShowInfoCardButtonsWherePossible,
            settings.ShowInfoCardButtonsWherePossible
        );
        Expect.AreEqual(fresh.DefaultTarget.TargetCount, settings.DefaultTarget.TargetCount);
        Expect.AreEqual(fresh.DefaultTarget.TargetMode, settings.DefaultTarget.TargetMode);
        Expect.AreEqual(fresh.DefaultCountAllOnMap, settings.DefaultCountAllOnMap);
        Expect.AreEqual(
            fresh.DefaultCountInstalledBuildings,
            settings.DefaultCountInstalledBuildings
        );
        Expect.AreEqual(fresh.DefaultShouldCheckReachable, settings.DefaultShouldCheckReachable);
        Expect.AreEqual(fresh.DefaultUsePathBasedDistance, settings.DefaultUsePathBasedDistance);
        Expect.IsEmpty(settings.CustomUpdateIntervalTickList);
        Expect.AreEqual(fresh.ShowNoManagerAlert, settings.ShowNoManagerAlert);
        Expect.AreEqual(fresh.ShowNoTableAlert, settings.ShowNoTableAlert);
        Expect.AreEqual(fresh.ShowNoTableNeededAlert, settings.ShowNoTableNeededAlert);
        Expect.AreEqual(fresh.ShowJobsErroredAlert, settings.ShowJobsErroredAlert);
        Expect.AreEqual(fresh.ShowJobsNotUpdatingAlert, settings.ShowJobsNotUpdatingAlert);
        Expect.AreEqual(fresh.DaysBeforeShowingAlert, settings.DaysBeforeShowingAlert);
        Expect.AreEqual(fresh.DaysBeforeShowingHighAlert, settings.DaysBeforeShowingHighAlert);
        Expect.AreEqual(
            fresh.DaysBeforeShowingCriticalAlert,
            settings.DaysBeforeShowingCriticalAlert
        );
        Expect.IsEmpty(settings.DisabledManagers);
        Expect.AreEqual(
            fresh.AutoApplyDefaultTemplateOnFirstStation,
            settings.AutoApplyDefaultTemplateOnFirstStation
        );
        Expect.IsNull(settings.DefaultTemplateName);
#if !v1_5
        Expect.AreEqual(
            fresh.GravshipJobConflictResolution,
            settings.GravshipJobConflictResolution
        );
#endif // !v1_5
    }

    private static void ChangePerformanceSettings(Settings settings)
    {
        settings.OperationsPerTick = 3;
        settings.TicksBetweenOperations = 7;
        settings.ShowAdvancedPerformanceSettings = true;
        settings._coroutineOperationsPerTick["Some.Coroutine"] = 4;
        settings._coroutineTicksBetweenOperations["Some.Coroutine"] = 9;
    }

    private static void ExpectDefaultPerformanceSettings(Settings settings)
    {
        var fresh = new Settings();
        Expect.AreEqual(fresh.OperationsPerTick, settings.OperationsPerTick);
        Expect.AreEqual(fresh.TicksBetweenOperations, settings.TicksBetweenOperations);
        Expect.AreEqual(
            fresh.ShowAdvancedPerformanceSettings,
            settings.ShowAdvancedPerformanceSettings
        );
        Expect.IsEmpty(settings._coroutineOperationsPerTick);
        Expect.IsEmpty(settings._coroutineTicksBetweenOperations);
    }

    private static ManagerSettings_Trading Trading(Settings settings) =>
        settings.ManagerSettingsFor<ManagerSettings_Trading>(TradingDef)!;

    private static ManagerSettings_Logs Logs(Settings settings) =>
        settings.ManagerSettingsFor<ManagerSettings_Logs>(LogsDef)!;

    private static ManagerDefaultSettings_Mining Mining(Settings settings) =>
        settings.ManagerDefaultSettingsFor<ManagerDefaultSettings_Mining>(MiningDef)!;

    private static ManagerDefaultSettings_Forestry Forestry(Settings settings) =>
        settings.ManagerDefaultSettingsFor<ManagerDefaultSettings_Forestry>(ForestryDef)!;

    private static void ChangeManagerSettings(Settings settings)
    {
        Trading(settings).RefusedCommsRetryHours += 5;
        Logs(settings).KeepLogCount += 5;
    }

    private static void ChangeManagerDefaultSettings(Settings settings)
    {
        Mining(settings).DefaultAllowMining = !Mining(settings).DefaultAllowMining;
        Forestry(settings).DefaultSyncFilterAndAllowed = !Forestry(
            settings
        ).DefaultSyncFilterAndAllowed;
    }

    [Test]
    public static void ResetSharedSettingsResetsEverySettingOnTheSharedTab()
    {
        var settings = new Settings();
        ChangeSharedSettings(settings);

        settings.ResetSharedSettings();

        ExpectDefaultSharedSettings(settings);
    }

    [Test]
    public static void ResetSharedSettingsLeavesTheOtherTabsAlone()
    {
        var settings = new Settings();
        ChangePerformanceSettings(settings);
        ChangeManagerSettings(settings);
        ChangeManagerDefaultSettings(settings);

        settings.ResetSharedSettings();

        Expect.AreEqual(3, settings.OperationsPerTick);
        Expect.AreEqual(4, settings._coroutineOperationsPerTick["Some.Coroutine"]);
        Expect.AreEqual(
            new ManagerSettings_Trading().RefusedCommsRetryHours + 5,
            Trading(settings).RefusedCommsRetryHours
        );
        Expect.IsFalse(Mining(settings).DefaultAllowMining);
    }

    [Test]
    public static void ResetPerformanceSettingsResetsTheGlobalsAndRemovesEveryOverride()
    {
        var settings = new Settings();
        ChangePerformanceSettings(settings);

        settings.ResetPerformanceSettings();

        ExpectDefaultPerformanceSettings(settings);
    }

    [Test]
    public static void ResetPerformanceSettingsLeavesTheSharedTabAlone()
    {
        var settings = new Settings();
        settings.DefaultTarget.TargetCount = 1234;
        ChangePerformanceSettings(settings);

        settings.ResetPerformanceSettings();

        Expect.AreEqual(1234, settings.DefaultTarget.TargetCount);
    }

    [Test]
    public static void ResetManagerSettingsResetsOnlyThatManagersTab()
    {
        var settings = new Settings();
        ChangeManagerSettings(settings);
        var logsKeepCount = Logs(settings).KeepLogCount;

        settings.ResetManagerSettings(TradingDef);

        Expect.AreEqual(
            new ManagerSettings_Trading().RefusedCommsRetryHours,
            Trading(settings).RefusedCommsRetryHours
        );
        Expect.AreEqual(TradingDef, Trading(settings).Def);
        Expect.AreEqual(logsKeepCount, Logs(settings).KeepLogCount);
    }

    [Test]
    public static void ResetManagerDefaultSettingsResetsOnlyThatJobType()
    {
        var settings = new Settings();
        ChangeManagerDefaultSettings(settings);
        var forestrySync = Forestry(settings).DefaultSyncFilterAndAllowed;

        settings.ResetManagerDefaultSettings(MiningDef);

        Expect.IsTrue(Mining(settings).DefaultAllowMining);
        Expect.AreEqual(MiningDef, Mining(settings).Def);
        Expect.AreEqual(forestrySync, Forestry(settings).DefaultSyncFilterAndAllowed);
    }

    [Test]
    public static void ResetAllManagerDefaultSettingsResetsEveryJobType()
    {
        var settings = new Settings();
        ChangeManagerDefaultSettings(settings);
        ChangeManagerSettings(settings);

        settings.ResetAllManagerDefaultSettings();

        Expect.IsTrue(Mining(settings).DefaultAllowMining);
        Expect.IsTrue(Forestry(settings).DefaultSyncFilterAndAllowed);
        Expect.AreEqual(
            new ManagerSettings_Trading().RefusedCommsRetryHours + 5,
            Trading(settings).RefusedCommsRetryHours
        );
    }

    [Test]
    public static void ResetAllSettingsResetsEveryTab()
    {
        var settings = new Settings();
        ChangeSharedSettings(settings);
        ChangePerformanceSettings(settings);
        ChangeManagerSettings(settings);
        ChangeManagerDefaultSettings(settings);

        settings.ResetAllSettings();

        ExpectDefaultSharedSettings(settings);
        ExpectDefaultPerformanceSettings(settings);
        Expect.AreEqual(
            new ManagerSettings_Trading().RefusedCommsRetryHours,
            Trading(settings).RefusedCommsRetryHours
        );
        Expect.AreEqual(new ManagerSettings_Logs().KeepLogCount, Logs(settings).KeepLogCount);
        Expect.IsTrue(Mining(settings).DefaultAllowMining);
        Expect.IsTrue(Forestry(settings).DefaultSyncFilterAndAllowed);
    }
}
