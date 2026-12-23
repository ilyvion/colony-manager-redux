// TriggerThresholdConfigUiSmokeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Draws a threshold trigger's settings, as a manager tab does, and checks their layout.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TriggerThresholdConfigUiSmokeSceneTests
{
    [Test]
    public static IEnumerator ThresholdLabelTooLongForOneLineMakesItsRowTaller()
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(scene.Cells(3, 3));
        var job = scene.AddMiningJob();
        var trigger = job.TriggerThreshold;
        trigger.Op = Trigger_Threshold.Ops.LowerThan;
        const float Width = 300f;
        const float EntryHeight = 30f;

        var shortHeight = 0f;
        var longHeight = 0f;
        yield return UiSmoke.Draw(
            rect =>
            {
                var cur = rect.position;
                trigger.DrawTriggerConfig(ref cur, Width, EntryHeight, "Active if:", "tip", []);
                shortHeight = cur.y - rect.y;

                cur = rect.position;
                trigger.DrawTriggerConfig(
                    ref cur,
                    Width,
                    EntryHeight,
                    string.Concat(Enumerable.Repeat("a long threshold label ", 8)),
                    "tip",
                    []
                );
                longHeight = cur.y - rect.y;
            },
            "threshold configs with a short and a long label"
        );

        Expect.IsTrue(
            longHeight > shortHeight,
            $"the long label's row ({longHeight}) is taller than the short one's ({shortHeight})"
        );
    }

    private static readonly List<string> _tooltips = [];

    private static void RecordTooltip(TipSignal tip)
    {
        if (tip.text != null)
        {
            _tooltips.Add(tip.text);
        }
    }

    private static TTab Tab<TTab>(ManagerScene scene)
        where TTab : ManagerTab => scene.Manager.Tabs.OfType<TTab>().Single();

    // each built-in tab whose job settings draw a threshold, with a job of its own
    private static (ManagerTab Tab, ManagerJob Job, Trigger_Threshold Trigger)[] TabsWithAThreshold(
        ManagerScene scene
    )
    {
        var livestockTab = Tab<ManagerTab_Livestock>(scene);
        var livestock = scene.Register(
            (ManagerJob_Livestock)livestockTab.MakeNewJob(PawnKindDefOf.Muffalo)!
        );
        livestock.CullingStrategy = ManagerJob_Livestock.LivestockCullingStrategy.Butcher;
        livestock.MeatMode = ManagerJob_Livestock.LivestockMeatMode.OnlyWhenLowOnMeat;

        var mining = scene.AddMiningJob();
        var hunting = scene.AddHuntingJob(PawnKindDefOf.Muffalo);
        var forestry = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var foraging = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");
        return
        [
            (Tab<ManagerTab_Mining>(scene), mining, mining.TriggerThreshold),
            (Tab<ManagerTab_Hunting>(scene), hunting, hunting.TriggerThreshold),
            (Tab<ManagerTab_Forestry>(scene), forestry, forestry.TriggerThreshold),
            (Tab<ManagerTab_Foraging>(scene), foraging, foraging.TriggerThreshold),
            (livestockTab, livestock, livestock.MeatThreshold),
        ];
    }

    [Test]
    public static IEnumerator ThresholdTooltipsGiveThePerColonistCalculationOnce()
    {
        using var scene = new ManagerScene();
        _ = scene.SpawnColonist(scene.Cells(1, 1, offsetX: -12).First());
        using var tooltipHook = new ScopedMethodHook(
            AccessTools.Method(
                typeof(TooltipHandler),
                nameof(TooltipHandler.TipRegion),
                [typeof(Rect), typeof(TipSignal)]
            ),
            prefix: new HarmonyMethod(
                typeof(TriggerThresholdConfigUiSmokeSceneTests),
                nameof(RecordTooltip)
            )
        );

        foreach (var (tab, job, trigger) in TabsWithAThreshold(scene))
        {
            trigger.Op = Trigger_Threshold.Ops.LowerThan;
            trigger.TargetMode = Trigger_Threshold.TargetModes.PerColonist;
            trigger.TargetPerColonist = 20f;
            trigger.TargetBase = 50;
            scene.Manager.Population.Invalidate();

            _tooltips.Clear();
            yield return UiSmoke.DrawManagerTab(scene, tab, job, $"the {tab.Label} tab");

            var formula = trigger.PerColonistFormula;
            var configTooltips = _tooltips
                .Where(t => t.Contains(formula, StringComparison.Ordinal))
                .ToList();
            Expect.IsTrue(
                configTooltips.Count > 0,
                $"the {tab.Label} tab has a tooltip with '{formula}'"
            );
            foreach (var tooltip in configTooltips)
            {
                Expect.IsFalse(
                    tooltip.Contains(trigger.TargetLabel, StringComparison.Ordinal),
                    $"the {tab.Label} tab's tooltip '{tooltip}' leaves the calculation to '{formula}'"
                );
            }
        }
    }
}
