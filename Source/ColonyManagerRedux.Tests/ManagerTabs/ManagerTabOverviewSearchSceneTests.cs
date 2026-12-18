// ManagerTabOverviewSearchSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The texts <see cref="ManagerTab_Overview.SearchableTexts"/> gives the Overview's search for
/// real jobs.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabOverviewSearchSceneTests
{
    private static ManagerJob_Livestock AddLivestockJob(ManagerScene scene)
    {
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = PawnKindDefOf.Muffalo;
        return job;
    }

    [Test]
    public static void SearchMatchesTheSubLabelATabShowsForItsJob()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        var subLabel = job.Tab.GetSubLabel(job);

        var texts = ManagerTab_Overview.SearchableTexts(job).ToList();

        Expect.IsTrue(
            texts.Contains(subLabel),
            $"Sub-label '{subLabel}' among [{string.Join(" | ", texts)}]"
        );
    }

    [Test]
    public static void SearchDoesNotMatchTargetsTheTabDoesNotShow()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        var shown = new[] { job.Label, job.Tab.Label, job.Tab.GetSubLabel(job) };

        var texts = ManagerTab_Overview.SearchableTexts(job).ToList();

        Expect.IsTrue(
            texts.All(shown.Contains),
            $"Searched [{string.Join(" | ", texts)}], shown [{string.Join(" | ", shown)}]"
        );
    }

    [Test]
    public static void LivestockSearchMatchesOnlyItsShownTexts()
    {
        using var scene = new ManagerScene();
        var job = AddLivestockJob(scene);
        var subLabel = job.Tab.GetSubLabel(job);
        var shown = new[] { job.Label, job.Tab.Label, subLabel };

        var texts = ManagerTab_Overview.SearchableTexts(job).ToList();

        Expect.IsTrue(texts.Contains(subLabel), $"Sub-label among [{string.Join(" | ", texts)}]");
        Expect.IsTrue(
            texts.All(shown.Contains),
            $"Searched [{string.Join(" | ", texts)}], shown [{string.Join(" | ", shown)}]"
        );
    }

    [Test]
    public static void LivestockJobHasNoTargets()
    {
        using var scene = new ManagerScene();
        var job = AddLivestockJob(scene);

        Expect.IsEmpty(job.Targets.ToList(), "Livestock targets");
    }
}
