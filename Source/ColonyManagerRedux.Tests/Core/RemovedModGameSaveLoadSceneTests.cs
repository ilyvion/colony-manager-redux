// RemovedModGameSaveLoadSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml.Linq;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// A real saved game in which a job of every type, and the manager's other data, refers to defs and
/// classes of a mod that was removed. The fixture generates a world of its own, and runs after the
/// other <c>Playing</c> fixtures, so none needs the shared one generated again after it.
/// </summary>
[TestFixture(TestType.Playing)]
[ExecutionPriority(DevTools.Testing.Priority.Last)]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "Sets up a job of every type."
)]
internal sealed class RemovedModGameSaveLoadSceneTests : IWorldGeneration
{
    private const string SaveName = "ColonyManagerRedux_RemovedModGameSaveLoadSceneTests";
    private const string MissingClass = "RemovedMod.Turrets";
    private const string MissingAnimalError = "Loaded Livestock job without a valid pawn kind";
    private const string NotLoadedWarning = "no longer loaded";
    private const string RemovedPowerBuildingWarning =
        "Removing thingDef chapter " + RemovedMod.DefName;
    private const int MaxRuns = 20;

    WorldGenerationSettings IWorldGeneration.WorldGenerationSettings => new();

    private static string SavePath => GenFilePaths.FilePathForSavedGame(SaveName);

    private static Manager CurrentManager => Manager.For(Find.CurrentMap);

    [Test]
    [ErrorsAllowed(MissingAnimalError)]
    [WarningsAllowed(NotLoadedWarning, RemovedPowerBuildingWarning)]
    public static IEnumerator AGameWithJobsOfARemovedModLoadsDrawsWorksAndSavesAgain()
    {
        using var restorer = new StateRestorer();
        PinSettings(restorer);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        try
        {
            var expectedJobs = SetUpAndSave();

            var loaded = new Boxed<bool>(false);
            yield return GameSaveLoadSceneTests.LoadGame(SaveName, loaded);
            if (!loaded.Value)
            {
                yield break;
            }
            ExpectJobs(expectedJobs);

            yield return DrawEveryTab();
            WorkThroughAllJobs();
            // Again, with the logs and history of the work.
            yield return DrawEveryTab();

            GameDataSaveLoader.SaveGame(SaveName);
            var nulls = ManagerElement(XDocument.Load(SavePath))
                .Descendants("li")
                .Where(e => e.Value == "null" && e.Parent!.Name != "ancientDangerRects")
                .Select(e => e.Parent!.Name.LocalName);
            Expect.AreEqual("", string.Join(", ", nulls), "Lists saved with a null in them");

            loaded.Value = false;
            yield return GameSaveLoadSceneTests.LoadGame(SaveName, loaded);
            if (!loaded.Value)
            {
                yield break;
            }
            ExpectJobs(expectedJobs);
            yield return DrawEveryTab();
        }
        finally
        {
            MainTabWindow_Manager.CurrentTab = null!;
            File.Delete(SavePath);
        }
    }

    private static void PinSettings(StateRestorer restorer)
    {
        ManagerScene.PinSettings(restorer);
        restorer.Set(
            () => DebugSettings.enableStoryteller,
            v => DebugSettings.enableStoryteller = v,
            false
        );
        restorer.Set(
            () => DebugSettings.enableRandomMentalStates,
            v => DebugSettings.enableRandomMentalStates = v,
            false
        );
        restorer.Set(() => Prefs.PauseOnLoad, v => Prefs.PauseOnLoad = v, true);
        var settings = ColonyManagerReduxMod.Settings;
        restorer.Set(
            () => settings.RecordHistoricalData,
            v => settings.RecordHistoricalData = v,
            true
        );
    }

