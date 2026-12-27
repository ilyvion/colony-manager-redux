// ManagerJobProductionMissingDefsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Production;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading saved Production jobs whose recipe, ingredients, reserved ingredients or store mode are
/// defs that aren't loaded, such as those of a mod that was removed mid-save.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobProductionMissingDefsSceneTests
{
    private const string MissingDef = "RemovedMod_Def";
    private const string NotLoadedWarning = "no longer loaded";

    private static readonly ThingDef Stove = DefDatabase<ThingDef>.GetNamed("FueledStove");
    private static readonly RecipeDef MealRecipe = DefDatabase<RecipeDef>.GetNamed(
        "CookMealSimple"
    );
    private static readonly RecipeDef ButcherRecipe = DefDatabase<RecipeDef>.GetNamed(
        "ButcherCorpseFlesh"
    );
    private static readonly ThingDef Kept = ThingDef.Named("RawPotatoes");
    private static readonly ThingDef Removed = ThingDef.Named("RawCorn");

    private static ManagerJob_Production AddJob(ManagerScene scene, RecipeDef recipe)
    {
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = recipe;
        return job;
    }

    /// <summary>
    /// A meal job that needs to make meals and allows only <see cref="Kept"/> and
    /// <see cref="Removed"/>.
    /// </summary>
    private static ManagerJob_Production AddMealJob(ManagerScene scene, ProductionMode mode)
    {
        var job = AddJob(scene, MealRecipe);
        job.Mode = mode;
        job.ConsumeSurplusPerIngredient = mode == ProductionMode.ConsumeSurplus;
        job.TriggerThreshold.TargetCount =
            mode == ProductionMode.ConsumeSurplus ? 1 : SceneJobs.FarTarget;
        job.AllowedIngredients = [Kept, Removed];
        return job;
    }

    private static Building_WorkTable AddStove(ManagerScene scene) =>
        (Building_WorkTable)scene.SpawnBuilding(Stove, scene.Cells(1, 1, offsetX: -10).First());

    /// <summary>
    /// Saves the manager's jobs, renames <paramref name="defName"/> in the saved
    /// <paramref name="element"/> to <paramref name="savedAs"/>, and loads the jobs in place.
    /// Returns the warnings and errors logged while loading.
    /// </summary>
    private static List<(string Message, LogType Type)> Reload(
        ManagerScene scene,
        string element,
        string defName,
        string savedAs = MissingDef
    )
    {
        var harness = new ScribeRoundTrip.ManagerHarness(scene.Manager, scene.Manager.JobTracker);
        var xml = ScribeRoundTrip.Save(harness);
        var replaced = 0;
        xml = Regex.Replace(
            xml,
            $"<{element}>.*?</{element}>",
            saved =>
                Regex.Replace(
                    saved.Value,
                    $">{defName}<",
                    _ =>
                    {
                        replaced++;
                        return $">{savedAs}<";
                    }
                ),
            RegexOptions.Singleline
        );
        Expect.AreEqual(1, replaced, $"Saved defs replaced in {element}");

        return
        [
            .. LogCapture
                .Run(() => ScribeRoundTrip.Load(xml, harness))
                .Where(m => m.Type != LogType.Log),
        ];
    }

    private static ManagerJob_Production SingleJob(ManagerScene scene) =>
        scene.Manager.JobTracker.JobsOfType<ManagerJob_Production>().Single();

    private static void ExpectOneWarning(
        List<(string Message, LogType Type)> problems,
        params string[] mentions
    )
    {
        Expect.AreEqual(1, problems.Count, string.Join(" | ", problems.Select(m => m.Message)));
        Expect.AreEqual(LogType.Warning, problems[0].Type);
        foreach (var mention in mentions)
        {
            Expect.IsTrue(
                problems[0].Message.Contains(mention, StringComparison.Ordinal),
                problems[0].Message
            );
        }
    }

    // Ingredients

    [TestCase(ProductionMode.MaintainStock)]
    [TestCase(ProductionMode.ConsumeSurplus)]
    [WarningsAllowed(NotLoadedWarning)]
    public static void LoadedJobDropsAMissingIngredientAndMakesBillsWithTheOthers(
        ProductionMode mode
    )
    {
        using var scene = new ManagerScene();
        var stove = AddStove(scene);
        _ = scene.AddStockpile(scene.Cells(3, 3, offsetX: 10));
        _ = scene.SpawnThing(Kept, scene.Cells(1, 1, offsetX: 10).First(), 50);
        var id = AddMealJob(scene, mode).GetUniqueLoadID();

        var problems = Reload(scene, "allowedIngredients", Removed.defName);

        var job = SingleJob(scene);
        Expect.IsTrue(
            job.AllowedIngredients.SetEquals([Kept]),
            string.Join(", ", job.AllowedIngredients.Select(d => d?.defName ?? "null"))
        );
        ExpectOneWarning(problems, id, MissingDef);

        scene.RunJob(job);

        Expect.IsNull(job.CausedException, $"{job.CausedException}");
        var bill = stove.billStack.Bills.SingleOrDefault();
        Expect.IsNotNull(bill);
        Expect.IsTrue(bill?.ingredientFilter.AllowedThingDefs.SequenceEqual([Kept]) == true);
    }

    // A game that was saved again after its job had loaded a missing def holds a null in its place.
    [Test]
    public static void LoadedJobDropsASavedNullIngredient()
    {
        using var scene = new ManagerScene();
        _ = AddMealJob(scene, ProductionMode.MaintainStock);

        var problems = Reload(scene, "allowedIngredients", Removed.defName, savedAs: "null");

        Expect.IsTrue(SingleJob(scene).AllowedIngredients.SetEquals([Kept]));
        Expect.IsEmpty(problems);
    }

    [Test]
    [WarningsAllowed(NotLoadedWarning)]
    public static IEnumerator TabsOfALoadedJobWithAMissingIngredientDraw()
    {
        using var scene = new ManagerScene();
        _ = AddMealJob(scene, ProductionMode.ConsumeSurplus);
        _ = Reload(scene, "allowedIngredients", Removed.defName);
        var job = SingleJob(scene);

        foreach (
            var tab in new[] { job.Tab, scene.Manager.Tabs.OfType<ManagerTab_Overview>().Single() }
        )
        {
            yield return UiSmoke.DrawManagerTab(scene, tab, job, $"the {tab.Label} tab");
        }
    }

    // Reserved stock

    [Test]
    [WarningsAllowed(NotLoadedWarning)]
    public static void LoadedJobDropsAMissingReservedIngredientAndKeepsTheOthersAmounts()
    {
        using var scene = new ManagerScene();
        var saved = AddMealJob(scene, ProductionMode.MaintainStock);
        saved.ReservedStockOverrides = new()
        {
            [Removed] = 11,
            [Kept] = 22,
            [ThingDefOf.Steel] = 33,
        };
        var id = saved.GetUniqueLoadID();

        var problems = Reload(scene, "reservedStockOverrides", Removed.defName);

        var overrides = SingleJob(scene).ReservedStockOverrides;
        Expect.AreEqual(2, overrides.Count);
        Expect.AreEqual(22, overrides.GetValueOrDefault(Kept));
        Expect.AreEqual(33, overrides.GetValueOrDefault(ThingDefOf.Steel));
        ExpectOneWarning(problems, id, MissingDef);
    }

    // Store mode

    [Test]
    [WarningsAllowed(NotLoadedWarning)]
    public static void LoadedJobWithAMissingStoreModeStoresInTheBestStockpile()
    {
        using var scene = new ManagerScene();
        var saved = AddMealJob(scene, ProductionMode.MaintainStock);
        saved.StoreMode = BillStoreModeDefOf.DropOnFloor;
        var id = saved.GetUniqueLoadID();

        var problems = Reload(scene, "storeMode", BillStoreModeDefOf.DropOnFloor.defName);

        Expect.AreEqual(BillStoreModeDefOf.BestStockpile, SingleJob(scene).StoreMode);
        ExpectOneWarning(problems, id, MissingDef);
    }

    // Recipe

    [TestCase(ProductionMode.MaintainStock)]
    [TestCase(ProductionMode.ConsumeSurplus)]
    [WarningsAllowed(NotLoadedWarning)]
    public static void LoadedJobWithAMissingRecipeIsRemovedWithAWarningThatNamesIt(
        ProductionMode mode
    )
    {
        using var scene = new ManagerScene();
        var before = AddJob(scene, ButcherRecipe).GetUniqueLoadID();
        var lost = AddMealJob(scene, mode).GetUniqueLoadID();
        var after = AddJob(scene, ButcherRecipe).GetUniqueLoadID();

        var problems = Reload(scene, "recipe", MealRecipe.defName);

        var jobs = scene.Manager.JobTracker.Jobs.ToList();
        Expect.IsTrue(
            jobs.Select(j => j.GetUniqueLoadID()).SequenceEqual([before, after]),
            "The other jobs are kept in order"
        );
        Expect.IsTrue(jobs.Select(j => j.Priority).SequenceEqual([0, 1]));
        ExpectOneWarning(problems, lost, MissingDef);
    }

    [Test]
    [WarningsAllowed(NotLoadedWarning)]
    public static void JobsLinkedToALoadedJobWithAMissingRecipeLoseTheLink()
    {
        using var scene = new ManagerScene();
        var consumer = AddMealJob(scene, ProductionMode.MaintainStock);
        _ = consumer.LinkedProducers.Add(AddJob(scene, ButcherRecipe));

        var problems = Reload(scene, "recipe", ButcherRecipe.defName);

        var job = SingleJob(scene);
        Expect.AreEqual(MealRecipe, job.Recipe);
        Expect.IsEmpty(job.LinkedProducers);
        Expect.AreEqual(1, problems.Count, string.Join(" | ", problems.Select(m => m.Message)));

        scene.RunJob(job);
        Expect.IsNull(job.CausedException, $"{job.CausedException}");
    }

    [Test]
    [WarningsAllowed(NotLoadedWarning)]
    public static void TheSavedRunOfAJobWithAMissingRecipeIsDroppedWithoutAnotherWarning()
    {
        using var scene = new ManagerScene();
        var tracker = scene.Manager.JobTracker;
        var job = AddMealJob(scene, ProductionMode.MaintainStock);
        job.Untouch();
        _ = tracker.ContinueOrStartRun(mayExecute: false);
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
        for (var i = 0; i < 100 && tracker.Run?.PendingWork == null; i++)
        {
            coroutines.GameComponentTick();
        }
        Expect.IsNotNull(tracker.Run?.PendingWork, "The run has work to save");

        var problems = Reload(scene, "recipe", MealRecipe.defName);
        tracker.CancelRun("the game was loaded");
        problems.AddRange(LogCapture.Run(tracker.RestoreRun).Where(m => m.Type != LogType.Log));

        ExpectOneWarning(problems, MissingDef);
        Expect.IsNull(tracker.Run);
    }

    // The game drops a bill without a recipe from its work table while loading, before the bill
    // is told which table it is on.
    [Test]
    public static void CleanUpToleratesAManagedBillThatWasDroppedFromItsTableWhileLoading()
    {
        using var scene = new ManagerScene();
        _ = AddStove(scene);
        var producer = AddMealJob(scene, ProductionMode.MaintainStock);
        var consumer = AddJob(scene, ButcherRecipe);
        _ = consumer.LinkedProducers.Add(producer);
        scene.RunJob(producer);
        var bill = producer.ManagedBills.Single();
        bill.billStack.Delete(bill);
        bill.deleted = false;
        bill.billStack = null;

        producer.CleanUp();

        Expect.IsEmpty(producer.ManagedBills);
        Expect.IsEmpty(consumer.LinkedProducers);
    }

    [Test]
    [WarningsAllowed(NotLoadedWarning)]
    public static void ApplyingATemplateSaysWhichJobWithAMissingRecipeIsLeftOut()
    {
        using var scene = new ManagerScene();
        var manager = scene.Manager;
        var saved = AddMealJob(scene, ProductionMode.MaintainStock);
        var name = scene.NewTemplateName();
        ManagerJobTemplates.SaveTemplate(manager, name, [saved]);
        var path = ManagerJobTemplates.FilePath(name);
        var xml = File.ReadAllText(path);
        File.WriteAllText(
            path,
            xml.Replace(
                $"<recipe>{MealRecipe.defName}</recipe>",
                $"<recipe>{MissingDef}</recipe>",
                StringComparison.Ordinal
            )
        );
        int? added = null;

        var problems = LogCapture
            .Run(() => ManagerJobTemplates.ApplyTemplate(manager, name, count => added = count))
            .Where(m => m.Type != LogType.Log)
            .ToList();

        Expect.AreEqual(0, added);
        ExpectOneWarning(problems, MissingDef);
    }

    private static readonly List<string> _tooltips = [];

    private static void RecordTooltip(TipSignal tip)
    {
        if (tip.text != null)
        {
            _tooltips.Add(tip.text);
        }
    }

    // Past bug: the tooltip was the end of the log's sentence, "its recipe X is no longer loaded".
    [Test]
    public static IEnumerator TheImportWindowExplainsAMissingRecipeInAFullSentence()
    {
        using var scene = new ManagerScene();
        var job = AddJob(scene, null!);
        job._missingRecipeName = MissingDef;
        Expect.IsFalse(job.IsValid);
        var dialog = new Dialog_ImportJobs(scene.Manager, [job]);
        using var hook = new ScopedMethodHook(
            AccessTools.Method(
                typeof(TooltipHandler),
                nameof(TooltipHandler.TipRegion),
                [typeof(Rect), typeof(TipSignal)]
            ),
            prefix: new HarmonyMethod(
                typeof(ManagerJobProductionMissingDefsSceneTests),
                nameof(RecordTooltip)
            )
        );
        _tooltips.Clear();

        yield return UiSmoke.DrawWindow(
            dialog,
            () => Find.WindowStack.Add(dialog),
            "the import window"
        );

        var tooltip = _tooltips.Find(t => t.Contains(MissingDef, StringComparison.Ordinal));
        Expect.IsNotNull(tooltip, string.Join(" | ", _tooltips.Distinct()));
        Expect.IsTrue(
            tooltip != null && char.IsUpper(tooltip[0]) && tooltip.EndsWith('.'),
            $"'{tooltip}' is a full sentence"
        );
        Expect.AreEqual(
            LanguageData.Production.MissingRecipe(MissingDef).ToString(),
            tooltip,
            "The tooltip is translated"
        );
    }
}
