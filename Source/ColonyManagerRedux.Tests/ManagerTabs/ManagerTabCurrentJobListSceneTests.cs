// ManagerTabCurrentJobListSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The rect the 'Current' tab of the Livestock and Production tabs gives the base job list.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabCurrentJobListSceneTests
{
    // Captures the rect passed to ManagerTab.DoJobList instead of drawing it.
    private sealed class JobListRectCapture : IDisposable
    {
        public static Rect? Captured;
        private readonly Harmony _harmony = new("ColonyManagerRedux.Tests.JobListRectCapture");

        public JobListRectCapture()
        {
            Captured = null;
            _ = _harmony.Patch(
                AccessTools.Method(typeof(ManagerTab), "DoJobList")!,
                prefix: new HarmonyMethod(typeof(JobListRectCapture), nameof(Prefix))
            );
        }

        private static bool Prefix(Rect rect)
        {
            Captured = rect;
            return false;
        }

        public void Dispose()
        {
            _harmony.UnpatchAll(_harmony.Id);
            Captured = null;
        }
    }

    private static void ExpectJobListBelowTabStripMargin(Tab currentTab)
    {
        using var capture = new JobListRectCapture();

        currentTab.DoTabContents(new Rect(0f, 0f, 200f, 400f));

        Expect.IsTrue(JobListRectCapture.Captured.HasValue, "the base job list is drawn");
        var rect = JobListRectCapture.Captured!.Value;
        Expect.AreEqual(Margin, rect.y, "the job list starts a margin below the tab strip");
        Expect.AreEqual(400f - Margin, rect.height, "the job list keeps the rest of the height");
        Expect.AreEqual(0f, rect.x);
        Expect.AreEqual(200f, rect.width);
    }

    [Test]
    public static void LivestockCurrentTabLeavesAMarginAboveTheJobList()
    {
        using var scene = new ManagerScene();
        var tab = scene.Manager.Tabs.OfType<ManagerTab_Livestock>().Single();

        ExpectJobListBelowTabStripMargin(tab.Tabs.CurrentJobListTab);
    }

    [Test]
    public static void ProductionCurrentTabLeavesAMarginAboveTheJobList()
    {
        using var scene = new ManagerScene();
        var tab = scene.Manager.Tabs.OfType<ManagerTab_Production>().Single();

        ExpectJobListBelowTabStripMargin(tab.Tabs.CurrentJobListTab);
    }
}