    /// <summary>
    /// Saves the game with the removed mod's data in it, and returns the types of the jobs that
    /// stay without the mod.
    /// </summary>
    private static List<Type> SetUpAndSave()
    {
        var manager = CurrentManager;
        // The Power tab makes its job once this is researched.
        var research = DefDatabase<ResearchProjectDef>.GetNamed("PowerManagement");
        Find.ResearchManager.progress[research] = research.Cost;
        SpawnStation(manager.map);
        _ = manager.Tabs.OfType<ManagerTab_Power>().Single().SelectedJob;

        var mining = AddJob<ManagerJob_Mining>("CM_MiningManager");
        mining.TriggerThreshold.ScaleWith(TargetScalerDefOf.CM_TargetScaler_TamedAnimals);
        ((TargetScaler_TamedAnimals)mining.TriggerThreshold.Scaler).SelectRace(
            PawnKindDefOf.Muffalo.race
        );
        _ = AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        _ = AddJob<ManagerJob_Foraging>("CM_ForagingManager");
        _ = AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        AddJob<ManagerJob_Livestock>("CM_LivestockManager").TriggerPawnKind.pawnKind =
            PawnKindDefOf.Muffalo;
        AddJob<ManagerJob_Production>("CM_ProductionManager").Recipe = Recipe("CookMealSimple");
        ManagerJob_Trading
            .GetOrCreateFor(manager)
            .SellEntries.Add(new TradeEntry(ThingDefOf.WoodLog, TradeDirection.Sell));
        var kept = manager.JobTracker.Jobs.Select(j => j.GetType()).ToList();
        Expect.AreEqual(
            DefDatabase<ManagerDef>.AllDefs.Count(d =>
                d.managerJobClass?.Assembly == typeof(ManagerJob_Mining).Assembly
            ),
            kept.Distinct().Count(),
            "There is a job of every type"
        );

        var removedRecipe = AddJob<ManagerJob_Production>("CM_ProductionManager");
        removedRecipe.Recipe = Recipe("CookMealFine");
        var removedClass = new TestManagerJobA(manager) { IsManaged = true };
        manager.JobTracker.Add(removedClass);
        manager.CompsOfType<IJobLogger>().First().AddLog(ManagerScene.NewLog(removedClass));

        GameDataSaveLoader.SaveGame(SaveName);
        var save = XDocument.Load(SavePath);
        ReferToRemovedMod(ManagerElement(save), removedRecipe, removedClass);
        save.Save(SavePath);
        return kept;
    }

    private static RecipeDef Recipe(string name) => DefDatabase<RecipeDef>.GetNamed(name);

    private static T AddJob<T>(string managerDefName)
        where T : ManagerJob
    {
        var manager = CurrentManager;
        var job = (T)
            ManagerDefMaker.MakeManagerJob(
                DefDatabase<ManagerDef>.GetNamed(managerDefName),
                manager
            )!;
        job.IsManaged = true;
        manager.JobTracker.Add(job);
        return job;
    }

    private static void SpawnStation(Map map)
    {
        var def = DefDatabase<ThingDef>.GetNamed("CM_ManagerStation");
        var station = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        station.SetFactionDirect(Faction.OfPlayer);
        _ = GenSpawn.Spawn(station, map.Center, map);
        PowerStation(map);
    }

