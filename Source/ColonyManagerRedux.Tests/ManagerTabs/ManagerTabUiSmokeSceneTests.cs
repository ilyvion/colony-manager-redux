// ManagerTabUiSmokeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Opens the manager window on each built-in tab, with a representative job, and lets it draw a
/// few frames: any exception in the tab's drawing code fails the test.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabUiSmokeSceneTests
{
    private static ThingDef Stove => DefDatabase<ThingDef>.GetNamed("ElectricStove");

    private static RecipeDef CookSimpleMeal => DefDatabase<RecipeDef>.GetNamed("CookMealSimple");

    private static TTab Tab<TTab>(ManagerScene scene)
        where TTab : ManagerTab => scene.Manager.Tabs.OfType<TTab>().Single();

    private static IntVec3 Cell(ManagerScene scene, int index) =>
        scene.Cells(1, 1, offsetX: -12, offsetZ: (index * 3) - 12).First();

    private static IEnumerator DrawTab(
        ManagerScene scene,
        ManagerTab tab,
        ManagerJob? selected,
        string what
    ) => UiSmoke.DrawManagerTab(scene, tab, selected, what);

    [Test]
    public static IEnumerator OverviewTabDraws()
    {
        using var scene = new ManagerScene();
        _ = scene.SpawnColonist(Cell(scene, 0));
        var job = scene.AddMiningJob();

        yield return DrawTab(scene, Tab<ManagerTab_Overview>(scene), job, "the Overview tab");
    }

    [Test]
    public static IEnumerator LogsTabDraws()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        scene.Manager.CompsOfType<IJobLogger>().First().AddLog(ManagerScene.NewLog(job));

        yield return DrawTab(scene, Tab<ManagerTab_Logs>(scene), null, "the Logs tab");
    }

    [Test]
    public static IEnumerator HuntingTabDraws()
    {
        using var scene = new ManagerScene();
        _ = scene.SpawnAnimal(PawnKindDefOf.Muffalo, Cell(scene, 0));
        var job = scene.AddHuntingJob(PawnKindDefOf.Muffalo);

        yield return DrawTab(scene, Tab<ManagerTab_Hunting>(scene), job, "the Hunting tab");
    }

    [Test]
    public static IEnumerator TabDrawsTheExceptionOfAJobThatThrew()
    {
        using var scene = new ManagerScene();
        var job = scene.AddHuntingJob(PawnKindDefOf.Muffalo);
        job.CausedException = new InvalidOperationException("Thrown on purpose by a UI test");

        yield return DrawTab(
            scene,
            Tab<ManagerTab_Hunting>(scene),
            job,
            "the Hunting tab with a job that threw"
        );
    }

    [Test]
    public static IEnumerator ForestryTabDrawsEachJobType()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var tab = Tab<ManagerTab_Forestry>(scene);

        foreach (var type in Enum.GetValues<ManagerJob_Forestry.ForestryJobType>())
        {
            job.Type = type;
            yield return DrawTab(scene, tab, job, $"the Forestry tab ({type})");
        }
    }

    [Test]
    public static IEnumerator ForagingTabDraws()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");

        yield return DrawTab(scene, Tab<ManagerTab_Foraging>(scene), job, "the Foraging tab");
    }

    [Test]
    public static IEnumerator MiningTabDraws()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();

        yield return DrawTab(scene, Tab<ManagerTab_Mining>(scene), job, "the Mining tab");

        job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
        yield return DrawTab(
            scene,
            Tab<ManagerTab_Mining>(scene),
            job,
            "the Mining tab without a threshold"
        );
    }

    private static int _progressBarsDrawn;
    private static readonly HashSet<string> _regionTooltips = [];

    private static void CountProgressBar() => _progressBarsDrawn++;

    private static void RecordRegionTooltip(TipSignal tip)
    {
        if (tip.text != null)
        {
            _ = _regionTooltips.Add(tip.text);
        }
    }

    [Test]
    public static IEnumerator JobListEntriesDrawAProgressBarOnlyWithAThreshold()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        using var horizontalHook = new ScopedMethodHook(
            AccessTools.Method(typeof(Trigger), "DrawHorizontalProgressBar"),
            prefix: new HarmonyMethod(typeof(ManagerTabUiSmokeSceneTests), nameof(CountProgressBar))
        );
        using var verticalHook = new ScopedMethodHook(
            AccessTools.Method(typeof(Trigger), "DrawVerticalProgressBar"),
            prefix: new HarmonyMethod(typeof(ManagerTabUiSmokeSceneTests), nameof(CountProgressBar))
        );
        using var tooltipHook = new ScopedMethodHook(
            AccessTools.Method(
                typeof(TooltipHandler),
                nameof(TooltipHandler.TipRegion),
                [typeof(Rect), typeof(TipSignal)]
            ),
            prefix: new HarmonyMethod(
                typeof(ManagerTabUiSmokeSceneTests),
                nameof(RecordRegionTooltip)
            )
        );

        foreach (
            var op in new[] { Trigger_Threshold.Ops.LowerThan, Trigger_Threshold.Ops.NoThreshold }
        )
        {
            job.TriggerThreshold.Op = op;
            foreach (
                var tab in new ManagerTab[]
                {
                    Tab<ManagerTab_Mining>(scene),
                    Tab<ManagerTab_Overview>(scene),
                }
            )
            {
                var what = $"the {tab.Label} tab ({op})";
                _progressBarsDrawn = 0;
                _regionTooltips.Clear();
                yield return DrawTab(scene, tab, job, what);

                Expect.AreEqual(
                    job.TriggerThreshold.HasThreshold,
                    _progressBarsDrawn > 0,
                    $"{what} drew {_progressBarsDrawn} progress bars"
                );
                var status = job.TriggerThreshold.WithCountFailureNote(
                    job.TriggerThreshold.StatusTooltip
                );
                Expect.IsTrue(
                    _regionTooltips.Contains(status),
                    $"{what} has the tooltip '{status}'"
                );
            }
        }
    }

    [Test]
    public static void ProductionSubLabelShowsTheTargetOnlyWithAThreshold()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookSimpleMeal;
        var tab = Tab<ManagerTab_Production>(scene);

        foreach (var mode in Enum.GetValues<ManagerJob_Production.ProductionMode>())
        {
            job.Mode = mode;
            job.TriggerThreshold.TargetCount = 987;
            Expect.IsTrue(tab.GetSubLabel(job).Contains("987", StringComparison.Ordinal));

            job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
            Expect.IsFalse(tab.GetSubLabel(job).Contains("987", StringComparison.Ordinal));
        }
    }

    [Test]
    public static IEnumerator LivestockTabDrawsAvailableAndCurrent()
    {
        using var scene = new ManagerScene();
        _ = scene.SpawnAnimal(PawnKindDefOf.Muffalo, Cell(scene, 0), Faction.OfPlayer);
        _ = scene.SpawnAnimal(PawnKindDefOf.Muffalo, Cell(scene, 1));
        var tab = Tab<ManagerTab_Livestock>(scene);
        var job = scene.Register((ManagerJob_Livestock)tab.MakeNewJob(PawnKindDefOf.Muffalo)!);

        ManagerJob_Trading.GetOrCreateFor(scene.Manager).IsSuspended = true;
        foreach (var strategy in Enum.GetValues<ManagerJob_Livestock.LivestockCullingStrategy>())
        {
            job.CullingStrategy = strategy;
            yield return DrawTab(scene, tab, job, $"the Livestock tab (Current, {strategy})");
        }

        tab.Tabs.ShowAvailable();
        yield return DrawTab(scene, tab, null, "the Livestock tab (Available)");
        tab.Tabs.ShowJobList();
    }

    [Test]
    public static IEnumerator ProductionTabDrawsEachModeAndAvailable()
    {
        using var scene = new ManagerScene();
        _ = scene.SpawnBuilding(Stove, Cell(scene, 0));
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookSimpleMeal;
        var tab = Tab<ManagerTab_Production>(scene);

        foreach (var mode in Enum.GetValues<ManagerJob_Production.ProductionMode>())
        {
            job.Mode = mode;
            yield return DrawTab(scene, tab, job, $"the Production tab ({mode})");

            job.TriggerThreshold.Op = Trigger_Threshold.Ops.NoThreshold;
            yield return DrawTab(
                scene,
                tab,
                job,
                $"the Production tab ({mode}) without a threshold"
            );
        }

        tab.Tabs.ShowAvailable();
        yield return DrawTab(scene, tab, null, "the Production tab (Available)");
        tab.Tabs.ShowJobList();
    }

    [Test]
    public static IEnumerator ScaledTargetsDrawAndStayScaled()
    {
        using var scene = new ManagerScene();
        _ = scene.SpawnBuilding(Stove, Cell(scene, 0));
        var production = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        production.Recipe = CookSimpleMeal;
        var mining = scene.AddMiningJob();

        foreach (var scalerDef in TargetScalerDef.AllInOrder)
        {
            foreach (var mode in Enum.GetValues<ManagerJob_Production.ProductionMode>())
            {
                production.Mode = mode;
                var trigger = production.TriggerThreshold;
                trigger.ScaleWith(scalerDef);
                trigger.TargetPerUnit = 1.5f;
                trigger.TargetBase = 4;
                var what = $"the Production tab ({mode}) with a target per {scalerDef.label}";
                yield return DrawTab(scene, Tab<ManagerTab_Production>(scene), production, what);

                Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, trigger.TargetMode, what);
                Expect.AreEqual(scalerDef, trigger.Scaler.def, what);
                Expect.AreEqual(1.5f, trigger.TargetPerUnit, what);
                Expect.AreEqual(4, trigger.TargetBase, what);
            }

            mining.TriggerThreshold.ScaleWith(scalerDef);
            mining.TriggerThreshold.TargetPerUnit = 2.25f;
            yield return DrawTab(
                scene,
                Tab<ManagerTab_Mining>(scene),
                mining,
                $"the Mining tab with a target per {scalerDef.label}"
            );
            Expect.AreEqual(
                Trigger_Threshold.TargetModes.Scaled,
                mining.TriggerThreshold.TargetMode
            );
            Expect.AreEqual(2.25f, mining.TriggerThreshold.TargetPerUnit);
        }
    }

    [Test]
    public static IEnumerator ThresholdsThatAllowBuildingsDraw()
    {
        using var scene = new ManagerScene();
        var production = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        production.Recipe = DefDatabase<RecipeDef>.GetNamed("Make_SculptureSmall");
        Expect.IsTrue(production.TriggerThreshold.AllowsBuildings);
        yield return DrawTab(
            scene,
            Tab<ManagerTab_Production>(scene),
            production,
            "the Production tab with a recipe that makes a building"
        );

        var mining = scene.AddMiningJob();
        mining.TriggerThreshold.ThresholdFilter.SetAllow(ThingDefOf.Bed, true);
        Expect.IsTrue(mining.TriggerThreshold.AllowsBuildings);
        yield return DrawTab(
            scene,
            Tab<ManagerTab_Mining>(scene),
            mining,
            "the Mining tab with a threshold that allows a building"
        );
    }

    /// <summary>Makes the Power tab available in <paramref name="scene"/>, with no job selected.</summary>
    private static ManagerTab_Power UnlockPowerTab(ManagerScene scene)
    {
        var research = DefDatabase<ResearchProjectDef>.GetNamed("PowerManagement");
        var progress = Find.ResearchManager.progress;
        var hadProgress = progress.TryGetValue(research, out var previousProgress);
        scene.OnDispose(() =>
        {
            if (hadProgress)
            {
                progress[research] = previousProgress;
            }
            else
            {
                _ = progress.Remove(research);
            }
        });
        progress[research] = research.Cost;
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(
            () => settings.RecordHistoricalData,
            v => settings.RecordHistoricalData = v,
            true
        );
        var station = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("CM_ManagerStation"),
            Cell(scene, 0)
        );
        station.GetComp<CompPowerTrader>().PowerOn = true;
        var tab = Tab<ManagerTab_Power>(scene);
        scene.Set(() => tab.Selected, v => tab.Selected = v, null);
        return tab;
    }

    [Test]
    public static IEnumerator PowerTabDraws()
    {
        using var scene = new ManagerScene();
        var tab = UnlockPowerTab(scene);

        // The tab makes the map's Power job itself once the research is done.
        yield return DrawTab(scene, tab, tab.SelectedJob, "the Power tab");
    }

    [Test]
    public static IEnumerator PowerTabDrawsValuesAtTheLimitsOfAnInt()
    {
        using var scene = new ManagerScene();
        var tab = UnlockPowerTab(scene);
        var job = tab.SelectedJob;
        var trading = job.tradingHistory._chapters;
        trading[0].Add(int.MaxValue, 0, 0);
        trading[1].Add(int.MinValue, 0, 0);
        foreach (var chapter in job.CompOfType<CompManagerJobHistory>()!.History._chapters)
        {
            chapter.Add(int.MaxValue, 0, 0);
        }

        yield return DrawTab(scene, tab, job, "the Power tab with values at int's limits");
    }

    [Test]
    public static IEnumerator TradingTabDrawsEachEntriesTab()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Trading>("CM_TradingManager");
        var tab = Tab<ManagerTab_Trading>(scene);

        foreach (var record in tab.TabList)
        {
            var previous = record.CurrentTab();
            scene.OnDispose(() => record.CurrentTab() = previous);
            record.CurrentTab() = record.Tab;
            yield return DrawTab(scene, tab, job, $"the Trading tab ({record.Tab.Title})");
        }
    }

    private static readonly HashSet<string> _reorderTooltips = [];

    private static void RecordReorderTooltip(TipSignal tooltip) =>
        _reorderTooltips.Add(tooltip.text);

    [Test]
    public static IEnumerator TradingTabReorderTooltipsNameTheListsOwnPriority()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Trading>("CM_TradingManager");
        var tab = Tab<ManagerTab_Trading>(scene);
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(Utilities), nameof(Utilities.DrawReorderButton)),
            prefix: new HarmonyMethod(
                typeof(ManagerTabUiSmokeSceneTests),
                nameof(RecordReorderTooltip)
            )
        );

        foreach (var direction in Enum.GetValues<TradeDirection>())
        {
            job.EntriesFor(direction).Add(new TradeEntry(ThingDefOf.Steel, direction));
            job.EntriesFor(direction).Add(new TradeEntry(ThingDefOf.WoodLog, direction));

            var record = tab.TabList.Single(r =>
                r.Tab.Title == $"ColonyManagerRedux.Trading.{direction}".Translate()
            );
            var previous = record.CurrentTab();
            scene.OnDispose(() => record.CurrentTab() = previous);
            record.CurrentTab() = record.Tab;
            _reorderTooltips.Clear();
            yield return DrawTab(scene, tab, job, $"the Trading tab ({direction})");

            foreach (var change in new[] { "Increase", "Decrease" })
            {
                var key = $"ColonyManagerRedux.Trading.{change}Priority.{direction}";
                Expect.IsTrue(key.CanTranslate(), key);
                Expect.IsTrue(
                    _reorderTooltips.Contains(new TipSignal(key.Translate()).text),
                    $"{key} is among: {string.Join(" | ", _reorderTooltips)}"
                );
            }
        }
    }

    [Test]
    public static IEnumerator ImportExportTabDrawsBothModes()
    {
        using var scene = new ManagerScene();
        _ = scene.AddMiningJob();
        var tab = Tab<ManagerTab_ImportExport>(scene);
        var previousMode = tab._templateMode;
        scene.OnDispose(() => tab.SetMode(previousMode));

        foreach (var templateMode in new[] { false, true })
        {
            tab.SetMode(templateMode);
            yield return DrawTab(
                scene,
                tab,
                null,
                $"the Import/Export tab ({(templateMode ? "templates" : "job saves")})"
            );
        }
    }
}
