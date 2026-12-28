// ManagerTabProductionSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.Playing)]
internal sealed class ManagerTabProductionSceneTests
{
    // Regression guard: the grouped recipe list used to be rebuilt on every GUI event, which
    // dropped the frame rate to around 10 FPS while it was shown.
    [Test]
    public static void WorkbenchGroupsAreReusedUntilTheTabRefreshes()
    {
        using var scene = new ManagerScene();
        var tab = new ManagerTab_Production(scene.Manager);
        tab.PreOpen();

        var first = tab.WorkbenchGroups;
        Expect.IsTrue(ReferenceEquals(first, tab.WorkbenchGroups));

        tab.PreOpen();
        Expect.IsFalse(ReferenceEquals(first, tab.WorkbenchGroups));
    }

    private static readonly HashSet<Def> _iconsDrawn = [];

    private static void RecordDefIcon(Def def) => _iconsDrawn.Add(def);

    [Test]
    public static IEnumerator AvailableRecipesDrawTheirIcons()
    {
        using var scene = new ManagerScene();
        _ = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("ElectricStove"),
            scene.Cells(1, 1, offsetX: -12, offsetZ: -12).First()
        );
        _ = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("TableStonecutter"),
            scene.Cells(1, 1, offsetX: -12, offsetZ: -6).First()
        );
        var simpleMeal = DefDatabase<RecipeDef>.GetNamed("CookMealSimple");
        var anyStoneBlocks = DefDatabase<RecipeDef>.GetNamed("Make_StoneBlocksAny");

        // Vanilla has an icon for the meal, but none for a recipe that can make any stone block.
        Expect.AreEqual<Def?>(simpleMeal, ManagerTab_Production.PickIconDef(simpleMeal));
        var anyStoneBlocksIcon = ManagerTab_Production.PickIconDef(anyStoneBlocks);
        Expect.IsTrue(
            anyStoneBlocksIcon is ThingDef block
                && block.IsWithinCategory(ThingCategoryDefOf.StoneBlocks),
            $"the icon for any stone blocks is {anyStoneBlocksIcon}"
        );

        var tab = scene.Manager.Tabs.OfType<ManagerTab_Production>().Single();
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.DefIcon))!,
            prefix: new HarmonyMethod(typeof(ManagerTabProductionSceneTests), nameof(RecordDefIcon))
        );
        _iconsDrawn.Clear();
        tab.Tabs.ShowAvailable();
        yield return UiSmoke.DrawManagerTab(scene, tab, null, "the Production tab (Available)");
        tab.Tabs.ShowJobList();

        Expect.IsTrue(_iconsDrawn.Contains(simpleMeal), "drew the icon of a simple meal");
        Expect.IsTrue(
            _iconsDrawn.Contains(anyStoneBlocksIcon!),
            "drew an icon for any stone blocks"
        );
    }

    // Regression guard: the label isn't clickable, but its tooltip used to say 'Click to open
    // threshold details.'.
    [Test]
    public static void ReadOnlyThresholdTooltipShowsTheCountsWithoutOfferingAClick()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = DefDatabase<RecipeDef>.GetNamed("CookMealSimple");
        var trigger = job.TriggerThreshold;
        trigger.TargetCount = 987;
        trigger.TryCountCurrentItems = (out count, out thrown) =>
        {
            count = 42;
            thrown = null;
            return true;
        };

        foreach (
            var op in new[] { Trigger_Threshold.Ops.LowerThan, Trigger_Threshold.Ops.NoThreshold }
        )
        {
            trigger.Op = op;
            var tooltip = ManagerTab_Production.ReadOnlyThresholdTooltip(trigger);

            Expect.IsFalse(tooltip.Contains("click", StringComparison.OrdinalIgnoreCase));
            if (trigger.HasThreshold)
            {
                Expect.IsTrue(tooltip.Contains("42", StringComparison.Ordinal));
                Expect.IsTrue(tooltip.Contains("987", StringComparison.Ordinal));
            }
        }
    }
}