    // The station isn't connected to power, so loading turns it off.
    private static void PowerStation(Map map) =>
        map
            .listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("CM_ManagerStation"))
            .Single()
            .TryGetComp<CompPowerTrader>()
            .PowerOn = true;

    private static XElement ManagerElement(XDocument save) =>
        save.Descendants("li")
            .Single(e => (string?)e.Attribute("Class") == typeof(Manager).FullName);

    private static XElement SavedJob(XElement jobs, ManagerJob job) =>
        jobs.Elements().Single(e => (string?)e.Element("loadID") == $"{job.LoadID}");

    private static void ReferToRemovedMod(
        XElement manager,
        ManagerJob removedRecipe,
        ManagerJob removedClass
    )
    {
        var jobs = manager.Elements("jobStack").Elements("jobs").Single();

        foreach (
            var list in new[]
            {
                "allowedAnimals",
                "allowedPlants",
                "allowedTrees",
                "allowedMinerals",
                "allowedBuildings",
                "allowedIngredients",
                "allowedDefs",
                "disallowedSpecialFilters",
            }
        )
        {
            var saved = jobs.Descendants(list).ToList();
            Expect.IsNotEmpty(saved, list);
            saved.ForEach(e => e.Add(new XElement("li", RemovedMod.DefName)));
        }
        foreach (var reference in new[] { "race", "pawnKind", "thing" })
        {
            var saved = jobs.Descendants(reference).ToList();
            Expect.IsNotEmpty(saved, reference);
            saved.ForEach(e => e.Value = RemovedMod.DefName);
        }

        foreach (var chapters in jobs.Descendants("chapters").Where(e => e.HasElements).ToList())
        {
            var chapter = new XElement(chapters.Elements().First());
            foreach (
                var def in chapter
                    .Descendants()
                    .Where(e => e.Name.LocalName is "def" or "historyChapterDef" or "thingDef")
            )
            {
                def.Value = RemovedMod.DefName;
            }
            chapters.AddFirst(chapter);
        }

        // What an integration with a mod that is no longer active saved in its job comp.
        foreach (var job in jobs.Elements())
        {
            job.Add(
                new XElement(
                    "valuesAnimalGenetics",
                    new XElement("keys", new XElement("li", RemovedMod.DefName)),
                    new XElement("values", new XElement("li", "1"))
                )
            );
        }

        SavedJob(jobs, removedRecipe).SetElementValue("recipe", RemovedMod.DefName);
        SavedJob(jobs, removedClass).SetAttributeValue("Class", MissingClass);
        manager
            .Descendants()
            .Single(e => (string?)e.Element("originatingJob") == removedClass.GetUniqueLoadID())
            .SetElementValue("originatingDef", RemovedMod.DefName);

        manager.Descendants("hiddenJobTypes").Single().Add(new XElement("li", RemovedMod.DefName));
        manager
            .Elements("tabs")
            .Single()
            .AddFirst(new XElement("li", new XAttribute("Class", MissingClass)));
    }

    private static void ExpectJobs(List<Type> expected)
    {
        var types = CurrentManager.JobTracker.Jobs.Select(j => j.GetType()).ToList();
        Expect.IsTrue(
            types.SequenceEqual(expected),
            $"The loaded jobs are {string.Join(", ", types.Select(t => t.Name))}"
        );
    }

    private static IEnumerator DrawEveryTab()
    {
        var manager = CurrentManager;
        PowerStation(manager.map);
        foreach (var tab in manager.Tabs)
        {
            MainTabWindow_Manager.CurrentTab = tab;
            if (
                manager.JobTracker.Jobs.FirstOrDefault(j => j.Tab == tab) is { } job
                && tab is not ManagerTab_Overview
            )
            {
                tab.Selected = job;
            }
            yield return UiSmoke.DrawManagerWindow(tab, $"the {tab.Label} tab");
        }
    }

    private static void WorkThroughAllJobs()
    {
        var manager = CurrentManager;
        var tracker = manager.JobTracker;
        manager.map.resourceCounter.UpdateResourceCounts();
        foreach (var job in tracker.Jobs)
        {
            job.Untouch();
        }

        for (var i = 0; i < MaxRuns && tracker.HasWork; i++)
        {
            ManagerScene.RunToCompletion(manager.TryDoWork());
        }

        Expect.IsFalse(tracker.HasWork, "There is nothing left to do");
        foreach (var job in tracker.Jobs)
        {
            // A livestock job has nothing to work on without its animal.
            var works = job is not ManagerJob_Livestock;
            Expect.AreEqual(works, job.CausedException == null, $"{job}: {job.CausedException}");
            Expect.AreEqual(works, job.HasBeenUpdated, $"{job} was worked on");
        }
    }
}
