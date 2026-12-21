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
