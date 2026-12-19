// ManagerJobLivestockAnimalGeneticsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ColonyManagerRedux.AnimalGenetics.Core;
using ColonyManagerRedux.Managers;
using ColonyManagerRedux.Tests;
using DevTools.Testing;
using ScribeRoundTrip = ColonyManagerRedux.Tests.ScribeRoundTrip;

namespace ColonyManagerRedux.AnimalGenetics.Tests;

/// <summary>
/// <see cref="ManagerJob_Livestock_AnimalGenetics"/> on real livestock jobs: attached through the
/// <c>CM_LivestockManager</c> def, in charge of the job's taming and culling order, and restored
/// from a save without gene weights.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobLivestockAnimalGeneticsSceneTests
{
    private static ManagerJob_Livestock_AnimalGenetics GeneticsComp(ManagerJob_Livestock job)
    {
        var comp = job.CompOfType<ManagerJob_Livestock_AnimalGenetics>();
        Expect.IsNotNull(comp, "The livestock job has no Animal Genetics comp");
        return comp!;
    }

    private static void ExpectCompSortsTheJob(ManagerJob_Livestock job)
    {
        var comp = GeneticsComp(job);

        Expect.ReferencesAreEqual(
            comp,
            job.TamingPawnSortScore.Target,
            "The job's taming score isn't the comp's"
        );
        Expect.ReferencesAreEqual(
            comp,
            job.CullingPawnSorter.Target,
            "The job's culling sorter isn't the comp's"
        );
        Expect.ReferencesAreEqual(
            job,
            comp.OriginalTamingPawnSortScore.Target,
            "The comp's fallback taming score isn't the job's own"
        );
        Expect.ReferencesAreEqual(
            job,
            comp.OriginalCullingPawnSorter.Target,
            "The comp's fallback culling sorter isn't the job's own"
        );
    }

    private static void ExpectEqualWeightForEveryGene(ManagerJob_Livestock job)
    {
        var weights = GeneticsComp(job).GeneWeights;
        var genes = ManagerJob_Livestock_AnimalGenetics.AffectedStats;

        Expect.IsNotNull(weights, "Gene weights are null");
        Expect.AreEqual(genes.Count, weights.Count);
        foreach (var gene in genes)
        {
            Expect.IsTrue(weights.ContainsKey(gene), $"No weight for {gene.defName}");
            Expect.AreApproximatelyEqual(1f / genes.Count, weights[gene]);
        }
    }

    [Test]
    public static void NewLivestockJobGetsTheComp()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");

        _ = GeneticsComp(job);
    }

    [Test]
    public static void TheCompTakesOverTamingAndCullingOrder()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");

        ExpectCompSortsTheJob(job);
    }

    [Test]
    public static void NewLivestockJobWeighsEveryGeneEqually()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");

        ExpectEqualWeightForEveryGene(job);
    }

    [Test]
    public static void JobSavedWithoutGeneWeightsLoadsWithTheCompInChargeAndEqualWeights()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = PawnKindDefOf.Muffalo;
        var manager = scene.Manager;

        var saved = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                manager,
                new ScribeRoundTrip.JobListHarness(manager, [job])
            )
        );
        var withoutWeights = Regex.Replace(
            saved,
            "<valuesAnimalGenetics>.*?</valuesAnimalGenetics>",
            "",
            RegexOptions.Singleline
        );
        Expect.AreNotEqual(saved, withoutWeights, "The saved job has no gene weights to remove");

        var loaded = new ScribeRoundTrip.JobListHarness(manager);
        ScribeRoundTrip.Load(withoutWeights, new ScribeRoundTrip.ManagerHarness(manager, loaded));

        var loadedJob = (ManagerJob_Livestock)loaded.Jobs.Single();
        ExpectCompSortsTheJob(loadedJob);
        ExpectEqualWeightForEveryGene(loadedJob);
    }
}
