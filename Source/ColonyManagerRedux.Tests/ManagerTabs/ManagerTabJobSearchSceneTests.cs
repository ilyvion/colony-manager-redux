// ManagerTabJobSearchSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The search above a manager tab's job list, <see cref="ManagerTab.FilterJobsBySearch"/>.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabJobSearchSceneTests
{
    private static TestManagerJobA AddJobTargeting(ManagerScene scene, string target)
    {
        var job = scene.AddJob<TestManagerJobA>();
        job.TargetList.Add(target);
        job.Notify_TargetsChanged();
        return job;
    }

    private static ManagerJob_Livestock AddLivestockJob(ManagerScene scene, PawnKindDef kind)
    {
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = kind;
        return job;
    }

    private static string Describe(IEnumerable<ManagerJob> jobs) =>
        string.Join(" | ", jobs.Select(j => j.Tab.GetMainLabel(j) + " / " + j.Tab.GetSubLabel(j)));

    [Test]
    public static void InactiveSearchKeepsEveryJobInOrder()
    {
        using var scene = new ManagerScene();
        ManagerJob[] jobs = [AddJobTargeting(scene, "alpha"), AddJobTargeting(scene, "beta")];

        var result = ManagerTab.FilterJobsBySearch(jobs, new QuickSearchFilter()).ToList();

        Expect.AreEqual(2, result.Count);
        Expect.IsTrue(ReferenceEquals(jobs[0], result[0]), "First job first");
        Expect.IsTrue(ReferenceEquals(jobs[1], result[1]), "Second job second");
    }

    [Test]
    public static void SearchKeepsOnlyJobsWhoseSubLabelMatches()
    {
        using var scene = new ManagerScene();
        var alpha = AddJobTargeting(scene, "alpha");
        var beta = AddJobTargeting(scene, "beta");
        var filter = new QuickSearchFilter { Text = "ALP" };

        var result = ManagerTab.FilterJobsBySearch([alpha, beta], filter).ToList();

        Expect.AreEqual(1, result.Count, Describe(result));
        Expect.IsTrue(ReferenceEquals(alpha, result[0]), Describe(result));
    }

    [Test]
    public static void SearchKeepsJobsWhoseMainLabelMatches()
    {
        using var scene = new ManagerScene();
        var test = AddJobTargeting(scene, "alpha");
        var power = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        var filter = new QuickSearchFilter { Text = test.Tab.GetMainLabel(test) };

        var result = ManagerTab.FilterJobsBySearch([test, power], filter).ToList();

        Expect.AreEqual(1, result.Count, Describe(result));
        Expect.IsTrue(ReferenceEquals(test, result[0]), Describe(result));
    }

    [Test]
    public static void SearchFindsALivestockJobByItsAnimal()
    {
        using var scene = new ManagerScene();
        var muffalo = AddLivestockJob(scene, PawnKindDefOf.Muffalo);
        var alpaca = AddLivestockJob(scene, DefDatabase<PawnKindDef>.GetNamed("Alpaca"));
        var filter = new QuickSearchFilter { Text = PawnKindDefOf.Muffalo.label };

        var result = ManagerTab.FilterJobsBySearch([muffalo, alpaca], filter).ToList();

        Expect.AreEqual(1, result.Count, Describe(result));
        Expect.IsTrue(ReferenceEquals(muffalo, result[0]), Describe(result));
    }

    [Test]
    public static void SearchMatchingNoJobKeepsNone()
    {
        using var scene = new ManagerScene();
        ManagerJob[] jobs = [AddJobTargeting(scene, "alpha"), AddJobTargeting(scene, "beta")];
        var filter = new QuickSearchFilter { Text = "zzzz" };

        var result = ManagerTab.FilterJobsBySearch(jobs, filter).ToList();

        Expect.IsEmpty(result, "Matching jobs");
    }
}
