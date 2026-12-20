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

    private static void ShowEveryLivestockArea(ManagerJob_Livestock job, bool shown)
    {
        job.TryTameMore = shown;
        job.RestrictToArea = shown;
        job.SendToCullingArea = shown;
        job.SendToMilkingArea = shown;
        job.SendToShearingArea = shown;
        job.SendToTrainingArea = shown;
        job.SendToTrainedArea = shown;
    }

    [Test]
    public static void AllAreasToggleTurnsEveryShownFieldOfTheJobOnAndOff()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        ShowEveryLivestockArea(job, true);
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();
        Expect.IsTrue(comp.NoShownFieldUsesEvacuation);
        Expect.IsFalse(comp.AllShownFieldsUseEvacuation);

        comp.SetAllShownFieldsUseEvacuation(true);
        Expect.IsTrue(Fields(job).All(f => f.UseAAAAEvacuation));
        Expect.IsTrue(comp.AllShownFieldsUseEvacuation);
        Expect.IsFalse(comp.NoShownFieldUsesEvacuation);

        comp.SetAllShownFieldsUseEvacuation(false);
        Expect.IsTrue(Fields(job).All(f => !f.UseAAAAEvacuation));
        Expect.IsTrue(comp.NoShownFieldUsesEvacuation);
    }

    [Test]
    public static void AllAreasToggleLeavesFieldsTheJobDoesNotShowAlone()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        ShowEveryLivestockArea(job, false);
        job.RestrictToArea = true;
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();

        comp.SetAllShownFieldsUseEvacuation(true);

        foreach (var field in Fields(job))
        {
            Expect.AreEqual(
                field.Props.jobAreaFieldName == nameof(ManagerJob_Livestock.RestrictArea),
                field.UseAAAAEvacuation,
                field.Props.jobAreaFieldName
            );
        }
        Expect.IsTrue(comp.AllShownFieldsUseEvacuation);

        Field(job, nameof(ManagerJob_Livestock.MilkArea)).UseAAAAEvacuation = true;
        comp.SetAllShownFieldsUseEvacuation(false);
        Expect.IsTrue(Field(job, nameof(ManagerJob_Livestock.MilkArea)).UseAAAAEvacuation);
        Expect.IsTrue(comp.NoShownFieldUsesEvacuation);
    }

    [Test]
    public static void AllAreasToggleIsHiddenWhenTheJobShowsNoAreaToggle()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();

        ShowEveryLivestockArea(job, false);
        Expect.IsFalse(comp.AnyFieldShown);

        job.SendToTrainedArea = true;
        Expect.IsTrue(comp.AnyFieldShown);
    }

    [Test]
    public static void ForestryShowsOnlyTheAreaToggleOfItsJobType()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var clear = Field(job, nameof(ManagerJob_Forestry.ClearAreas));
        var logging = Field(job, nameof(ManagerJob_Forestry.LoggingArea));
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();

        job.Type = ManagerJob_Forestry.ForestryJobType.ClearArea;
        Expect.IsFalse(clear.IsHidden());
        Expect.IsTrue(logging.IsHidden());
        comp.SetAllShownFieldsUseEvacuation(true);
        Expect.IsTrue(clear.UseAAAAEvacuation);
        Expect.IsFalse(logging.UseAAAAEvacuation);

        job.Type = ManagerJob_Forestry.ForestryJobType.Logging;
        Expect.IsTrue(clear.IsHidden());
        Expect.IsFalse(logging.IsHidden());
        Expect.IsFalse(comp.AllShownFieldsUseEvacuation);
    }

    [Test]
    public static void AllAreasToggleIsPartialWhenOnlySomeShownFieldsAreOn()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        ShowEveryLivestockArea(job, false);
        job.RestrictToArea = true;
        job.SendToMilkingArea = true;
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();

        Field(job, nameof(ManagerJob_Livestock.MilkArea)).UseAAAAEvacuation = true;

        Expect.IsFalse(comp.AllShownFieldsUseEvacuation);
        Expect.IsFalse(comp.NoShownFieldUsesEvacuation);
    }

    [Test]
    public static void AreaRestrictionTogglesAreHiddenForAnimalsThatCannotBeRestricted()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        ShowEveryLivestockArea(job, true);

        job.TriggerPawnKind.pawnKind = DefDatabase<PawnKindDef>.GetNamed("Cow");
        Expect.IsTrue(job.TriggerPawnKind.pawnKind.RaceProps.Roamer);
        foreach (var field in Fields(job))
        {
            Expect.AreEqual(
                field.Props.section == "AreaRestrictions",
                field.IsHidden(),
                $"Cow {field.Props.jobAreaFieldName}"
            );
        }

        job.TriggerPawnKind.pawnKind = DefDatabase<PawnKindDef>.GetNamed("Husky");
        Expect.IsFalse(job.TriggerPawnKind.pawnKind.RaceProps.Roamer);
        foreach (var field in Fields(job))
        {
            Expect.IsFalse(field.IsHidden(), $"Husky {field.Props.jobAreaFieldName}");
        }
    }

    [Test]
    public static void AllAreasToggleIsHiddenWhenTheAnimalCannotBeRestricted()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        ShowEveryLivestockArea(job, false);
        job.RestrictToArea = true;
        job.SendToMilkingArea = true;
        job.TriggerPawnKind.pawnKind = DefDatabase<PawnKindDef>.GetNamed("Cow");
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();

        Expect.IsFalse(comp.AnyFieldShown);
        comp.SetAllShownFieldsUseEvacuation(true);
        Expect.IsTrue(Fields(job).All(f => !f.UseAAAAEvacuation));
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
