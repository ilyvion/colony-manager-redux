// RemovedModSettingsWindowSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml.Linq;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The mod settings window with a settings file, read the way the game reads it, that refers to
/// defs and classes of a removed mod everywhere it can.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class RemovedModSettingsWindowSceneTests
{
    private const string SettingsId = "ColonyManagerRedux_RemovedModSettingsWindowSceneTests";
    private const string MissingClass = "RemovedMod.Settings";
    private const string Trainable = "Haul";
    private const string RemovedRecipe = "CookMealFine";
    private const int KeptMaxDesignations = 40;
    private const int KeptCount = 23;

    private static PawnKindDef Husky => DefDatabase<PawnKindDef>.GetNamed("Husky");

    private static ManagerDef Def(string name) => DefDatabase<ManagerDef>.GetNamed(name);

    [Test]
    [WarningsAllowed("no longer loaded")]
    public static IEnumerator EveryPageDrawsAndTheOtherSettingsAreKept()
    {
        using var scene = new ManagerScene();
        var settings = ReadSettingsFile(SettingsOfARemovedMod());
        var mod = ColonyManagerReduxMod.Instance;
        scene.Set(() => mod.modSettings, v => mod.modSettings = v, settings);

        Expect.AreEqual(KeptMaxDesignations, settings.MaxDesignationsPerJob);
        var livestock = ManagerScene.DefaultSettings<ManagerDefaultSettings_Livestock>(
            "CM_LivestockManager"
        );
        Expect.AreEqual(KeptCount, livestock.GetSettingsFor(Husky).DefaultCountTargets[0]);

        foreach (var record in settings.TabList)
        {
            yield return UiSmoke.DrawSettingsTab(record);
        }
        foreach (var defaults in settings._managerDefaultSettings)
        {
            yield return UiSmoke.Draw(
                defaults.DoTabContents,
                $"the job defaults of {defaults.Def.defName}"
            );
        }
        livestock._currentLivestockSettingsTab = 0;
        livestock.currentOverrideTab = livestock.GetSettingsFor(Husky);
        yield return UiSmoke.Draw(livestock.DoTabContents, "the livestock defaults of an animal");
    }

    private static Settings ReadSettingsFile(XElement saved)
    {
        saved.Name = "ModSettings";
        saved.SetAttributeValue("Class", typeof(Settings).FullName);
        var handle = nameof(ColonyManagerReduxMod);
        var path = LoadedModManager.GetSettingsFilename(SettingsId, handle);
        try
        {
            new XDocument(new XElement("SettingsBlock", saved)).Save(path);
            return LoadedModManager.ReadModSettings<Settings>(SettingsId, handle);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static XElement SettingsOfARemovedMod()
    {
        var settings = new Settings { MaxDesignationsPerJob = KeptMaxDesignations };
        settings.DefaultTarget.ScaleWith(TargetScalerDefOf.CM_TargetScaler_TamedAnimals);
        ((TargetScaler_TamedAnimals)settings.DefaultTarget.Scaler).SelectRace(
            PawnKindDefOf.Muffalo.race
        );

        var livestock = settings.ManagerDefaultSettingsFor<ManagerDefaultSettings_Livestock>(
            Def("CM_LivestockManager")
        )!;
        livestock.defaults.EnabledTrainingTargets =
        [
            TrainableDefOf.Obedience,
            DefDatabase<TrainableDef>.GetNamed(Trainable),
        ];
        foreach (var kind in new[] { PawnKindDefOf.Muffalo, Husky })
        {
            var added = new PawnKindSettings(kind, livestock.defaults) { settings = livestock };
            added.DefaultCountTargets[0] = KeptCount;
            livestock.overrides.Add(kind, added);
        }

        var productionDefaults =
            settings.ManagerDefaultSettingsFor<ManagerDefaultSettings_Production>(
                Def("CM_ProductionManager")
            )!;
        foreach (var recipe in new[] { "CookMealSimple", RemovedRecipe })
        {
            productionDefaults.AddRecipeTarget(DefDatabase<RecipeDef>.GetNamed(recipe));
        }
        settings
            .ManagerSettingsFor<ManagerSettings_Production>(Def("CM_ProductionManager"))!
            .ReservedStock = new() { [ThingDefOf.Steel] = 42, [ThingDefOf.Gold] = 7 };
        _ = settings.DisabledManagers.Add(Def("CM_HuntingManager"));

        var xml = ScribeRoundTrip.Save(settings).TrimStart('\uFEFF');
        foreach (
            var removed in new[]
            {
                PawnKindDefOf.Muffalo.defName,
                Trainable,
                RemovedRecipe,
                ThingDefOf.Gold.defName,
            }
        )
        {
            xml = RemovedMod.Rename(xml, removed);
        }

        var root = XDocument.Parse(xml).Root!;
        root.Element("disabledManagers")!.Add(new XElement("li", RemovedMod.DefName));
        foreach (var label in new[] { "jobSettings", "jobDefaultSettings", "compDefaultSettings" })
        {
            var lists = root.Descendants(label).ToList();
            Expect.IsNotEmpty(lists, label);
            foreach (var list in lists)
            {
                list.AddFirst(
                    new XElement(
                        "li",
                        new XAttribute("Class", MissingClass),
                        new XElement("def", RemovedMod.DefName)
                    )
                );
            }
        }
        return root;
    }
}
