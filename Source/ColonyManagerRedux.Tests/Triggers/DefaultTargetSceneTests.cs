// DefaultTargetSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// New jobs' threshold targets start from <see cref="Settings.DefaultTarget"/>, or from their job
/// type's <see cref="ManagerDefaultSettings.TargetOverride"/> when it has one, and the settings
/// pages draw both.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class DefaultTargetSceneTests
{
    private static ThingDef MuffaloRace => PawnKindDefOf.Muffalo.race;

    private static DefaultTarget ScaledByMuffalo(float perUnit, int baseCount)
    {
        var target = new DefaultTarget { TargetPerUnit = perUnit, TargetBase = baseCount };
        target.ScaleWith(TargetScalerDefOf.CM_TargetScaler_TamedAnimals);
        ((TargetScaler_TamedAnimals)target.Scaler).SelectRace(MuffaloRace);
        return target;
    }

    private static void SetSharedTarget(ManagerScene scene, DefaultTarget target)
    {
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(() => settings.DefaultTarget, v => settings.DefaultTarget = v, target);
    }

    private static void ExpectScaledByMuffalo(
        Trigger_Threshold trigger,
        float perUnit,
        int baseCount
    )
    {
        Expect.IsTrue(trigger.IsScaled, "The target scales.");
        Expect.AreEqual(perUnit, trigger.TargetPerUnit);
        Expect.AreEqual(baseCount, trigger.TargetBase);
        var scaler = trigger.Scaler as TargetScaler_TamedAnimals;
        Expect.IsNotNull(scaler, "The target scales with tamed animals.");
        Expect.AreEqual(TargetScaler_TamedAnimals.AnimalSelection.Race, scaler!.Selection);
        Expect.ReferencesAreEqual(MuffaloRace, scaler.Race);
    }

    [Test]
    public static void ANewJobStartsWithTheSharedScaledTarget()
    {
        using var scene = new ManagerScene();
        var shared = ScaledByMuffalo(3f, 7);
        SetSharedTarget(scene, shared);
        var cells = scene.Cells(2, 1).ToList();
        _ = scene.SpawnAnimal(PawnKindDefOf.Muffalo, cells[0], Faction.OfPlayer);
        _ = scene.SpawnAnimal(PawnKindDefOf.Muffalo, cells[1], Faction.OfPlayer);

        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");

        ExpectScaledByMuffalo(job.TriggerThreshold, 3f, 7);
        Expect.AreEqual(2, job.TriggerThreshold.ScaleCount);
        Expect.AreEqual((3 * 2) + 7, job.TriggerThreshold.TargetCount);
    }

    [Test]
    public static void ANewJobStartsWithTheSharedFixedTarget()
    {
        using var scene = new ManagerScene();
        SetSharedTarget(scene, new DefaultTarget { TargetCount = 321 });

        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");

        Expect.IsFalse(job.TriggerThreshold.IsScaled, "The target scales.");
        Expect.AreEqual(321, job.TriggerThreshold.TargetCount);
    }

    [Test]
    public static void ChangingAJobsScalerLeavesTheDefaultTargetAsItWas()
    {
        using var scene = new ManagerScene();
        var shared = ScaledByMuffalo(3f, 7);
        SetSharedTarget(scene, shared);
        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");

        ((TargetScaler_TamedAnimals)job.TriggerThreshold.Scaler).SelectAll();
        job.TriggerThreshold.TargetPerUnit = 9f;

        var scaler = (TargetScaler_TamedAnimals)shared.Scaler;
        Expect.AreEqual(TargetScaler_TamedAnimals.AnimalSelection.Race, scaler.Selection);
        Expect.AreEqual(3f, shared.TargetPerUnit);
    }

    [Test]
    public static void AJobTypesOverrideReplacesTheSharedTargetForThatTypeOnly()
    {
        using var scene = new ManagerScene();
        SetSharedTarget(scene, new DefaultTarget { TargetCount = 321 });
        ManagerScene.DefaultSettings<ManagerDefaultSettings>("CM_ForestryManager").TargetOverride =
            ScaledByMuffalo(4f, 2);

        var forestry = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var foraging = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");

        ExpectScaledByMuffalo(forestry.TriggerThreshold, 4f, 2);
        Expect.IsFalse(foraging.TriggerThreshold.IsScaled, "Foraging's target scales.");
        Expect.AreEqual(321, foraging.TriggerThreshold.TargetCount);
    }

    [Test]
    public static void AFixedOverrideReplacesAScaledSharedTarget()
    {
        using var scene = new ManagerScene();
        SetSharedTarget(scene, ScaledByMuffalo(3f, 7));
        ManagerScene.DefaultSettings<ManagerDefaultSettings>("CM_MiningManager").TargetOverride =
            new DefaultTarget { TargetCount = 64 };

        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");

        Expect.IsFalse(job.TriggerThreshold.IsScaled, "The target scales.");
        Expect.AreEqual(64, job.TriggerThreshold.TargetCount);
    }

    private static RecipeDef CookMealSimple => DefDatabase<RecipeDef>.GetNamed("CookMealSimple");

    private static RecipeDef CookMealFine => DefDatabase<RecipeDef>.GetNamed("CookMealFine");

    private static ManagerDefaultSettings_Production ProductionDefaults =>
        ManagerScene.DefaultSettings<ManagerDefaultSettings_Production>("CM_ProductionManager");

    private static void SetRecipeTarget(RecipeDef recipe, DefaultTarget target)
    {
        ProductionDefaults.AddRecipeTarget(recipe);
        ProductionDefaults.RecipeTargets[recipe] = target;
    }

    [Test]
    public static void ProductionsOverrideReplacesTheSharedTarget()
    {
        using var scene = new ManagerScene();
        SetSharedTarget(scene, new DefaultTarget { TargetCount = 321 });
        ProductionDefaults.TargetOverride = new DefaultTarget { TargetCount = 64 };

        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookMealSimple;

        Expect.AreEqual(64, job.TriggerThreshold.TargetCount);
    }

    [Test]
    public static void AProductionJobsFirstRecipeGivesItThatRecipesTarget()
    {
        using var scene = new ManagerScene();
        SetSharedTarget(scene, new DefaultTarget { TargetCount = 321 });
        ProductionDefaults.TargetOverride = new DefaultTarget { TargetCount = 64 };
        SetRecipeTarget(CookMealSimple, ScaledByMuffalo(4f, 2));

        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookMealSimple;

        ExpectScaledByMuffalo(job.TriggerThreshold, 4f, 2);
    }

    [Test]
    public static void ARecipeWithoutATargetOfItsOwnKeepsTheJobTypesTarget()
    {
        using var scene = new ManagerScene();
        SetSharedTarget(scene, new DefaultTarget { TargetCount = 321 });
        ProductionDefaults.TargetOverride = new DefaultTarget { TargetCount = 64 };
        SetRecipeTarget(CookMealSimple, new DefaultTarget { TargetCount = 10 });

        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookMealFine;

        Expect.AreEqual(64, job.TriggerThreshold.TargetCount);
    }

    [Test]
    public static void SwitchingAJobToARecipeWithATargetKeepsTheJobsTarget()
    {
        using var scene = new ManagerScene();
        SetSharedTarget(scene, new DefaultTarget { TargetCount = 321 });
        SetRecipeTarget(CookMealSimple, new DefaultTarget { TargetCount = 10 });
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookMealFine;
        job.TriggerThreshold.TargetCount = 77;

        job.Recipe = CookMealSimple;

        Expect.AreEqual(77, job.TriggerThreshold.TargetCount);
    }

    [Test]
    public static void AJobsTargetIsACopyOfItsRecipesTarget()
    {
        using var scene = new ManagerScene();
        SetRecipeTarget(CookMealSimple, ScaledByMuffalo(4f, 2));
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookMealSimple;

        ((TargetScaler_TamedAnimals)job.TriggerThreshold.Scaler).SelectAll();
        job.TriggerThreshold.TargetPerUnit = 9f;

        var recipeTarget = ProductionDefaults.RecipeTargetFor(CookMealSimple)!;
        Expect.AreEqual(
            TargetScaler_TamedAnimals.AnimalSelection.Race,
            ((TargetScaler_TamedAnimals)recipeTarget.Scaler).Selection
        );
        Expect.AreEqual(4f, recipeTarget.TargetPerUnit);
    }

    [Test]
    public static IEnumerator ProductionsJobDefaultsPageDrawsARecipeTarget()
    {
        using var scene = new ManagerScene();
        SetRecipeTarget(CookMealSimple, ScaledByMuffalo(3f, 7));

        yield return UiSmoke.Draw(
            ProductionDefaults.DoTabContents,
            "production's job defaults with a recipe target selected"
        );
    }

    [Test]
    public static IEnumerator TheSharedTabDrawsAScaledDefaultTarget()
    {
        using var scene = new ManagerScene();
        UiSmoke.IsolateSettingsTabs(scene);
        SetSharedTarget(scene, ScaledByMuffalo(3f, 7));

        yield return UiSmoke.DrawSettingsTab(ColonyManagerReduxMod.Settings.TabList[0]);
    }

    [Test]
    public static IEnumerator JobDefaultsPagesDrawATargetOverride()
    {
        using var scene = new ManagerScene();

        foreach (
            var defName in new[]
            {
                "CM_HuntingManager",
                "CM_ForestryManager",
                "CM_ForagingManager",
                "CM_MiningManager",
                "CM_ProductionManager",
            }
        )
        {
            var defaults = ManagerScene.DefaultSettings<ManagerDefaultSettings>(defName);
            defaults.TargetOverride = ScaledByMuffalo(3f, 7);

            yield return UiSmoke.Draw(
                defaults.DoTabContents,
                $"the job defaults of {defName} with a target override"
            );
        }
    }
}
