// ManagerJobLivestockAnimalGeneticsScribeTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.AnimalGenetics.Core;
using DevTools.Testing;
using RemovedMod = ColonyManagerRedux.Tests.RemovedMod;

namespace ColonyManagerRedux.AnimalGenetics.Tests;

/// <summary>
/// Loading the gene weights of <see cref="ManagerJob_Livestock_AnimalGenetics"/> from saves that
/// lack some or all of them.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ManagerJobLivestockAnimalGeneticsScribeTests
{
    private sealed class CompHarness(ManagerJobComp comp) : IExposable
    {
        public void ExposeData() => comp.PostExposeData();
    }

    private static ManagerJob_Livestock_AnimalGenetics Load(string valuesNode)
    {
        var comp = new ManagerJob_Livestock_AnimalGenetics();
        ScribeRoundTrip.Load(
            $"<?xml version=\"1.0\" encoding=\"utf-8\"?><root>{valuesNode}</root>",
            new CompHarness(comp)
        );
        return comp;
    }

    private static string ValuesNode(IEnumerable<(StatDef Stat, float Weight)> weights)
    {
        var list = weights.ToList();
        var keys = string.Concat(list.Select(w => $"<li>{w.Stat.defName}</li>"));
        var values = string.Concat(
            list.Select(w => $"<li>{w.Weight.ToString(CultureInfo.InvariantCulture)}</li>")
        );
        return $"<valuesAnimalGenetics><keys>{keys}</keys><values>{values}</values></valuesAnimalGenetics>";
    }

    private static List<StatDef> AffectedStats => ManagerJob_Livestock_AnimalGenetics.AffectedStats;

    private static void ExpectEveryAffectedStatWeightedAndSummingToOne(
        IReadOnlyDictionary<StatDef, float>? weights
    )
    {
        Expect.IsNotNull(weights, "Gene weights are null after loading");
        Expect.AreEqual(AffectedStats.Count, weights!.Count);
        foreach (var stat in AffectedStats)
        {
            Expect.IsTrue(weights.ContainsKey(stat), $"No weight for {stat.defName}");
        }
        Expect.AreApproximatelyEqual(1f, weights.Values.Sum());
    }

    [Test]
    public static void SaveWithoutGeneWeightsLoadsEqualWeights()
    {
        var comp = Load("");

        ExpectEveryAffectedStatWeightedAndSummingToOne(comp.GeneWeights);
        foreach (var stat in AffectedStats)
        {
            Expect.AreApproximatelyEqual(1f / AffectedStats.Count, comp.GeneWeights[stat]);
        }
    }

    [Test]
    public static void SaveMissingAGeneLoadsAWeightForIt()
    {
        var saved = AffectedStats.Skip(1).ToList();

        var comp = Load(ValuesNode(saved.Select(s => (s, 1f / saved.Count))));

        ExpectEveryAffectedStatWeightedAndSummingToOne(comp.GeneWeights);
    }

    [Test]
    public static void SaveWithAStatThatIsNoLongerAGeneDropsIt()
    {
        var stale = DefDatabase<StatDef>.AllDefs.First(s => !AffectedStats.Contains(s));
        var weight = 1f / (AffectedStats.Count + 1);

        var comp = Load(ValuesNode(AffectedStats.Select(s => (s, weight)).Append((stale, weight))));

        Expect.IsFalse(comp.GeneWeights.ContainsKey(stale));
        ExpectEveryAffectedStatWeightedAndSummingToOne(comp.GeneWeights);
    }

    [TestCase("RemovedMod_Gene")]
    [TestCase("null")]
    public static void SaveWithAGeneThatIsNotLoadedKeepsTheProportionsOfTheOthers(string missing)
    {
        var first = AffectedStats[0];
        var rest = 0.5f / (AffectedStats.Count - 1);
        var saved = ValuesNode(AffectedStats.Select(s => (s, s == first ? 0.4f : rest)));
        saved = saved
            .Replace("</keys>", $"<li>{missing}</li></keys>", StringComparison.Ordinal)
            .Replace("</values>", "<li>0.1</li></values>", StringComparison.Ordinal);

        ManagerJob_Livestock_AnimalGenetics? comp = null;
        RemovedMod.ExpectNoProblems(() => comp = Load(saved));

        ExpectEveryAffectedStatWeightedAndSummingToOne(comp!.GeneWeights);
        Expect.AreApproximatelyEqual(0.4f / 0.9f, comp.GeneWeights[first]);
        RemovedMod.ExpectNoProblems(() =>
            ScribeRoundTrip.Load(ScribeRoundTrip.Save(new CompHarness(comp)), new CompHarness(comp))
        );
    }

    [Test]
    public static void CompleteSaveKeepsItsWeights()
    {
        var first = AffectedStats[0];
        var rest = (1f - 0.5f) / (AffectedStats.Count - 1);

        var comp = Load(ValuesNode(AffectedStats.Select(s => (s, s == first ? 0.5f : rest))));

        Expect.AreApproximatelyEqual(0.5f, comp.GeneWeights[first]);
        foreach (var stat in AffectedStats.Skip(1))
        {
            Expect.AreApproximatelyEqual(rest, comp.GeneWeights[stat]);
        }
    }
}
