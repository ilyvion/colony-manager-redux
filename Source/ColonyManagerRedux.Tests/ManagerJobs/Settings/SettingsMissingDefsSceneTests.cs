// SettingsMissingDefsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Mod settings with entries for animals, trainables, recipes and items that aren't loaded, such
/// as those of a mod that isn't active in the current mod list. The entries aren't used, but stay
/// in the saved settings, so they work again once their mod is active.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class SettingsMissingDefsSceneTests
{
    private const string MissingDef = "RemovedMod_Def";
    private const string Trainable = "Haul";

    // Muffalo cannot be trained; Husky can.
    private static readonly PawnKindDef Muffalo = PawnKindDefOf.Muffalo;
    private static readonly PawnKindDef Husky = DefDatabase<PawnKindDef>.GetNamed("Husky");

    private static TrainableDef Haul => DefDatabase<TrainableDef>.GetNamed(Trainable);

    private static RecipeDef CookMealSimple => DefDatabase<RecipeDef>.GetNamed("CookMealSimple");

    private static RecipeDef CookMealFine => DefDatabase<RecipeDef>.GetNamed("CookMealFine");

    private static ManagerDefaultSettings_Livestock LivestockDefaults =>
        ManagerScene.DefaultSettings<ManagerDefaultSettings_Livestock>("CM_LivestockManager");

    private static ManagerDefaultSettings_Production ProductionDefaults =>
        ManagerScene.DefaultSettings<ManagerDefaultSettings_Production>("CM_ProductionManager");

    private static string Rename(string xml, string from, string to)
    {
        var saved = $">{from}<";
        Expect.IsTrue(
            xml.Contains(saved, StringComparison.Ordinal),
            $"The settings were saved without {from}"
        );
        return xml.Replace(saved, $">{to}<", StringComparison.Ordinal);
    }

    /// <summary>
    /// Loads <paramref name="settings"/> from <paramref name="xml"/>, in place, which must log no
    /// warnings or errors.
    /// </summary>
    private static void Load(IExposable settings, string xml)
    {
        var problems = LogCapture
            .Run(() => ScribeRoundTrip.Load(xml, settings))
            .Where(m => m.Type != LogType.Log)
            .Select(m => m.Message)
            .ToList();
        Expect.IsEmpty(problems, string.Join(" | ", problems));
    }

    /// <summary>
    /// Saves <paramref name="settings"/> and loads them with <paramref name="defName"/> renamed to
    /// a def that isn't loaded.
    /// </summary>
    private static void LoadWithout(IExposable settings, string defName) =>
        Load(settings, Rename(ScribeRoundTrip.Save(settings), defName, MissingDef));

    /// <summary>
    /// Saves and loads <paramref name="settings"/> until they have been saved
    /// <paramref name="saves"/> times, the last time with the missing def loaded again.
    /// </summary>
    private static void BringBack(IExposable settings, string defName, int saves = 1)
    {
        for (var i = 1; i < saves; i++)
        {
            Load(settings, ScribeRoundTrip.Save(settings));
        }
        Load(settings, Rename(ScribeRoundTrip.Save(settings), MissingDef, defName));
    }

    private static PawnKindSettings AddOverride(
        ManagerDefaultSettings_Livestock settings,
        PawnKindDef kind
    )
    {
        var added = new PawnKindSettings(kind, settings.defaults) { settings = settings };
        settings.overrides.Add(kind, added);
        return added;
    }

    private static void ExpectSame(PawnKindSettings expected, PawnKindSettings actual) =>
        Expect.AreEqual(
            "",
            string.Join("; ", ManagerSettingsScribeTests.Differences(expected, actual))
        );

    private static void ExpectNoNulls(HashSet<TrainableDef> trainables) =>
        Expect.IsFalse(trainables.Any(t => t is null), "A trainable is null");

    // Livestock

    [Test]
    public static void OverrideOfAMissingAnimalIsNotUsedAndTheOthersKeepTheirValues()
    {
        using var scene = new ManagerScene();
        var settings = LivestockDefaults;
        AddOverride(settings, Muffalo).DefaultCountTargets[0] = 17;
        var kept = AddOverride(settings, Husky);
        _ = ManagerSettingsScribeTests.FillWithNonDefaults(kept);

        LoadWithout(settings, Muffalo.defName);

        Expect.AreEqual(1, settings.overrides.Count);
        ExpectSame(kept, settings.GetSettingsFor(Husky));
        Expect.ReferencesAreEqual(settings, settings.GetSettingsFor(Husky).settings);
        Expect.ReferencesAreEqual(settings.defaults, settings.GetSettingsFor(Muffalo));
    }

    [TestCase(1)]
    [TestCase(3)]
    public static void OverrideWorksAgainOnceItsAnimalIsBack(int savesWithoutTheAnimal)
    {
        using var scene = new ManagerScene();
        var settings = LivestockDefaults;
        var muffalo = AddOverride(settings, Muffalo);
        _ = ManagerSettingsScribeTests.FillWithNonDefaults(muffalo);
        var husky = AddOverride(settings, Husky);
        husky.DefaultCountTargets[0] = 23;
        LoadWithout(settings, Muffalo.defName);

        BringBack(settings, Muffalo.defName, savesWithoutTheAnimal);

        Expect.AreEqual(2, settings.overrides.Count);
        ExpectSame(muffalo, settings.GetSettingsFor(Muffalo));
        ExpectSame(husky, settings.GetSettingsFor(Husky));
        Expect.ReferencesAreEqual(settings, settings.GetSettingsFor(Muffalo).settings);
    }

    [Test]
    public static void MissingTrainableIsNotUsedAndWorksAgainOnceItIsBack()
    {
        using var scene = new ManagerScene();
        var settings = LivestockDefaults;
        HashSet<TrainableDef> trainables = [TrainableDefOf.Obedience, Haul];
        settings.defaults.EnabledTrainingTargets = [.. trainables];
        _ = AddOverride(settings, Husky);

        LoadWithout(settings, Trainable);

        foreach (var loaded in new[] { settings.defaults, settings.GetSettingsFor(Husky) })
        {
            Expect.AreEqual(
                TrainableDefOf.Obedience.defName,
                ManagerSettingsScribeTests.Describe(loaded.EnabledTrainingTargets).Trim('[', ']')
            );
        }

        BringBack(settings, Trainable, 2);

        foreach (var loaded in new[] { settings.defaults, settings.GetSettingsFor(Husky) })
        {
            Expect.IsTrue(loaded.EnabledTrainingTargets.SetEquals(trainables));
        }
    }

    [Test]
    public static void OverrideCopiedFromTheDefaultsHasTheirMissingTrainableOnceItIsBack()
    {
        using var scene = new ManagerScene();
        var settings = LivestockDefaults;
        settings.defaults.EnabledTrainingTargets = [TrainableDefOf.Obedience, Haul];
        LoadWithout(settings, Trainable);

        var added = AddOverride(settings, Husky);

        ExpectNoNulls(added.EnabledTrainingTargets);
        BringBack(settings, Trainable);
        Expect.IsTrue(settings.GetSettingsFor(Husky).EnabledTrainingTargets.Contains(Haul));
    }

    [Test]
    public static void NewLivestockJobGetsTheDefaultsWithoutTheMissingEntries()
    {
        using var scene = new ManagerScene();
        var settings = LivestockDefaults;
        settings.defaults.EnabledTrainingTargets = [TrainableDefOf.Obedience, Haul];
        settings.defaults.DefaultCountTargets[0] = 31;
        AddOverride(settings, Muffalo).DefaultCountTargets[0] = 17;
        LoadWithout(settings, Trainable);
        LoadWithout(settings, Muffalo.defName);

        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = Husky;
        job.PostMake();

        Expect.AreEqual(31, job.TriggerPawnKind.CountTargets[0]);
        Expect.IsTrue(job.Training[TrainableDefOf.Obedience]);
        Expect.IsFalse(job.Training[Haul]);
    }

    // Earlier versions saved a trainable that wasn't loaded as null.
    [Test]
    public static void TrainableSavedAsNullIsDroppedForGood()
    {
        using var scene = new ManagerScene();
        var settings = LivestockDefaults;
        settings.defaults.EnabledTrainingTargets = [TrainableDefOf.Obedience, Haul];

        Load(settings, Rename(ScribeRoundTrip.Save(settings), Trainable, "null"));

        ExpectNoNulls(settings.defaults.EnabledTrainingTargets);
        Expect.IsFalse(
            ScribeRoundTrip.Save(settings).Contains("<li>null</li>", StringComparison.Ordinal),
            "The null was saved again"
        );
    }

    [Test]
    public static void LegacyLivestockSettingsKeepTheirMissingEntriesWhenMigrated()
    {
        using var scene = new ManagerScene();
        var def = DefDatabase<ManagerDef>.GetNamed("CM_LivestockManager");
        var legacy = new ManagerSettings_Livestock { Def = def };
        legacy.defaults.EnabledTrainingTargets = [TrainableDefOf.Obedience, Haul];
        legacy.overrides[Muffalo] = new(Muffalo, legacy.defaults) { DefaultTryTameMore = true };
        legacy.overrides[Husky] = new(Husky, legacy.defaults) { DefaultTamePastTargets = true };
        var settings = new Settings();
        settings._managerSettings.Add(legacy);
        const string OtherMissingDef = "RemovedMod_Trainable";
        var xml = Rename(ScribeRoundTrip.Save(settings), Muffalo.defName, MissingDef);

        Load(settings, Rename(xml, Trainable, OtherMissingDef));

        ManagerDefaultSettings_Livestock Migrated()
        {
            return settings.ManagerDefaultSettingsFor<ManagerDefaultSettings_Livestock>(def)!;
        }

        Expect.AreEqual(1, Migrated().overrides.Count);
        Expect.IsTrue(Migrated().GetSettingsFor(Husky).DefaultTamePastTargets);
        ExpectNoNulls(Migrated().defaults.EnabledTrainingTargets);
        ExpectNoNulls(Migrated().GetSettingsFor(Husky).EnabledTrainingTargets);

        xml = Rename(ScribeRoundTrip.Save(settings), MissingDef, Muffalo.defName);
        Load(settings, Rename(xml, OtherMissingDef, Trainable));

        Expect.AreEqual(2, Migrated().overrides.Count);
        Expect.IsTrue(Migrated().GetSettingsFor(Muffalo).DefaultTryTameMore);
        Expect.IsTrue(Migrated().GetSettingsFor(Muffalo).EnabledTrainingTargets.Contains(Haul));
        Expect.IsTrue(Migrated().GetSettingsFor(Husky).EnabledTrainingTargets.Contains(Haul));
        Expect.IsTrue(Migrated().defaults.EnabledTrainingTargets.Contains(Haul));
    }

    [Test]
    public static IEnumerator LivestockDefaultsDraw()
    {
        using var scene = new ManagerScene();
        var settings = LivestockDefaults;
        settings.defaults.EnabledTrainingTargets = [TrainableDefOf.Obedience, Haul];
        _ = AddOverride(settings, Muffalo);
        _ = AddOverride(settings, Husky);
        LoadWithout(settings, Trainable);
        LoadWithout(settings, Muffalo.defName);

        yield return UiSmoke.Draw(settings.DoTabContents, "the livestock defaults");
        settings._currentLivestockSettingsTab = 0;
        settings.currentOverrideTab = settings.GetSettingsFor(Husky);
        yield return UiSmoke.Draw(settings.DoTabContents, "the livestock defaults of an animal");
    }

    // Production

    private static void AddRecipeTargets(ManagerDefaultSettings_Production settings)
    {
        settings.AddRecipeTarget(CookMealSimple);
        settings.RecipeTargetFor(CookMealSimple)!.TargetCount = 17;
        settings.AddRecipeTarget(CookMealFine);
        settings.RecipeTargetFor(CookMealFine)!.TargetCount = 23;
    }

    [TestCase(1)]
    [TestCase(3)]
    public static void TargetOfAMissingRecipeIsNotUsedAndWorksAgainOnceItIsBack(
        int savesWithoutTheRecipe
    )
    {
        using var scene = new ManagerScene();
        var settings = ProductionDefaults;
        AddRecipeTargets(settings);

        LoadWithout(settings, CookMealSimple.defName);

        Expect.AreEqual(1, settings.RecipeTargets.Count);
        Expect.AreEqual<int?>(23, settings.RecipeTargetFor(CookMealFine)?.TargetCount);

        BringBack(settings, CookMealSimple.defName, savesWithoutTheRecipe);

        Expect.AreEqual(2, settings.RecipeTargets.Count);
        Expect.AreEqual<int?>(17, settings.RecipeTargetFor(CookMealSimple)?.TargetCount);
        Expect.AreEqual<int?>(23, settings.RecipeTargetFor(CookMealFine)?.TargetCount);
    }

    [Test]
    public static void NewProductionJobGetsItsRecipesTargetNextToAMissingRecipe()
    {
        using var scene = new ManagerScene();
        AddRecipeTargets(ProductionDefaults);
        LoadWithout(ProductionDefaults, CookMealSimple.defName);

        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookMealFine;

        Expect.AreEqual(23, job.TriggerThreshold.TargetCount);
    }

    [Test]
    public static IEnumerator ProductionDefaultsDraw()
    {
        using var scene = new ManagerScene();
        var settings = ProductionDefaults;
        AddRecipeTargets(settings);
        LoadWithout(settings, CookMealFine.defName);

        yield return UiSmoke.Draw(settings.DoTabContents, "the production defaults");
    }

    [TestCase(1)]
    [TestCase(3)]
    public static void ReservedStockOfAMissingItemIsNotUsedAndWorksAgainOnceItIsBack(
        int savesWithoutTheItem
    )
    {
        var settings = new ManagerSettings_Production
        {
            ReservedStock = new()
            {
                [ThingDefOf.Steel] = 42,
                [ThingDefOf.Gold] = 7,
                [ThingDefOf.Silver] = 0,
            },
        };
        var all = ManagerSettingsScribeTests.Describe(settings.ReservedStock);

        LoadWithout(settings, ThingDefOf.Gold.defName);

        Expect.AreEqual(
            ManagerSettingsScribeTests.Describe(
                new Dictionary<ThingDef, int> { [ThingDefOf.Steel] = 42, [ThingDefOf.Silver] = 0 }
            ),
            ManagerSettingsScribeTests.Describe(settings.ReservedStock)
        );

        BringBack(settings, ThingDefOf.Gold.defName, savesWithoutTheItem);

        Expect.AreEqual(all, ManagerSettingsScribeTests.Describe(settings.ReservedStock));
    }

    [Test]
    public static IEnumerator ProductionSettingsDraw()
    {
        using var scene = new ManagerScene();
        var settings = new ManagerSettings_Production
        {
            ReservedStock = new() { [ThingDefOf.Steel] = 42, [ThingDefOf.Gold] = 7 },
        };
        LoadWithout(settings, ThingDefOf.Gold.defName);

        yield return UiSmoke.Draw(settings.DoTabContents, "the production settings");
    }
}
