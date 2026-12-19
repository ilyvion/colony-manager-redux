// ManagerTabBridgeHooksSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary><see cref="ManagerTab.ListsJob"/> on the built-in tabs.</summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabBridgeHooksSceneTests
{
    [Test]
    public static void AJobTypesTabListsOnlyItsJobsAndOverviewListsAll()
    {
        using var scene = new ManagerScene();
        var hunting = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var power = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        var huntingTab = scene.Manager.TabFor(typeof(ManagerTab_Hunting));
        var overview = scene.Manager.TabFor(typeof(ManagerTab_Overview));

        Expect.IsTrue(huntingTab.ListsJob(hunting), "Hunting tab lists the hunting job");
        Expect.IsFalse(huntingTab.ListsJob(power), "Hunting tab lists the power job");
        Expect.IsTrue(overview.ListsJob(hunting), "Overview lists the hunting job");
        Expect.IsTrue(overview.ListsJob(power), "Overview lists the power job");
    }
}
