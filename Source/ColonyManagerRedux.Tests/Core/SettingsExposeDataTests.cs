// SettingsExposeDataTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="Settings.ExposeData"/> through in-memory Scribe streams, so the player's real
/// settings file is never touched.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class SettingsExposeDataTests
{
    private const string EmptyDocument = "<?xml version=\"1.0\" encoding=\"utf-8\"?><root />";

    private static Settings LoadFrom(string xml)
    {
        var settings = new Settings();
        ScribeRoundTrip.Load(xml, settings);
        return settings;
    }

    private static string Document(string body) =>
        $"<?xml version=\"1.0\" encoding=\"utf-8\"?><root>{body}</root>";

    [Test]
    public static void EmptyDocumentLoadsEveryDefault()
    {
        var settings = LoadFrom(EmptyDocument);

        Expect.AreEqual(GenDate.TicksPerDay, settings.DefaultUpdateIntervalTicks);
        Expect.AreEqual(UpdateInterval.Daily.Ticks, settings.DefaultUpdateInterval.Ticks);
        Expect.AreEqual(500, settings.DefaultTarget.TargetCount);
        Expect.AreEqual(Trigger_Threshold.TargetModes.Fixed, settings.DefaultTarget.TargetMode);
        Expect.AreEqual(true, settings.DefaultShouldCheckReachable);
        Expect.AreEqual(false, settings.DefaultUsePathBasedDistance);
        Expect.AreEqual(false, settings.DefaultCountAllOnMap);
        Expect.AreEqual(false, settings.DefaultCountInstalledBuildings);
        Expect.AreEqual(true, settings.NewJobsAreImmediatelyOutdated);
        Expect.AreEqual(true, settings.RecordHistoricalData);
        Expect.AreEqual(true, settings.NewJobsShouldBeResourceLocked);
        Expect.AreEqual(true, settings.ShowInfoCardButtonsWherePossible);
        Expect.AreEqual(0, settings.MaxDesignationsPerJob);
        Expect.AreEqual(12, settings.JobTimeLimitHours);
        Expect.AreEqual(true, settings.AutoApplyDefaultTemplateOnFirstStation);
        Expect.IsNull(settings.DefaultTemplateName);
        Expect.AreEqual(true, settings.ShowNoManagerAlert);
        Expect.AreEqual(true, settings.ShowNoTableAlert);
        Expect.AreEqual(true, settings.ShowJobsNotUpdatingAlert);
        Expect.AreEqual(0.5f, settings.DaysBeforeShowingAlert);
        Expect.AreEqual(1f, settings.DaysBeforeShowingHighAlert);
        Expect.AreEqual(2f, settings.DaysBeforeShowingCriticalAlert);
        Expect.AreEqual(true, settings.ShowNoTableNeededAlert);
        Expect.AreEqual(true, settings.ShowJobsErroredAlert);
        Expect.AreEqual(
            GravshipJobConflictResolution.AlwaysAsk,
            settings.GravshipJobConflictResolution
        );
        Expect.AreEqual(10, settings.OperationsPerTick);
        Expect.AreEqual(0, settings.TicksBetweenOperations);
        Expect.AreEqual(false, settings.ShowAdvancedPerformanceSettings);
    }

    [Test]
    public static void MissingCollectionsLoadAsEmptyNotNull()
    {
        var settings = LoadFrom(EmptyDocument);

        Expect.IsNotNull(settings.DisabledManagers);
        Expect.IsEmpty(settings.DisabledManagers);
        Expect.IsNotNull(settings.CustomUpdateIntervalTickList);
        Expect.IsEmpty(settings.CustomUpdateIntervalTickList);
    }

    [Test]
    public static void ADisabledManagerOfAMissingModIsIgnoredAndDisabledAgainOnceTheModIsBack()
    {
        var def = DefDatabase<ManagerDef>.GetNamed("CM_HuntingManager");
        Settings settings = new();
        void Load(string xml)
        {
            RemovedMod.ExpectNoProblems(() => settings = LoadFrom(xml));
        }

        Load(
            Document(
                $"<disabledManagers><li>{RemovedMod.DefName}</li><li>{def.defName}</li></disabledManagers>"
            )
        );
        Expect.That(() => settings.DisabledManagers.SequenceEqual([def]));
        settings.DisabledManagers.Clear();

        Load(ScribeRoundTrip.Save(settings));
        Expect.IsEmpty(settings.DisabledManagers);

        Load(
            RemovedMod.Rename(
                ScribeRoundTrip.Save(settings),
                RemovedMod.DefName,
                "CM_MiningManager"
            )
        );
        Expect.AreEqual("CM_MiningManager", settings.DisabledManagers.Single().defName);
    }

    [Test]
    public static void ResettingTheSharedSettingsForgetsADisabledManagerOfAMissingMod()
    {
        var settings = LoadFrom(
            Document($"<disabledManagers><li>{RemovedMod.DefName}</li></disabledManagers>")
        );

        settings.ResetSharedSettings();

        Expect.IsFalse(
            ScribeRoundTrip.Save(settings).Contains(RemovedMod.DefName, StringComparison.Ordinal)
        );
    }

    [Test]
    public static void LoadDropsZeroDuplicateAndBuiltInCustomUpdateIntervals()
    {
        var settings = LoadFrom(
            Document(
                "<customUpdateIntervalTickList>"
                    + "<li>1800</li><li>0</li><li>600</li><li>1800</li>"
                    + $"<li>{GenDate.TicksPerDay}</li><li>-5</li>"
                    + "</customUpdateIntervalTickList>"
            )
        );

        Expect.That(() => settings.CustomUpdateIntervalTickList.SequenceEqual([600, 1800]));
    }

    [Test]
    public static void ChangedValuesRoundTrip()
    {
        var saved = new Settings
        {
            DefaultTarget = new() { TargetCount = 123 },
            DefaultShouldCheckReachable = false,
            DefaultUsePathBasedDistance = true,
            DefaultCountAllOnMap = true,
            DefaultCountInstalledBuildings = true,
            NewJobsAreImmediatelyOutdated = false,
            RecordHistoricalData = false,
            NewJobsShouldBeResourceLocked = false,
            ShowInfoCardButtonsWherePossible = false,
            MaxDesignationsPerJob = 40,
            JobTimeLimitHours = 0,
            AutoApplyDefaultTemplateOnFirstStation = false,
            DefaultTemplateName = "My template",
            ShowNoManagerAlert = false,
            ShowNoTableAlert = false,
            ShowJobsNotUpdatingAlert = false,
            DaysBeforeShowingAlert = 1.5f,
            DaysBeforeShowingHighAlert = 2.5f,
            DaysBeforeShowingCriticalAlert = 3.5f,
            ShowNoTableNeededAlert = false,
            ShowJobsErroredAlert = false,
            GravshipJobConflictResolution = GravshipJobConflictResolution.MergeJobs,
            OperationsPerTick = 25,
            TicksBetweenOperations = 3,
            ShowAdvancedPerformanceSettings = true,
            CustomUpdateIntervalTickList = [600, 1800],
        };
        _ = saved.DisabledManagers.Add(DefDatabase<ManagerDef>.AllDefsListForReading[0]);

        var loaded = new Settings();
        ScribeRoundTrip.Run(saved, loaded);

        Expect.AreEqual(123, loaded.DefaultTarget.TargetCount);
        Expect.AreEqual(false, loaded.DefaultShouldCheckReachable);
        Expect.AreEqual(true, loaded.DefaultUsePathBasedDistance);
        Expect.AreEqual(true, loaded.DefaultCountAllOnMap);
        Expect.AreEqual(true, loaded.DefaultCountInstalledBuildings);
        Expect.AreEqual(false, loaded.NewJobsAreImmediatelyOutdated);
        Expect.AreEqual(false, loaded.RecordHistoricalData);
        Expect.AreEqual(false, loaded.NewJobsShouldBeResourceLocked);
        Expect.AreEqual(false, loaded.ShowInfoCardButtonsWherePossible);
        Expect.AreEqual(40, loaded.MaxDesignationsPerJob);
        Expect.AreEqual(0, loaded.JobTimeLimitHours);
        Expect.AreEqual(false, loaded.AutoApplyDefaultTemplateOnFirstStation);
        Expect.AreEqual("My template", loaded.DefaultTemplateName);
        Expect.AreEqual(false, loaded.ShowNoManagerAlert);
        Expect.AreEqual(false, loaded.ShowNoTableAlert);
        Expect.AreEqual(false, loaded.ShowJobsNotUpdatingAlert);
        Expect.AreEqual(1.5f, loaded.DaysBeforeShowingAlert);
        Expect.AreEqual(2.5f, loaded.DaysBeforeShowingHighAlert);
        Expect.AreEqual(3.5f, loaded.DaysBeforeShowingCriticalAlert);
        Expect.AreEqual(false, loaded.ShowNoTableNeededAlert);
        Expect.AreEqual(false, loaded.ShowJobsErroredAlert);
        Expect.AreEqual(
            GravshipJobConflictResolution.MergeJobs,
            loaded.GravshipJobConflictResolution
        );
        Expect.AreEqual(25, loaded.OperationsPerTick);
        Expect.AreEqual(3, loaded.TicksBetweenOperations);
        Expect.AreEqual(true, loaded.ShowAdvancedPerformanceSettings);
        Expect.That(() => loaded.CustomUpdateIntervalTickList.SequenceEqual([600, 1800]));
        Expect.AreEqual(1, loaded.DisabledManagers.Count);
        Expect.IsTrue(
            loaded.DisabledManagers.Contains(DefDatabase<ManagerDef>.AllDefsListForReading[0])
        );
    }

    [Test]
    public static void SettingsSavedWithOnlyADefaultTargetCountKeepItAsAFixedTarget()
    {
        var settings = LoadFrom(
            Document(
                "<defaultTargetCount>123</defaultTargetCount>"
                    + "<jobDefaultSettings>"
                    + "<li Class=\"ColonyManagerRedux.Managers.ManagerDefaultSettings_Mining\">"
                    + "<def>CM_MiningManager</def>"
                    + "</li>"
                    + "</jobDefaultSettings>"
            )
        );

        Expect.AreEqual(Trigger_Threshold.TargetModes.Fixed, settings.DefaultTarget.TargetMode);
        Expect.AreEqual(123, settings.DefaultTarget.TargetCount);
        Expect.IsNull(
            settings
                .ManagerDefaultSettingsFor<ManagerDefaultSettings>(
                    DefDatabase<ManagerDef>.GetNamed("CM_MiningManager")
                )!
                .TargetOverride,
            "Mining got a target override it didn't have."
        );
    }

    [Test]
    public static void AScaledDefaultTargetRoundTrips()
    {
        var saved = new Settings();
        saved.DefaultTarget.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Beds);
        saved.DefaultTarget.TargetPerUnit = 1.5f;
        saved.DefaultTarget.TargetBase = 4;

        var loaded = new Settings();
        ScribeRoundTrip.Run(saved, loaded);

        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, loaded.DefaultTarget.TargetMode);
        Expect.ReferencesAreEqual(
            TargetScalerDefOf.CM_TargetScaler_Beds,
            loaded.DefaultTarget.Scaler.def
        );
        Expect.AreEqual(1.5f, loaded.DefaultTarget.TargetPerUnit);
        Expect.AreEqual(4, loaded.DefaultTarget.TargetBase);
    }

    [Test]
    public static void DefaultUpdateIntervalMatchingAnOptionIsKept()
    {
        var option = Utilities.UpdateIntervalOptions.First(i => i.Ticks != GenDate.TicksPerDay);

        var settings = LoadFrom(
            Document($"<defaultUpdateInterval>{option.Ticks}</defaultUpdateInterval>")
        );

        Expect.AreEqual(option.Ticks, settings.DefaultUpdateInterval.Ticks);
    }

    [Test]
    public static void DefaultUpdateIntervalWithoutAMatchingOptionIsKept()
    {
        var unmatched = Utilities.UpdateIntervalOptions.Max(i => i.Ticks) + 1;

        var settings = LoadFrom(
            Document($"<defaultUpdateInterval>{unmatched}</defaultUpdateInterval>")
        );

        Expect.AreEqual(unmatched, settings.DefaultUpdateInterval.Ticks);
    }

    [Test]
    public static void NonPositiveDefaultUpdateIntervalFallsBackToDaily()
    {
        var settings = LoadFrom(Document("<defaultUpdateInterval>0</defaultUpdateInterval>"));

        Expect.AreEqual(UpdateInterval.Daily.Ticks, settings.DefaultUpdateInterval.Ticks);
    }

    private const string UnknownSettingsClass = "RemovedMod.ManagerSettings_RemovedFeature";

    /// <summary>
    /// Saves a fresh <see cref="Settings"/> and adds, to the start of each of its per-def lists,
    /// an entry of a class no loaded assembly defines, as left behind by a removed mod that
    /// added a manager feature.
    /// </summary>
    private static string SavedSettingsWithUnknownClassEntries()
    {
        var document = new System.Xml.XmlDocument { XmlResolver = null };
        using (
            var reader = System.Xml.XmlReader.Create(
                new StringReader(ScribeRoundTrip.Save(new Settings()).TrimStart('\uFEFF')),
                new System.Xml.XmlReaderSettings { XmlResolver = null }
            )
        )
        {
            document.Load(reader);
        }
        foreach (var label in new[] { "jobSettings", "jobDefaultSettings" })
        {
            if (document.DocumentElement?[label] is not { } list)
            {
                throw new InvalidOperationException($"Saved settings have no {label} list");
            }
            var entry = document.CreateElement("li");
            entry.SetAttribute("Class", UnknownSettingsClass);
            var def = document.CreateElement("def");
            def.InnerText = "RemovedMod_RemovedFeature";
            _ = entry.AppendChild(def);
            _ = list.PrependChild(entry);
        }
        return document.OuterXml;
    }

    [Test]
    public static void EntriesOfAnUnknownClassAreSkippedWithoutLogging()
    {
        var settings = LoadFrom(SavedSettingsWithUnknownClassEntries());

        foreach (var def in DefDatabase<ManagerDef>.AllDefsListForReading)
        {
            if (def.managerSettingsClass != null)
            {
                Expect.IsNotNull(settings.ManagerSettingsFor<ManagerSettings>(def), def.defName);
            }
            if (def.managerDefaultSettingsClass != null)
            {
                Expect.IsNotNull(
                    settings.ManagerDefaultSettingsFor<ManagerDefaultSettings>(def),
                    def.defName
                );
            }
        }
    }

    [Test]
    public static void EntriesOfAnUnknownClassAreNotSavedAgain()
    {
        var reloaded = LoadFrom(SavedSettingsWithUnknownClassEntries());

        var resaved = ScribeRoundTrip.Save(reloaded);

        Expect.IsFalse(resaved.Contains(UnknownSettingsClass, StringComparison.Ordinal));
    }

    [Test]
    public static void MaxDesignationsPerJobIsStoredInUnitsOfTen()
    {
        var settings = LoadFrom(Document("<maxDesignationsPerJob>5</maxDesignationsPerJob>"));

        Expect.AreEqual(50, settings.MaxDesignationsPerJob);
    }
}
