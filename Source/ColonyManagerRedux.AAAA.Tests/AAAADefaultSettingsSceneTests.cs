// AAAADefaultSettingsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.AAAA.Core;
using ColonyManagerRedux.Managers;
using ColonyManagerRedux.Tests;
using DevTools.Testing;
using ScribeRoundTrip = ColonyManagerRedux.Tests.ScribeRoundTrip;

namespace ColonyManagerRedux.AAAA.Tests;

/// <summary>
/// The AAAA evacuation defaults in the Job Defaults tab, and the "all areas" toggle.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class AAAADefaultSettingsSceneTests
{
    private static readonly string[] AreaJobDefNames =
    [
        "CM_HuntingManager",
        "CM_ForestryManager",
        "CM_LivestockManager",
        "CM_ForagingManager",
        "CM_MiningManager",
    ];

    private static AAAAManagerJobCompDefaultSettings Defaults(string managerDefName) =>
        ManagerScene
            .DefaultSettings<ManagerDefaultSettings>(managerDefName)
            .CompDefaultSettings.OfType<AAAAManagerJobCompDefaultSettings>()
            .Single();

    private static List<AAAAManagerJobCompField> Fields(ManagerJob job) =>
        [.. job.CompsOfType<AAAAManagerJobComp>().SelectMany(c => c.Fields)];

    private static AAAAManagerJobCompField Field(ManagerJob job, string jobAreaFieldName) =>
        Fields(job).Single(f => f.Props.jobAreaFieldName == jobAreaFieldName);

    [Test]
    public static void EveryJobTypeWithAreaFieldsHasEvacuationDefaultsThatStartOff()
    {
        using var scene = new ManagerScene();

        foreach (var defName in AreaJobDefNames)
        {
            var defaults = Defaults(defName);
            var comp = DefDatabase<ManagerDef>
                .GetNamed(defName)
                .jobComps.OfType<CompProperties_AAAAManagerJob>()
                .Single();
            Expect.ReferencesAreEqual(comp, defaults.Props, defName);
            foreach (var field in comp.fields)
            {
                Expect.IsFalse(
                    defaults.UseEvacuationFor(field),
                    $"{defName} {field.jobAreaFieldName}"
                );
            }
        }
    }

    [Test]
    public static void NewJobStartsWithTheEvacuationDefaultsOfItsJobType()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults("CM_LivestockManager");
        var restrict = defaults.Props.fields.Single(f =>
            f.jobAreaFieldName == nameof(ManagerJob_Livestock.RestrictArea)
        );
        var milk = defaults.Props.fields.Single(f =>
            f.jobAreaFieldName == nameof(ManagerJob_Livestock.MilkArea)
        );
        defaults.SetUseEvacuationFor(restrict, true);
        defaults.SetUseEvacuationFor(milk, true);

        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");

        foreach (var field in Fields(job))
        {
            var expected = field.Props == restrict || field.Props == milk;
            Expect.AreEqual(expected, field.UseAAAAEvacuation, field.Props.jobAreaFieldName);
        }
    }

    [Test]
    public static void NewJobsOfOtherTypesAreNotAffectedByAJobTypesDefaults()
    {
        using var scene = new ManagerScene();
        var hunting = Defaults("CM_HuntingManager");
        hunting.SetUseEvacuationFor(hunting.Props.fields.Single(), true);

        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");

        Expect.IsFalse(Field(job, nameof(ManagerJob_Mining.MiningArea)).UseAAAAEvacuation);
    }

    [Test]
    public static void LoadedJobKeepsItsOwnSettingInsteadOfTheDefaults()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var defaults = Defaults("CM_HuntingManager");
        defaults.SetUseEvacuationFor(defaults.Props.fields.Single(), true);

        var loaded = (ManagerJob_Hunting)
            ScribeRoundTrip.RoundTripJobs(scene.Manager, [job]).Single();

        Expect.IsFalse(Field(loaded, nameof(ManagerJob_Hunting.HuntingGrounds)).UseAAAAEvacuation);
    }

    [Test]
    public static void EvacuationDefaultsSurviveASaveRoundTrip()
    {
        using var scene = new ManagerScene();
        var settings = ManagerScene.DefaultSettings<ManagerDefaultSettings>("CM_ForestryManager");
        var defaults = Defaults("CM_ForestryManager");
        var logging = defaults.Props.fields.Single(f =>
            f.jobAreaFieldName == nameof(ManagerJob_Forestry.LoggingArea)
        );
        defaults.SetUseEvacuationFor(logging, true);

        var harness = new ScribeRoundTrip.DeepHarness<ManagerDefaultSettings>();
        ScribeRoundTrip.Run(
            new ScribeRoundTrip.DeepHarness<ManagerDefaultSettings> { Value = settings },
            harness
        );

        var loaded = harness
            .Value!.CompDefaultSettings.OfType<AAAAManagerJobCompDefaultSettings>()
            .Single();
        Expect.ReferencesAreEqual(defaults.Props, loaded.Props);
        foreach (var field in loaded.Props.fields)
        {
            Expect.AreEqual(
                field == logging,
                loaded.UseEvacuationFor(field),
                field.jobAreaFieldName
            );
        }
    }

    [Test]
    public static void FieldMissingFromTheSavedDefaultsFallsBackToItsDefaultValue()
    {
        using var scene = new ManagerScene();
        var field = new AAAAManagerJobCompFieldProperties
        {
            scribeLabelPrefix = "cmrTestNotSaved",
            defaultValue = true,
        };

        Expect.IsTrue(Defaults("CM_HuntingManager").UseEvacuationFor(field));
    }

    // The "all areas" toggle

    [Test]
    public static void AllAreasToggleTurnsEveryFieldOfTheJobOnAndOff()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();
        Expect.IsTrue(comp.NoFieldUsesEvacuation);
        Expect.IsFalse(comp.AllFieldsUseEvacuation);

        comp.SetAllFieldsUseEvacuation(true);
        Expect.IsTrue(Fields(job).All(f => f.UseAAAAEvacuation));
        Expect.IsTrue(comp.AllFieldsUseEvacuation);
        Expect.IsFalse(comp.NoFieldUsesEvacuation);

        comp.SetAllFieldsUseEvacuation(false);
        Expect.IsTrue(Fields(job).All(f => !f.UseAAAAEvacuation));
        Expect.IsTrue(comp.NoFieldUsesEvacuation);
    }

    [Test]
    public static void AllAreasToggleIsPartialWhenOnlySomeFieldsAreOn()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();

        Field(job, nameof(ManagerJob_Forestry.ClearAreas)).UseAAAAEvacuation = true;

        Expect.IsFalse(comp.AllFieldsUseEvacuation);
        Expect.IsFalse(comp.NoFieldUsesEvacuation);
    }

    [Test]
    public static void OnlyForestryAndLivestockHaveAnAllAreasToggle()
    {
        foreach (var defName in AreaJobDefNames)
        {
            var comp = DefDatabase<ManagerDef>
                .GetNamed(defName)
                .jobComps.OfType<CompProperties_AAAAManagerJob>()
                .Single();
            var expected = defName is "CM_ForestryManager" or "CM_LivestockManager";
            Expect.AreEqual(expected, !string.IsNullOrEmpty(comp.allAreasAfterSection), defName);
            Expect.AreEqual(expected, comp.fields.Count > 1, defName);
        }
    }

    [Test]
    public static void EveryAreaFieldOfAJobTypeHasItsOwnToggleLabel()
    {
        foreach (var defName in AreaJobDefNames)
        {
            var labels = DefDatabase<ManagerDef>
                .GetNamed(defName)
                .jobComps.OfType<CompProperties_AAAAManagerJob>()
                .Single()
                .fields.Select(f => f.toggleLabelKey)
                .ToList();
            Expect.AreEqual(labels.Count, labels.Distinct().Count(), defName);
        }
    }
}
