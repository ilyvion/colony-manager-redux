// ManagerJobLivestockAnimalGeneticsDefaultSettingsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.AnimalGenetics.Core;
using ColonyManagerRedux.Managers;
using ColonyManagerRedux.Tests;
using DevTools.Testing;
using ScribeRoundTrip = ColonyManagerRedux.Tests.ScribeRoundTrip;

namespace ColonyManagerRedux.AnimalGenetics.Tests;

/// <summary>
/// The Animal Genetics defaults in the Livestock Job Defaults tab, and the new Livestock jobs that
/// start from them.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobLivestockAnimalGeneticsDefaultSettingsSceneTests
{
    private const string LivestockDefName = "CM_LivestockManager";

    private static List<StatDef> AffectedStats => ManagerJob_Livestock_AnimalGenetics.AffectedStats;

    private static ManagerJob_Livestock_AnimalGeneticsDefaultSettings Defaults() =>
        ManagerScene
            .DefaultSettings<ManagerDefaultSettings>(LivestockDefName)
            .CompDefaultSettings.OfType<ManagerJob_Livestock_AnimalGeneticsDefaultSettings>()
            .Single();

    private static ManagerJob_Livestock_AnimalGenetics GeneticsComp(ManagerJob job)
    {
        var comp = job.CompOfType<ManagerJob_Livestock_AnimalGenetics>();
        Expect.IsNotNull(comp, "The livestock job has no Animal Genetics comp");
        return comp!;
    }

    // The first gene weighted 0.5, the rest sharing the other half.
    private static Dictionary<StatDef, float> SkewedWeights()
    {
        var rest = 0.5f / (AffectedStats.Count - 1);
        return AffectedStats.ToDictionary(s => s, s => s == AffectedStats[0] ? 0.5f : rest);
    }

    private static void ExpectWeights(
        Dictionary<StatDef, float> expected,
        IReadOnlyDictionary<StatDef, float> actual
    )
    {
        Expect.AreEqual(expected.Count, actual.Count);
        foreach (var (stat, weight) in expected)
        {
            Expect.IsTrue(actual.ContainsKey(stat), $"No weight for {stat.defName}");
            Expect.AreApproximatelyEqual(weight, actual[stat], stat.defName);
        }
    }

    private static void ExpectEqualWeights(IReadOnlyDictionary<StatDef, float> actual) =>
        ExpectWeights(
            ManagerJob_Livestock_AnimalGenetics.InitialGeneWeights(AffectedStats),
            actual
        );

    [Test]
    public static void LivestockDefaultsStartWithTheOverridesOffAndEqualWeights()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults();

        Expect.IsFalse(defaults.UseForTaming);
        Expect.IsFalse(defaults.UseForCulling);
        ExpectEqualWeights(defaults.GeneWeights);
    }

    [Test]
    public static void NewJobStartsWithTheDefaults()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults();
        defaults.UseForTaming = true;
        defaults.UseForCulling = true;
        defaults.GeneWeights = SkewedWeights();

        var comp = GeneticsComp(scene.AddJob<ManagerJob_Livestock>(LivestockDefName));

        Expect.IsTrue(comp.UseForTaming);
        Expect.IsTrue(comp.UseForCulling);
        ExpectWeights(SkewedWeights(), comp.GeneWeights);
    }

    [Test]
    public static void NewJobTakesEachOverrideFromItsOwnDefault()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults();
        defaults.UseForTaming = false;
        defaults.UseForCulling = true;

        var comp = GeneticsComp(scene.AddJob<ManagerJob_Livestock>(LivestockDefName));

        Expect.IsFalse(comp.UseForTaming);
        Expect.IsTrue(comp.UseForCulling);
    }

    [Test]
    public static void NewJobGetsItsOwnCopyOfTheDefaultWeights()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults();
        defaults.GeneWeights = SkewedWeights();

        var comp = GeneticsComp(scene.AddJob<ManagerJob_Livestock>(LivestockDefName));
        defaults.GeneWeights[AffectedStats[0]] = 0.9f;

        Expect.AreApproximatelyEqual(0.5f, comp.GeneWeights[AffectedStats[0]]);
    }

    [Test]
    public static void NewJobGetsAWeightForEveryGeneWhenTheDefaultsLackOne()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults();
        var saved = AffectedStats.Skip(1).ToList();
        defaults.GeneWeights = saved.ToDictionary(s => s, _ => 1f / saved.Count);

        var comp = GeneticsComp(scene.AddJob<ManagerJob_Livestock>(LivestockDefName));

        Expect.AreEqual(AffectedStats.Count, comp.GeneWeights.Count);
        foreach (var stat in AffectedStats)
        {
            Expect.IsTrue(comp.GeneWeights.ContainsKey(stat), $"No weight for {stat.defName}");
        }
        Expect.AreApproximatelyEqual(1f, comp.GeneWeights.Values.Sum());
    }

    [Test]
    public static void LoadedJobKeepsItsOwnSettingsInsteadOfTheDefaults()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>(LivestockDefName);
        job.TriggerPawnKind.pawnKind = PawnKindDefOf.Muffalo;
        var defaults = Defaults();
        defaults.UseForTaming = true;
        defaults.UseForCulling = true;
        defaults.GeneWeights = SkewedWeights();

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job]).Single();

        var comp = GeneticsComp(loaded);
        Expect.IsFalse(comp.UseForTaming);
        Expect.IsFalse(comp.UseForCulling);
        ExpectEqualWeights(comp.GeneWeights);
    }

    private static ManagerJob_Livestock_AnimalGeneticsDefaultSettings RoundTripDefaults()
    {
        var settings = ManagerScene.DefaultSettings<ManagerDefaultSettings>(LivestockDefName);
        var harness = new ScribeRoundTrip.DeepHarness<ManagerDefaultSettings>();
        ScribeRoundTrip.Run(
            new ScribeRoundTrip.DeepHarness<ManagerDefaultSettings> { Value = settings },
            harness
        );
        return harness
            .Value!.CompDefaultSettings.OfType<ManagerJob_Livestock_AnimalGeneticsDefaultSettings>()
            .Single();
    }

    [Test]
    public static void DefaultsSurviveASaveRoundTrip()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults();
        defaults.UseForTaming = true;
        defaults.UseForCulling = true;
        defaults.GeneWeights = SkewedWeights();

        var loaded = RoundTripDefaults();

        Expect.ReferencesAreEqual(defaults.Props, loaded.Props);
        Expect.IsTrue(loaded.UseForTaming);
        Expect.IsTrue(loaded.UseForCulling);
        ExpectWeights(SkewedWeights(), loaded.GeneWeights);
    }

    [Test]
    public static void SavedDefaultsWithAStatThatIsNoLongerAGeneLoadWithOnlyTheGenes()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults();
        var stale = DefDatabase<StatDef>.AllDefs.First(s => !AffectedStats.Contains(s));
        var weight = 1f / (AffectedStats.Count + 1);
        defaults.GeneWeights = AffectedStats.Append(stale).ToDictionary(s => s, _ => weight);

        var loaded = RoundTripDefaults();

        Expect.IsFalse(loaded.GeneWeights.ContainsKey(stale));
        ExpectEqualWeights(loaded.GeneWeights);
    }

    [Test]
    public static void SavedDefaultsWithAGeneThatIsNotLoadedKeepTheOthers()
    {
        using var scene = new ManagerScene();
        var defaults = Defaults();
        var missing = new StatDef { defName = RemovedMod.DefName };
        var weight = 1f / (AffectedStats.Count + 1);
        defaults.GeneWeights = AffectedStats.Append(missing).ToDictionary(s => s, _ => weight);

        var loaded = defaults;
        RemovedMod.ExpectNoProblems(() => loaded = RoundTripDefaults());

        ExpectEqualWeights(loaded.GeneWeights);
    }
}
