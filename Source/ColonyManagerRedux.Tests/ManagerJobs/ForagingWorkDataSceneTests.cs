// ForagingWorkDataSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using ForagingWorkData = ColonyManagerRedux.Managers.ManagerJob_Foraging.ForagingWorkData;
using ForagingWorkKind = ColonyManagerRedux.Managers.ManagerJob_Foraging.ForagingWorkKind;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving and loading a Foraging plan, and executing it again from the top, as happens after loading
/// a save made in the middle of it.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ForagingWorkDataSceneTests
{
    private static readonly ThingDef Bush = DefDatabase<ThingDef>.GetNamed("Plant_Berry");
    private static readonly ThingDef Healroot = DefDatabase<ThingDef>.GetNamed(
        "Plant_HealrootWild"
    );

    private static ManagerJob_Foraging NewForaging(ManagerScene scene)
    {
        var job = scene.AddJob<ManagerJob_Foraging>("CM_ForagingManager");
        job.ShouldCheckReachable = false;
        job.AllowedPlants.Clear();
        _ = job.AllowedPlants.Add(Bush);
        return job;
    }

    private static Plant Grown(ManagerScene scene, int slot, ThingDef? def = null)
    {
        var cell = scene.Cells(1, 1, -60 + (slot * 3), -40).First();
        var plant = (Plant)scene.SpawnThing(def ?? Bush, cell);
        plant.Growth = 1f;
        return plant;
    }

    // Leaves the plant as a colonist harvesting it does.
    private static void Harvest(ManagerScene scene, Plant plant)
    {
        Expect.IsFalse(plant.def.plant.HarvestDestroys, "The plant regrows.");
        plant.Growth = plant.def.plant.harvestAfterGrowth;
        scene.Map.designationManager.RemoveAllDesignationsOn(plant);
    }

    private static Designation Designate(ManagerJob_Foraging job, Plant plant)
    {
        var designation = new Designation(plant, DesignationDefOf.HarvestPlant);
        job.AddDesignation(designation);
        return designation;
    }

    private static bool IsDesignated(ManagerScene scene, Plant plant) =>
        scene.Map.designationManager.DesignationOn(plant, DesignationDefOf.HarvestPlant) != null;

    // Saving and loading

    [Test]
    public static void ThePlanSurvivesSavingAndLoading()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var plants = Enumerable.Range(0, 5).Select(i => Grown(scene, i)).ToArray();
        var data = new ForagingWorkData
        {
            Kind = ForagingWorkKind.ReduceDesignations,
            HasLoggedTargetsAlreadySatisfied = true,
            AreaDesignationsToRemove = [Designate(job, plants[0])],
            DisallowedDesignationsToRemove = [Designate(job, plants[1])],
            DesignationsToRemove = [(Designate(job, plants[2]), 11, 22)],
            DesignationsToAdd = [(plants[3], 33, 44), (plants[4], 55, 66)],
        };

        var loaded = WorkDataChecks.RoundTrip(scene, data, [.. plants]);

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
        Expect.AreEqual(1, data.DesignationsToRemove.Count, "Saving leaves the plan as it is");
    }

    [Test]
    public static void WhatIsGoneWhenSavingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var (gone, kept) = (Grown(scene, 0), Grown(scene, 1));
        var undesignated = Designate(job, Grown(scene, 2));
        undesignated.Delete();
        gone.Destroy();

        var loaded = WorkDataChecks.RoundTrip(
            scene,
            new ForagingWorkData
            {
                AreaDesignationsToRemove = [undesignated],
                DisallowedDesignationsToRemove = [undesignated],
                DesignationsToRemove = [(undesignated, 1, 2)],
                DesignationsToAdd = [(gone, 1, 2), (kept, 3, 4)],
            },
            kept
        );

        Expect.IsEmpty(loaded.AreaDesignationsToRemove);
        Expect.IsEmpty(loaded.DisallowedDesignationsToRemove);
        Expect.IsEmpty(loaded.DesignationsToRemove);
        Expect.AreEqual((kept, 3, 4), loaded.DesignationsToAdd.Single());
    }

    [Test]
    [WarningsAllowed("Could not resolve reference")]
    [ErrorsAllowed("Could not resolve reference")]
    public static void WhatIsMissingAfterLoadingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var (missing, kept) = (Grown(scene, 0), Grown(scene, 1));
        var saved = new ScribeRoundTrip.DeepHarness<ForagingWorkData>
        {
            Value = new()
            {
                DesignationsToRemove = [(Designate(job, missing), 1, 2)],
                DesignationsToAdd = [(missing, 1, 2), (kept, 3, 4)],
            },
        };
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(scene.Manager, saved, scene.Map, missing, kept)
        );

        var loaded = new ScribeRoundTrip.DeepHarness<ForagingWorkData>();
        ScribeRoundTrip.Load(
            xml,
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, scene.Map, kept)
        );

        Expect.IsEmpty(loaded.Value!.DesignationsToRemove);
        Expect.AreEqual((kept, 3, 4), loaded.Value.DesignationsToAdd.Single());
    }

    // Executing twice

    [Test]
    public static void AddingDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var plants = new[] { Grown(scene, 0), Grown(scene, 1) };

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            NewForaging(scene),
            new ForagingWorkData
            {
                Kind = ForagingWorkKind.AddDesignations,
                DesignationsToAdd = [(plants[0], 10, 10), (plants[1], 10, 20)],
            },
            expectedDetails: 2
        );
        Expect.All(plants, p => IsDesignated(scene, p));
    }

    [Test]
    public static void APlantHarvestedSinceItWasDesignatedIsNotDesignatedAgain()
    {
        using var scene = new ManagerScene();
        var plant = Grown(scene, 0);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            NewForaging(scene),
            new ForagingWorkData
            {
                Kind = ForagingWorkKind.AddDesignations,
                DesignationsToAdd = [(plant, 10, 10)],
            },
            expectedDetails: 1,
            inBetween: () => Harvest(scene, plant)
        );
        Expect.IsFalse(IsDesignated(scene, plant));
    }

    [Test]
    public static void OnlyPlantsThatAreStillReadyAreDesignated()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var (partlyGrown, harvested) = (Grown(scene, 0), Grown(scene, 1));
        partlyGrown.Growth = 0.9f;
        Expect.IsTrue(partlyGrown.YieldNow() > 1, "The partly grown plant yields something.");
        Harvest(scene, harvested);
        var data = new ForagingWorkData
        {
            Kind = ForagingWorkKind.AddDesignations,
            DesignationsToAdd = [(partlyGrown, 10, 10), (harvested, 10, 20)],
        };

        job.ForceFullyMature = true;
        WorkDataChecks.Execute(job, ManagerScene.NewLog(job), data, new Boxed<bool>(false));
        Expect.IsEmpty(job.Designations, "The job only wants fully mature plants.");

        job.ForceFullyMature = false;
        WorkDataChecks.Execute(job, ManagerScene.NewLog(job), data, new Boxed<bool>(false));
        Expect.IsTrue(IsDesignated(scene, partlyGrown));
        Expect.IsFalse(IsDesignated(scene, harvested));
    }

    [Test]
    public static void ReducingDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var plant = Grown(scene, 0);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new ForagingWorkData
            {
                Kind = ForagingWorkKind.ReduceDesignations,
                DesignationsToRemove = [(Designate(job, plant), 10, 10)],
            },
            expectedDetails: 1
        );
        Expect.IsFalse(IsDesignated(scene, plant));
    }

    [Test]
    public static void AlreadySatisfiedTargetsAreLoggedOnce()
    {
        using var scene = new ManagerScene();

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            NewForaging(scene),
            new ForagingWorkData { Kind = ForagingWorkKind.ReduceDesignations },
            expectedDetails: 1
        );
    }

    [Test]
    public static void CleaningUpDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var outside = Grown(scene, 0);
        var disallowed = Grown(scene, 1, Healroot);
        job.ForagingArea = scene.AddArea("CMRTest-foraging", [disallowed.Position]);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new ForagingWorkData
            {
                Kind = ForagingWorkKind.AddDesignations,
                AreaDesignationsToRemove = [Designate(job, outside)],
                DisallowedDesignationsToRemove = [Designate(job, disallowed)],
            },
            expectedDetails: 2
        );
        Expect.IsEmpty(job.Designations);
        Expect.IsFalse(IsDesignated(scene, outside));
        Expect.IsFalse(IsDesignated(scene, disallowed));
    }

    [Test]
    public static void CleaningUpACompletedJobAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = NewForaging(scene);
        var plant = Grown(scene, 0);
        _ = Designate(job, plant);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new ForagingWorkData { Kind = ForagingWorkKind.CleanUp },
            expectedDetails: 1
        );
        Expect.IsEmpty(job.Designations);
        Expect.IsFalse(IsDesignated(scene, plant));
    }
}
