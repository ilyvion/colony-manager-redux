// ManagerCollectionsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="Manager.Tabs"/>, <see cref="JobTracker.Jobs"/> and <see cref="ManagerJob.Tab"/>:
/// the read-only views are reused across reads and stay in step with what they wrap.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerCollectionsSceneTests
{
    [Test]
    public static void TabsReturnsTheSameCollectionOnEveryRead()
    {
        using var scene = new ManagerScene();
        Expect.IsTrue(ReferenceEquals(scene.Manager.Tabs, scene.Manager.Tabs));
    }

    [Test]
    public static void JobsReturnsTheSameCollectionOnEveryRead()
    {
        using var scene = new ManagerScene();
        _ = scene.AddJob<TestManagerJobA>();
        var tracker = scene.Manager.JobTracker;
        Expect.IsTrue(ReferenceEquals(tracker.Jobs, tracker.Jobs));
    }

    [Test]
    public static void JobsReadBeforeAnAddIncludesTheAddedJob()
    {
        using var scene = new ManagerScene();
        var jobs = scene.Manager.JobTracker.Jobs;
        var job = scene.AddJob<TestManagerJobA>();
        Expect.IsTrue(jobs.Contains(job));
    }

    [Test]
    public static void JobsFollowsTheJobListLoadedIntoTheTracker()
    {
        using var scene = new ManagerScene();
        var saved = new JobTracker(scene.Manager);
        saved.Add(new TestManagerJobA(scene.Manager) { IsManaged = true });
        saved.Add(new TestManagerJobB(scene.Manager) { IsManaged = true });
        var xml = ScribeRoundTrip.Save(new ScribeRoundTrip.ManagerHarness(scene.Manager, saved));

        var loaded = new JobTracker(scene.Manager);
        Expect.AreEqual(0, loaded.Jobs.Count());
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));

        Expect.AreEqual(2, loaded.Jobs.Count());
        Expect.IsTrue(loaded.Jobs.First() is TestManagerJobA);
        Expect.IsTrue(loaded.Jobs.Last() is TestManagerJobB);
    }

    [Test]
    public static void TabForReturnsTheTabsTheManagerLoaded()
    {
        using var scene = new ManagerScene();
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(scene.Manager, scene.Manager)
        );

        var loaded = new Manager(scene.Map);
        var tabs = loaded.Tabs;
        var tabBeforeLoad = loaded.TabFor(typeof(ManagerTab_Overview));
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(loaded, loaded));

        var tabAfterLoad = loaded.TabFor(typeof(ManagerTab_Overview));
        Expect.IsFalse(ReferenceEquals(tabBeforeLoad, tabAfterLoad), "The tab was replaced");
        Expect.IsTrue(
            ReferenceEquals(loaded.Tabs.OfType<ManagerTab_Overview>().Single(), tabAfterLoad)
        );
        Expect.IsTrue(tabs.Contains(tabAfterLoad), "Tabs read before the load shows the new tab");
    }

    [Test]
    public static void TabForThrowsForATypeWithNoTab()
    {
        using var scene = new ManagerScene();
        var threw = false;
        try
        {
            _ = scene.Manager.TabFor(typeof(string));
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }
        Expect.IsTrue(threw);
    }

    [Test]
    public static void JobTabIsTheManagersTabOfItsDefsTabClass()
    {
        using var scene = new ManagerScene();
        ManagerJob[] jobs =
        [
            scene.AddJob<TestManagerJobA>(),
            scene.AddJob<ManagerJob_Power>("CM_PowerManager"),
        ];

        foreach (var job in jobs)
        {
            var expected = scene.Manager.Tabs.Single(t => t.GetType() == job.Def.managerTabClass);
            Expect.IsTrue(ReferenceEquals(expected, job.Tab), $"{job.GetType().Name}.Tab");
        }
    }
}
