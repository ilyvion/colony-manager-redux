// ManagerJobMissingAllowedDefsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading saved Hunting, Foraging, Forestry and Mining jobs that allow animals, plants, minerals
/// or buildings whose defs aren't loaded, such as those of a mod that was removed mid-save.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobMissingAllowedDefsSceneTests
{
    private const string Warning = "no longer allows .* no longer loaded";
    private const string MissingDef = "RemovedMod_Target";

    internal enum AllowedSet
    {
        AnimalsForMeat,
        AnimalsForLeather,
        Plants,
        Trees,
        Minerals,
        Buildings,
    }

    /// <summary>How one job type saves one of its sets of allowed defs.</summary>
    /// <param name="Job">A job that allows <paramref name="Kept"/> and <paramref name="Removed"/>.</param>
    /// <param name="Element">The XML element the set is saved in.</param>
    /// <param name="Kept">An allowed def that stays loaded.</param>
    /// <param name="Removed">An allowed def that is missing when the job is loaded.</param>
    /// <param name="Allowed">Gets the set from a job.</param>
    /// <param name="SpawnTarget">Spawns a thing the job designates as long as it allows Kept.</param>
    private sealed record Case(
        ManagerJob Job,
        string Element,
        Def Kept,
        Def Removed,
        Func<ManagerJob, IEnumerable<Def?>> Allowed,
        Func<Thing> SpawnTarget
    );

    private static IntVec3 Cell(ManagerScene scene) => scene.Cells(1, 1, offsetX: 5).Single();

    private static Plant SpawnGrownPlant(ManagerScene scene, ThingDef def)
    {
        var plant = (Plant)scene.SpawnThing(def, Cell(scene));
        plant.Growth = 1f;
        return plant;
    }

    private static Case HuntingCase(
        ManagerScene scene,
        ManagerJob_Hunting.HuntingTargetResource resource,
        string element
    )
    {
        var (kept, removed) = (PawnKindDefOf.Muffalo, PawnKindDef.Named("Boomalope"));
        var job = scene.AddHuntingJob(kept, resource);
        _ = job.AllowedAnimals.Add(removed);
        return new(
            job,
            element,
            kept,
            removed,
            j => ((ManagerJob_Hunting)j).AllowedAnimals,
            () => scene.SpawnAnimal(kept, Cell(scene))
        );
    }

    private static Case ForagingCase(ManagerScene scene)
    {
        var kept = ThingDef.Named("Plant_Berry");
        var removed = ThingDef.Named("Plant_HealrootWild");
        var job = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");
        job.ShouldCheckReachable = false;
        job.TriggerThreshold.TargetCount = SceneJobs.FarTarget;
        job.AllowedPlants = [kept, removed];
        return new(
            job,
            "allowedPlants",
            kept,
            removed,
            j => ((ManagerJob_Foraging)j).AllowedPlants,
            () => SpawnGrownPlant(scene, kept)
        );
    }

    private static Case ForestryCase(ManagerScene scene)
    {
        var kept = ThingDef.Named("Plant_TreeOak");
        var removed = ThingDef.Named("Plant_TreePoplar");
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        job.Type = ManagerJob_Forestry.ForestryJobType.Logging;
        job.ShouldCheckReachable = false;
        job.TriggerThreshold.TargetCount = SceneJobs.FarTarget;
        job.AllowedTrees = [kept, removed];
        return new(
            job,
            "allowedTrees",
            kept,
            removed,
            j => ((ManagerJob_Forestry)j).AllowedTrees,
            () => SpawnGrownPlant(scene, kept)
        );
    }

    private static Case MineralsCase(ManagerScene scene)
    {
        var removed = ThingDef.Named("MineableGold");
        var job = scene.AddMiningJob();
        job.DeconstructBuildings = false;
        _ = job.AllowedMinerals.Add(removed);
        return new(
            job,
            "allowedMinerals",
            SceneJobs.SteelVein,
            removed,
            j => ((ManagerJob_Mining)j).AllowedMinerals,
            () => scene.SpawnThing(SceneJobs.SteelVein, Cell(scene))
        );
    }

    private static Case BuildingsCase(ManagerScene scene)
    {
        var removed = ThingDefOf.Door;
        var job = scene.AddMiningJob();
        job.DeconstructBuildings = true;
        _ = job.AllowedBuildings.Add(removed);
        return new(
            job,
            "allowedBuildings",
            ThingDefOf.Wall,
            removed,
            j => ((ManagerJob_Mining)j).AllowedBuildings,
            () => scene.SpawnThing(ThingDefOf.Wall, Cell(scene), stuff: ThingDefOf.Steel)
        );
    }

    private static Case CaseFor(ManagerScene scene, AllowedSet set) =>
        set switch
        {
            AllowedSet.AnimalsForMeat => HuntingCase(
                scene,
                ManagerJob_Hunting.HuntingTargetResource.Meat,
                "allowedAnimals"
            ),
            AllowedSet.AnimalsForLeather => HuntingCase(
                scene,
                ManagerJob_Hunting.HuntingTargetResource.Leather,
                "allowedAnimalsLeather"
            ),
            AllowedSet.Plants => ForagingCase(scene),
            AllowedSet.Trees => ForestryCase(scene),
            AllowedSet.Minerals => MineralsCase(scene),
            AllowedSet.Buildings => BuildingsCase(scene),
            _ => throw new ArgumentOutOfRangeException(nameof(set)),
        };

    /// <summary>
    /// Saves the case's job, renames <paramref name="missing"/> to <paramref name="savedAs"/> in
    /// its saved set, and puts the loaded job in the original's place.
    /// </summary>
    private static ManagerJob Reload(
        ManagerScene scene,
        Case @case,
        Def[] missing,
        out List<(string Message, LogType Type)> log,
        string savedAs = MissingDef
    )
    {
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [@case.Job])
            )
        );
        var replaced = 0;
        xml = Regex.Replace(
            xml,
            $"<{@case.Element}>.*?</{@case.Element}>",
            set =>
                missing.Aggregate(
                    set.Value,
                    (text, def) =>
                    {
                        var entry = $"<li>{def.defName}</li>";
                        replaced += text.Contains(entry, StringComparison.Ordinal) ? 1 : 0;
                        return text.Replace(entry, $"<li>{savedAs}</li>", StringComparison.Ordinal);
                    }
                ),
            RegexOptions.Singleline
        );
        Expect.AreEqual(missing.Length, replaced, $"Saved defs replaced in {@case.Element}");

        scene.Manager.JobTracker.Delete(@case.Job);
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        log = LogCapture.Run(() =>
            ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded))
        );
        return scene.Register(loaded.Jobs.Single());
    }

    private static void ExpectOnlyKeptAllowed(Case @case, ManagerJob loaded)
    {
        var allowed = @case.Allowed(loaded).ToList();
        Expect.IsTrue(
            allowed.Count == 1 && allowed[0] == @case.Kept,
            $"{@case.Element}: {string.Join(", ", allowed.Select(d => d?.defName ?? "null"))}"
        );
        Expect.IsTrue(loaded.Targets.Any(), "The job lists its targets");
    }

    [TestCase(AllowedSet.AnimalsForMeat)]
    [TestCase(AllowedSet.AnimalsForLeather)]
    [TestCase(AllowedSet.Plants)]
    [TestCase(AllowedSet.Trees)]
    [TestCase(AllowedSet.Minerals)]
    [TestCase(AllowedSet.Buildings)]
    [WarningsAllowed(Warning)]
    public static void LoadedJobDropsAMissingDefKeepsTheOthersAndWarnsOnce(AllowedSet set)
    {
        using var scene = new ManagerScene();
        var @case = CaseFor(scene, set);

        var loaded = Reload(scene, @case, [@case.Removed], out var log);

        ExpectOnlyKeptAllowed(@case, loaded);
        var problems = log.Where(m => m.Type != LogType.Log).ToList();
        Expect.AreEqual(1, problems.Count, string.Join(" | ", problems.Select(m => m.Message)));
        Expect.AreEqual(LogType.Warning, problems[0].Type);
        Expect.IsTrue(
            problems[0].Message.Contains(MissingDef, StringComparison.Ordinal)
                && problems[0].Message.Contains(loaded.GetUniqueLoadID(), StringComparison.Ordinal),
            problems[0].Message
        );
    }

    // A game that was saved again after its job had loaded a missing def holds a null in its place.
    [TestCase(AllowedSet.AnimalsForMeat)]
    [TestCase(AllowedSet.AnimalsForLeather)]
    [TestCase(AllowedSet.Plants)]
    [TestCase(AllowedSet.Trees)]
    [TestCase(AllowedSet.Minerals)]
    [TestCase(AllowedSet.Buildings)]
    public static void LoadedJobDropsASavedNullAndKeepsTheOthers(AllowedSet set)
    {
        using var scene = new ManagerScene();
        var @case = CaseFor(scene, set);

        var loaded = Reload(scene, @case, [@case.Removed], out _, savedAs: "null");

        ExpectOnlyKeptAllowed(@case, loaded);
    }

    [TestCase(AllowedSet.AnimalsForMeat, false)]
    [TestCase(AllowedSet.AnimalsForMeat, true)]
    [TestCase(AllowedSet.AnimalsForLeather, false)]
    [TestCase(AllowedSet.AnimalsForLeather, true)]
    [TestCase(AllowedSet.Plants, false)]
    [TestCase(AllowedSet.Plants, true)]
    [TestCase(AllowedSet.Trees, false)]
    [TestCase(AllowedSet.Trees, true)]
    [TestCase(AllowedSet.Minerals, false)]
    [TestCase(AllowedSet.Minerals, true)]
    [TestCase(AllowedSet.Buildings, false)]
    [TestCase(AllowedSet.Buildings, true)]
    [WarningsAllowed(Warning)]
    public static void LoadedJobDesignatesOnlyWhatItStillAllows(AllowedSet set, bool allMissing)
    {
        using var scene = new ManagerScene();
        var @case = CaseFor(scene, set);
        Def[] missing = allMissing ? [@case.Kept, @case.Removed] : [@case.Removed];
        var loaded = Reload(scene, @case, missing, out _);
        var target = @case.SpawnTarget();

        scene.RunJob(loaded);

        Expect.IsNull(loaded.CausedException, $"{loaded.CausedException}");
        var designations = scene.Map.designationManager;
        Expect.AreEqual(
            !allMissing,
            designations.AllDesignationsOn(target).Any()
                || designations.AllDesignationsAt(target.Position).Any(),
            $"{target} is designated"
        );
    }

    [Test]
    [WarningsAllowed(Warning)]
    public static IEnumerator TabsOfLoadedJobsWithMissingDefsDraw()
    {
        foreach (var set in Enum.GetValues<AllowedSet>())
        {
            using var scene = new ManagerScene();
            var @case = CaseFor(scene, set);
            var loaded = Reload(scene, @case, [@case.Removed], out _);

            foreach (
                var tab in new[]
                {
                    loaded.Tab,
                    scene.Manager.Tabs.OfType<ManagerTab_Overview>().Single(),
                }
            )
            {
                yield return UiSmoke.DrawManagerTab(
                    scene,
                    tab,
                    loaded,
                    $"the {tab.Label} tab ({set})"
                );
            }
        }
    }
}
