// ForestryWorkDataSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using ForestryWorkData = ColonyManagerRedux.Managers.ManagerJob_Forestry.ForestryWorkData;
using ForestryWorkKind = ColonyManagerRedux.Managers.ManagerJob_Forestry.ForestryWorkKind;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving and loading a Forestry plan, and executing it again from the top, as happens after loading
/// a save made in the middle of it.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ForestryWorkDataSceneTests
{
    private static readonly ThingDef Oak = DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");
    private static readonly ThingDef Poplar = DefDatabase<ThingDef>.GetNamed("Plant_TreePoplar");

    private static ManagerJob_Forestry NewForestry(ManagerScene scene)
    {
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        job.ShouldCheckReachable = false;
        job.AllowedTrees.Clear();
        _ = job.AllowedTrees.Add(Oak);
        return job;
    }

    private static Plant Tree(ManagerScene scene, int slot, ThingDef? def = null)
    {
        var cell = scene.Cells(1, 1, -60 + (slot * 3), -40).First();
        var plant = (Plant)scene.SpawnThing(def ?? Oak, cell);
        plant.Growth = 1f;
        return plant;
    }

    private static Designation Designate(ManagerJob_Forestry job, Plant tree)
    {
        var designation = new Designation(tree, DesignationDefOf.HarvestPlant);
        job.AddDesignation(designation);
        return designation;
    }

    private static bool IsDesignated(ManagerScene scene, Plant tree, DesignationDef def) =>
        scene.Map.designationManager.DesignationOn(tree, def) != null;

    private static void Execute(
        ManagerJob_Forestry job,
        ManagerLog log,
        ForestryWorkData data,
        Boxed<bool> workDone
    ) => ManagerScene.RunToCompletion(job.ExecuteJobDataCoroutine(log, data, workDone));

    // Saving and loading

    private static ForestryWorkData RoundTrip(
        ManagerScene scene,
        ForestryWorkData data,
        params ILoadReferenceable[] references
    )
    {
        var loaded = new ScribeRoundTrip.DeepHarness<ForestryWorkData>();
        ScribeRoundTrip.Run(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.DeepHarness<ForestryWorkData> { Value = data },
                [scene.Map, .. references]
            ),
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, [scene.Map, .. references])
        );
        return loaded.Value ?? throw new InvalidOperationException("The work data didn't load.");
    }

    [Test]
    public static void ThePlanSurvivesSavingAndLoading()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var trees = Enumerable.Range(0, 5).Select(i => Tree(scene, i)).ToArray();
        var area = scene.AddArea("CMRTest-clear", [trees[4].Position]);
        var data = new ForestryWorkData
        {
            Kind = ForestryWorkKind.ReduceDesignations,
            HasLoggedTargetsAlreadySatisfied = true,
            AreaDesignationsToRemove = [Designate(job, trees[0])],
            DisallowedDesignationsToRemove = [Designate(job, trees[1])],
            DesignationsToRemove = [(Designate(job, trees[2]), 11, 22)],
            DesignationsToAdd = [(trees[3], 33, 44), (trees[4], 55, 66)],
            ClearAreaDesignationsToAdd = [(trees[4], area)],
        };

        var loaded = RoundTrip(scene, data, [.. trees, area]);

        Expect.AreEqual(data.Kind, loaded.Kind);
        Expect.IsTrue(loaded.HasLoggedTargetsAlreadySatisfied);
        // These hold the game's own designations, which is what the job's own list holds too.
        Expect.That(
            () => data.AreaDesignationsToRemove.SequenceEqual(loaded.AreaDesignationsToRemove),
            "The designations outside the area"
        );
        Expect.That(
            () =>
                data.DisallowedDesignationsToRemove.SequenceEqual(
                    loaded.DisallowedDesignationsToRemove
                ),
            "The disallowed designations"
        );
        Expect.That(
            () => data.DesignationsToRemove.SequenceEqual(loaded.DesignationsToRemove),
            "The designations to remove"
        );
        Expect.That(
            () => data.DesignationsToAdd.SequenceEqual(loaded.DesignationsToAdd),
            "The designations to add"
        );
        Expect.That(
            () => data.ClearAreaDesignationsToAdd.SequenceEqual(loaded.ClearAreaDesignationsToAdd),
            "The plants to clear"
        );
        Expect.AreEqual(1, data.DesignationsToRemove.Count, "Saving leaves the plan as it is");
    }

    [Test]
    public static void WhatIsGoneWhenSavingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var gone = Tree(scene, 0);
        var kept = Tree(scene, 1);
        var undesignated = Designate(job, Tree(scene, 2));
        undesignated.Delete();
        var goneArea = new Area_Allowed(scene.Map.areaManager, "CMRTest-gone");
        gone.Destroy();

        var loaded = RoundTrip(
            scene,
            new ForestryWorkData
            {
                AreaDesignationsToRemove = [undesignated],
                DisallowedDesignationsToRemove = [undesignated],
                DesignationsToRemove = [(undesignated, 1, 2)],
                DesignationsToAdd = [(gone, 1, 2), (kept, 3, 4)],
                ClearAreaDesignationsToAdd = [(kept, goneArea)],
            },
            kept
        );

        Expect.IsEmpty(loaded.AreaDesignationsToRemove);
        Expect.IsEmpty(loaded.DisallowedDesignationsToRemove);
        Expect.IsEmpty(loaded.DesignationsToRemove);
        Expect.AreEqual((kept, 3, 4), loaded.DesignationsToAdd.Single());
        Expect.IsEmpty(loaded.ClearAreaDesignationsToAdd);
    }

    [Test]
    [WarningsAllowed("Could not resolve reference")]
    [ErrorsAllowed("Could not resolve reference")]
    public static void WhatIsMissingAfterLoadingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var (missing, kept) = (Tree(scene, 0), Tree(scene, 1));
        var area = scene.AddArea("CMRTest-clear", [missing.Position]);
        var saved = new ScribeRoundTrip.DeepHarness<ForestryWorkData>
        {
            Value = new()
            {
                DesignationsToRemove = [(Designate(job, missing), 1, 2)],
                DesignationsToAdd = [(missing, 1, 2), (kept, 3, 4)],
                ClearAreaDesignationsToAdd = [(missing, area), (kept, area)],
            },
        };
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(scene.Manager, saved, scene.Map, missing, kept, area)
        );

        var loaded = new ScribeRoundTrip.DeepHarness<ForestryWorkData>();
        ScribeRoundTrip.Load(
            xml,
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, scene.Map, kept)
        );

        Expect.IsEmpty(loaded.Value!.DesignationsToRemove);
        Expect.AreEqual((kept, 3, 4), loaded.Value.DesignationsToAdd.Single());
        Expect.IsEmpty(loaded.Value.ClearAreaDesignationsToAdd, "The area is missing.");
    }

    // Executing twice. Removing a designation that is already gone logs a warning, which fails the
    // test.

    private static void ExpectSecondExecuteDoesNothing(
        ManagerScene scene,
        ManagerJob_Forestry job,
        ForestryWorkData data,
        int expectedDetails
    )
    {
        var log = ManagerScene.NewLog(job);
        var workDone = new Boxed<bool>(false);
        Execute(job, log, data, workDone);
        Expect.AreEqual(expectedDetails, log.Details.Count(), "Details after the first time");
        var workDoneBefore = workDone.Value;
        var designationsBefore = scene.Map.designationManager.AllDesignations.ToHashSet();
        var jobDesignationsBefore = job.Designations;

        Execute(job, log, data, workDone);

        Expect.AreEqual(expectedDetails, log.Details.Count(), "Details after the second time");
        Expect.AreEqual(workDoneBefore, workDone.Value);
        Expect.That(
            () => designationsBefore.SetEquals(scene.Map.designationManager.AllDesignations),
            "The game's designations are the same after the second time"
        );
        Expect.That(
            () => jobDesignationsBefore.SequenceEqual(job.Designations),
            "The job's designations are the same after the second time"
        );
    }

    [Test]
    public static void AddingDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var trees = new[] { Tree(scene, 0), Tree(scene, 1) };

        ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new ForestryWorkData
            {
                Kind = ForestryWorkKind.AddDesignations,
                DesignationsToAdd = [(trees[0], 10, 10), (trees[1], 10, 20)],
            },
            expectedDetails: 2
        );
        Expect.All(trees, t => IsDesignated(scene, t, DesignationDefOf.HarvestPlant));
    }

    [Test]
    public static void ReducingDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var tree = Tree(scene, 0);
        var designation = Designate(job, tree);

        ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new ForestryWorkData
            {
                Kind = ForestryWorkKind.ReduceDesignations,
                DesignationsToRemove = [(designation, 10, 10)],
            },
            expectedDetails: 1
        );
        Expect.IsFalse(IsDesignated(scene, tree, DesignationDefOf.HarvestPlant));
    }

    [Test]
    public static void AlreadySatisfiedTargetsAreLoggedOnce()
    {
        using var scene = new ManagerScene();

        ExpectSecondExecuteDoesNothing(
            scene,
            NewForestry(scene),
            new ForestryWorkData { Kind = ForestryWorkKind.ReduceDesignations },
            expectedDetails: 1
        );
    }

    [Test]
    public static void CleaningUpDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        job.LoggingArea = scene.AddArea("CMRTest-logging", [scene.Map.Center]);
        var outside = Tree(scene, 0);
        var disallowed = Tree(scene, 1, Poplar);
        job.LoggingArea[disallowed.Position] = true;

        ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new ForestryWorkData
            {
                Kind = ForestryWorkKind.AddDesignations,
                AreaDesignationsToRemove = [Designate(job, outside)],
                DisallowedDesignationsToRemove = [Designate(job, disallowed)],
            },
            expectedDetails: 2
        );
        Expect.IsEmpty(job.Designations);
        Expect.IsFalse(IsDesignated(scene, outside, DesignationDefOf.HarvestPlant));
        Expect.IsFalse(IsDesignated(scene, disallowed, DesignationDefOf.HarvestPlant));
    }

    [Test]
    public static void CleaningUpACompletedJobAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        _ = Designate(job, Tree(scene, 0));

        ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new ForestryWorkData { Kind = ForestryWorkKind.CleanUp },
            expectedDetails: 1
        );
        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void ClearingAreasAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var tree = Tree(scene, 0);
        var area = scene.AddArea("CMRTest-clear", [tree.Position]);

        ExpectSecondExecuteDoesNothing(
            scene,
            NewForestry(scene),
            new ForestryWorkData
            {
                Kind = ForestryWorkKind.ClearArea,
                ClearAreaDesignationsToAdd = [(tree, area)],
            },
            expectedDetails: 1
        );
        Expect.IsTrue(IsDesignated(scene, tree, DesignationDefOf.CutPlant));
    }

    [Test]
    public static void ClearingAreasSkipsAPlantDespawnedSincePlanning()
    {
        using var scene = new ManagerScene();
        var job = NewForestry(scene);
        var tree = Tree(scene, 0);
        var area = scene.AddArea("CMRTest-clear", [tree.Position]);
        var log = ManagerScene.NewLog(job);
        tree.DeSpawn();

        Execute(
            job,
            log,
            new ForestryWorkData
            {
                Kind = ForestryWorkKind.ClearArea,
                ClearAreaDesignationsToAdd = [(tree, area)],
            },
            new Boxed<bool>(false)
        );

        Expect.IsFalse(IsDesignated(scene, tree, DesignationDefOf.CutPlant));
        Expect.IsEmpty(log.Details);
        tree.Destroy();
    }
}
