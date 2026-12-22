// HuntingWorkDataSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using HuntingWorkData = ColonyManagerRedux.Managers.ManagerJob_Hunting.HuntingWorkData;
using HuntingWorkKind = ColonyManagerRedux.Managers.ManagerJob_Hunting.HuntingWorkKind;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving and loading a Hunting plan, and executing it again from the top, as happens after loading
/// a save made in the middle of it.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class HuntingWorkDataSceneTests
{
    private static readonly PawnKindDef Prey = PawnKindDefOf.Muffalo;
    private static readonly PawnKindDef OtherPrey = PawnKindDef.Named("Alpaca");

    private static IntVec3 Slot(ManagerScene scene, int slot) =>
        scene.Cells(1, 1, -60 + (slot * 3), -40).First();

    private static Pawn Animal(ManagerScene scene, int slot, PawnKindDef? kind = null) =>
        scene.SpawnAnimal(kind ?? Prey, Slot(scene, slot));

    private static Corpse ForbiddenCorpse(ManagerScene scene, int slot)
    {
        var corpse = scene.SpawnCorpse(Prey, Slot(scene, slot));
        corpse.SetForbidden(true, warnOnFail: false);
        return corpse;
    }

    private static Designation Designate(ManagerJob_Hunting job, Pawn animal)
    {
        var designation = new Designation(animal, DesignationDefOf.Hunt);
        job.AddDesignation(designation);
        return designation;
    }

    private static bool IsDesignated(ManagerScene scene, Pawn animal) =>
        scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt) != null;

    // Saving and loading

    [Test]
    public static void ThePlanSurvivesSavingAndLoading()
    {
        using var scene = new ManagerScene();
        var job = scene.AddHuntingJob(Prey);
        var animals = Enumerable.Range(0, 5).Select(i => Animal(scene, i)).ToArray();
        var corpses = new[] { ForbiddenCorpse(scene, 5), ForbiddenCorpse(scene, 6) };
        var data = new HuntingWorkData
        {
            Kind = HuntingWorkKind.AddDesignations,
            HasLoggedTargetsAlreadySatisfied = true,
            AreaDesignationsToRemove = [Designate(job, animals[0])],
            DisallowedDesignationsToRemove = [Designate(job, animals[1])],
            DesignationsToRemove = [(Designate(job, animals[2]), 11, 22)],
            DesignationsToAdd = [(animals[3], 33, 44), (animals[4], 55, 66)],
            CorpsesToUnforbid = [(corpses[0], 77, 88), (corpses[1], 0, 88)],
        };

        var loaded = WorkDataChecks.RoundTrip(scene, data, [.. animals, .. corpses]);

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
            () => data.CorpsesToUnforbid.SequenceEqual(loaded.CorpsesToUnforbid),
            "The corpses to unforbid"
        );
        Expect.AreEqual(2, data.CorpsesToUnforbid.Count, "Saving leaves the plan as it is");
    }

    [Test]
    public static void WhatIsGoneWhenSavingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var job = scene.AddHuntingJob(Prey);
        var (gone, kept) = (Animal(scene, 0), Animal(scene, 1));
        var (goneCorpse, keptCorpse) = (ForbiddenCorpse(scene, 2), ForbiddenCorpse(scene, 3));
        var undesignated = Designate(job, Animal(scene, 4));
        undesignated.Delete();
        gone.Destroy();
        goneCorpse.Destroy();

        var loaded = WorkDataChecks.RoundTrip(
            scene,
            new HuntingWorkData
            {
                AreaDesignationsToRemove = [undesignated],
                DisallowedDesignationsToRemove = [undesignated],
                DesignationsToRemove = [(undesignated, 1, 2)],
                DesignationsToAdd = [(gone, 1, 2), (kept, 3, 4)],
                CorpsesToUnforbid = [(goneCorpse, 1, 2), (keptCorpse, 3, 4)],
            },
            kept,
            keptCorpse
        );

        Expect.IsEmpty(loaded.AreaDesignationsToRemove);
        Expect.IsEmpty(loaded.DisallowedDesignationsToRemove);
        Expect.IsEmpty(loaded.DesignationsToRemove);
        Expect.AreEqual((kept, 3, 4), loaded.DesignationsToAdd.Single());
        Expect.AreEqual((keptCorpse, 3, 4), loaded.CorpsesToUnforbid.Single());
    }

    [Test]
    [WarningsAllowed("Could not resolve reference")]
    [ErrorsAllowed("Could not resolve reference")]
    public static void WhatIsMissingAfterLoadingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var job = scene.AddHuntingJob(Prey);
        var (missing, kept) = (Animal(scene, 0), Animal(scene, 1));
        var (missingCorpse, keptCorpse) = (ForbiddenCorpse(scene, 2), ForbiddenCorpse(scene, 3));
        var saved = new ScribeRoundTrip.DeepHarness<HuntingWorkData>
        {
            Value = new()
            {
                DesignationsToRemove = [(Designate(job, missing), 1, 2)],
                DesignationsToAdd = [(missing, 1, 2), (kept, 3, 4)],
                CorpsesToUnforbid = [(missingCorpse, 1, 2), (keptCorpse, 3, 4)],
            },
        };
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                saved,
                scene.Map,
                missing,
                kept,
                missingCorpse,
                keptCorpse
            )
        );

        var loaded = new ScribeRoundTrip.DeepHarness<HuntingWorkData>();
        ScribeRoundTrip.Load(
            xml,
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, scene.Map, kept, keptCorpse)
        );

        Expect.IsEmpty(loaded.Value!.DesignationsToRemove);
        Expect.AreEqual((kept, 3, 4), loaded.Value.DesignationsToAdd.Single());
        Expect.AreEqual((keptCorpse, 3, 4), loaded.Value.CorpsesToUnforbid.Single());
    }

    // Executing twice

    [Test]
    public static void AddingDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var animals = new[] { Animal(scene, 0), Animal(scene, 1) };

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            scene.AddHuntingJob(Prey),
            new HuntingWorkData
            {
                Kind = HuntingWorkKind.AddDesignations,
                DesignationsToAdd = [(animals[0], 10, 10), (animals[1], 10, 20)],
            },
            expectedDetails: 2
        );
        Expect.All(animals, a => IsDesignated(scene, a));
    }

    [Test]
    public static void AnAnimalTamedSinceItWasDesignatedIsNotDesignatedAgain()
    {
        using var scene = new ManagerScene();
        var animal = Animal(scene, 0);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            scene.AddHuntingJob(Prey),
            new HuntingWorkData
            {
                Kind = HuntingWorkKind.AddDesignations,
                DesignationsToAdd = [(animal, 10, 10)],
            },
            expectedDetails: 1,
            inBetween: () =>
            {
                animal.SetFaction(Faction.OfPlayer);
                Expect.IsFalse(IsDesignated(scene, animal), "Taming removes the designation.");
            }
        );
        Expect.IsFalse(IsDesignated(scene, animal));
    }

    [Test]
    public static void OnlyAnimalsStillInTheHuntingGroundsAreDesignated()
    {
        using var scene = new ManagerScene();
        var job = scene.AddHuntingJob(Prey);
        var (left, stayed) = (Animal(scene, 0), Animal(scene, 1));
        job.HuntingGrounds = scene.AddArea("CMRTest-hunting", [stayed.Position]);

        WorkDataChecks.Execute(
            job,
            ManagerScene.NewLog(job),
            new HuntingWorkData
            {
                Kind = HuntingWorkKind.AddDesignations,
                DesignationsToAdd = [(left, 10, 10), (stayed, 10, 20)],
            },
            new Boxed<bool>(false)
        );

        Expect.IsFalse(IsDesignated(scene, left));
        Expect.IsTrue(IsDesignated(scene, stayed));
    }

    [Test]
    public static void UnforbiddingCorpsesAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var corpses = new[] { ForbiddenCorpse(scene, 0), ForbiddenCorpse(scene, 1) };

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            scene.AddHuntingJob(Prey),
            new HuntingWorkData
            {
                Kind = HuntingWorkKind.AddDesignations,
                CorpsesToUnforbid = [(corpses[0], 10, 10), (corpses[1], 10, 20)],
            },
            expectedDetails: 2
        );
        Expect.All(corpses, c => !c.IsForbidden(Faction.OfPlayer));
    }

    [Test]
    public static void ACorpseThatHasRottedSinceItWasPlannedStaysForbidden()
    {
        using var scene = new ManagerScene();
        var job = scene.AddHuntingJob(Prey);
        var (rotten, fresh) = (ForbiddenCorpse(scene, 0), ForbiddenCorpse(scene, 1));
        var rot = rotten.GetComp<CompRottable>();
        rot.RotProgress = rot.PropsRot.TicksToRotStart + 1;
        Expect.IsTrue(rotten.IsNotFresh(), "The corpse should have started rotting.");
        var log = ManagerScene.NewLog(job);

        WorkDataChecks.Execute(
            job,
            log,
            new HuntingWorkData
            {
                Kind = HuntingWorkKind.AddDesignations,
                CorpsesToUnforbid = [(rotten, 10, 10), (fresh, 10, 20)],
            },
            new Boxed<bool>(false)
        );

        Expect.IsTrue(rotten.IsForbidden(Faction.OfPlayer));
        Expect.IsFalse(fresh.IsForbidden(Faction.OfPlayer));
        Expect.AreEqual(1, log.Details.Count());
    }

    [Test]
    public static void ReducingDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddHuntingJob(Prey);
        var animal = Animal(scene, 0);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new HuntingWorkData
            {
                Kind = HuntingWorkKind.ReduceDesignations,
                DesignationsToRemove = [(Designate(job, animal), 10, 10)],
            },
            expectedDetails: 1
        );
        Expect.IsFalse(IsDesignated(scene, animal));
    }

    [Test]
    public static void AlreadySatisfiedTargetsAreLoggedOnce()
    {
        using var scene = new ManagerScene();

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            scene.AddHuntingJob(Prey),
            new HuntingWorkData { Kind = HuntingWorkKind.ReduceDesignations },
            expectedDetails: 1
        );
    }

    [Test]
    public static void CleaningUpDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddHuntingJob(Prey);
        var outside = Animal(scene, 0);
        var disallowed = Animal(scene, 1, OtherPrey);
        job.HuntingGrounds = scene.AddArea("CMRTest-hunting", [disallowed.Position]);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new HuntingWorkData
            {
                Kind = HuntingWorkKind.AddDesignations,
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
        var job = scene.AddHuntingJob(Prey);
        var animal = Animal(scene, 0);
        _ = Designate(job, animal);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new HuntingWorkData { Kind = HuntingWorkKind.CleanUp },
            expectedDetails: 1
        );
        Expect.IsEmpty(job.Designations);
        Expect.IsFalse(IsDesignated(scene, animal));
    }
}
