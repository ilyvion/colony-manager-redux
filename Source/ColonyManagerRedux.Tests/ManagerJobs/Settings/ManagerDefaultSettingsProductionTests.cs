// ManagerDefaultSettingsProductionTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Production's job defaults: the per-recipe default targets, how they're added, removed, saved
/// and loaded.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ManagerDefaultSettingsProductionTests
{
    private static ManagerDef ProductionDef =>
        DefDatabase<ManagerDef>.GetNamed("CM_ProductionManager");

    private static RecipeDef CookMealSimple => DefDatabase<RecipeDef>.GetNamed("CookMealSimple");

    private static ManagerDefaultSettings_Production DefaultsOf(Settings settings) =>
        settings.ManagerDefaultSettingsFor<ManagerDefaultSettings_Production>(ProductionDef)
        ?? throw new InvalidOperationException("Production has no job defaults.");

    [Test]
    public static void SettingsHaveProductionJobDefaults()
    {
        var defaults = DefaultsOf(new Settings());

        Expect.IsNull(defaults.TargetOverride, "Production starts with a target override.");
        Expect.IsEmpty(defaults.RecipeTargets);
    }

    [Test]
    public static void SettingsSavedWithoutProductionJobDefaultsGetThem()
    {
        var settings = new Settings();
        ScribeRoundTrip.Load(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><root>"
                + "<jobDefaultSettings>"
                + "<li Class=\"ColonyManagerRedux.Managers.ManagerDefaultSettings_Mining\">"
                + "<def>CM_MiningManager</def>"
                + "</li>"
                + "</jobDefaultSettings>"
                + "</root>",
            settings
        );

        var defaults = DefaultsOf(settings);
        Expect.IsNull(defaults.TargetOverride, "Production got a target override.");
        Expect.IsEmpty(defaults.RecipeTargets);
    }

    [Test]
    public static void ARecipeTargetStartsFromTheJobTypesTarget()
    {
        var defaults = DefaultsOf(new Settings());
        defaults.TargetOverride = new DefaultTarget { TargetCount = 42 };

        defaults.AddRecipeTarget(CookMealSimple);

        var target = defaults.RecipeTargetFor(CookMealSimple);
        Expect.IsNotNull(target, "The recipe has a target.");
        Expect.AreEqual(42, target!.TargetCount);
        Expect.IsFalse(
            ReferenceEquals(defaults.TargetOverride, target),
            "The recipe's target is the job type's target itself, not a copy."
        );
    }

    [Test]
    public static void AddingARecipeTargetTwiceKeepsTheFirst()
    {
        var defaults = DefaultsOf(new Settings());
        defaults.AddRecipeTarget(CookMealSimple);
        defaults.RecipeTargetFor(CookMealSimple)!.TargetCount = 7;

        defaults.AddRecipeTarget(CookMealSimple);

        Expect.AreEqual(7, defaults.RecipeTargetFor(CookMealSimple)!.TargetCount);
    }

    [Test]
    public static void RemovingARecipeTargetLeavesTheRecipeWithoutOne()
    {
        var defaults = DefaultsOf(new Settings());
        defaults.AddRecipeTarget(CookMealSimple);

        defaults.RemoveRecipeTarget(CookMealSimple);

        Expect.IsNull(defaults.RecipeTargetFor(CookMealSimple), "The recipe still has a target.");
    }

    [Test]
    public static void RecipeTargetsRoundTrip()
    {
        var saved = new Settings();
        var savedDefaults = DefaultsOf(saved);
        savedDefaults.AddRecipeTarget(CookMealSimple);
        var savedTarget = savedDefaults.RecipeTargetFor(CookMealSimple)!;
        savedTarget.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Colonists);
        savedTarget.TargetPerUnit = 2.5f;
        savedTarget.TargetBase = 3;

        var loaded = new Settings();
        ScribeRoundTrip.Run(saved, loaded);

        var target = DefaultsOf(loaded).RecipeTargetFor(CookMealSimple);
        Expect.IsNotNull(target, "The recipe's target was lost.");
        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, target!.TargetMode);
        Expect.ReferencesAreEqual(TargetScalerDefOf.CM_TargetScaler_Colonists, target.Scaler.def);
        Expect.AreEqual(2.5f, target.TargetPerUnit);
        Expect.AreEqual(3, target.TargetBase);
    }
}
