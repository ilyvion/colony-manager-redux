// LivestockWorkDataSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;
using static ColonyManagerRedux.Tests.CullingStrategyChangeSceneTests;
using static ColonyManagerRedux.Tests.ManagerJobLivestockSceneTests;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving and loading a Livestock plan, executing it again from the top, as happens after loading a
/// save made in the middle of it, and executing decisions that no longer apply.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class LivestockWorkDataSceneTests
{
    // A muffalo can't learn obedience.
    private static Pawn TameObedient(ManagerScene scene, int slot)
    {
        var animal = scene.SpawnAnimal(
            DefDatabase<PawnKindDef>.GetNamed("Husky"),
            scene.Cells(1, 1, 40 + (slot * 2), 10).First(),
            Faction.OfPlayer
        );
        animal.training.Train(TrainableDefOf.Obedience, null, complete: true);
        animal.playerSettings.Master = null;
        return animal;
    }

    private static Pawn Colonist(ManagerScene scene) =>
        scene.SpawnColonist(scene.Cells(1, 1, 40, 18).First());

    private static void Unmark(ManagerScene scene, Pawn animal, DesignationDef def) =>
        scene.Map.designationManager.DesignationOn(animal, def).Delete();

    private static void ExpectNothingIsDone(ManagerJob_Livestock job, LivestockWorkData data)
    {
        var log = ManagerScene.NewLog(job);
        var workDone = new Boxed<bool>(false);

        WorkDataChecks.Execute(job, log, data, workDone);

        Expect.IsEmpty(log.Details);
        Expect.IsFalse(workDone.Value);
    }

    // Saving and loading

    [Test]
    public static void ThePlanSurvivesSavingAndLoading()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);
        var (first, second) = (animals[0], animals[1]);
        var (wild, otherWild) = (Wild(scene, 0), Wild(scene, 1));
        var colonist = Colonist(scene);
        var area = scene.AddArea("CMRTest area");
        var release = Designate(scene, first, DesignationDefOf.ReleaseAnimalToWild);
        var tame = Designate(scene, wild, DesignationDefOf.Tame);
        var bills = animals.SelectMany(SterilizeBillsOn).ToArray();
        var data = new LivestockWorkData
        {
            AnimalsToCull = [(first, AgeAndSex.AdultFemale, 5, 4)],
            CullingsToStop =
            [
                (second, AgeAndSex.JuvenileMale, 3, 2),
                (first, AgeAndSex.AdultMale, 1, 0),
            ],
            OutdatedCullingMarks = [release],
            OutdatedSterilizeBills = [.. bills],
            OutdatedTamingMarks = [tame],
            TrainingsToSet =
            [
                (first, TrainableDefOf.Tameness, true),
                (second, TrainableDefOf.Obedience, false),
            ],
            AreasToSet =
            [
                (first, area, AreaAssignReason.Shearing),
                (second, null, AreaAssignReason.Restrict),
            ],
            MastersToSet = [(first, colonist), (second, null)],
            FollowSettingsToSet = [(first, true, false), (second, false, true)],
            AnimalsToTame = [(wild, AgeAndSex.JuvenileFemale, 6, 7)],
            TamingsToStop = [(otherWild, AgeAndSex.AdultMale, 8, 9)],
        };

        var loaded = WorkDataChecks.RoundTrip(
            scene,
            data,
            [.. animals, wild, otherWild, colonist, area, .. bills]
        );

        void ExpectSame<T>(Func<LivestockWorkData, List<T>> list, string name)
        {
            Expect.IsTrue(list(data).Count > 0, "Saving leaves the plan as it is");
            Expect.That(() => list(data).SequenceEqual(list(loaded)), name);
        }
        ExpectSame(d => d.AnimalsToCull, "The animals to cull");
        ExpectSame(d => d.CullingsToStop, "The cullings to stop");
        ExpectSame(d => d.OutdatedCullingMarks, "The outdated culling marks");
        ExpectSame(d => d.OutdatedSterilizeBills, "The outdated surgeries");
        ExpectSame(d => d.OutdatedTamingMarks, "The outdated taming marks");
        ExpectSame(d => d.TrainingsToSet, "The trainings to set");
        ExpectSame(d => d.AreasToSet, "The areas to set");
        ExpectSame(d => d.MastersToSet, "The masters to set");
        ExpectSame(d => d.FollowSettingsToSet, "The follow settings to set");
        ExpectSame(d => d.AnimalsToTame, "The animals to tame");
        ExpectSame(d => d.TamingsToStop, "The tamings to stop");
    }

    // A reference to something the game doesn't save logs an error on load, which fails the test.
    [Test]
    public static void WhatIsGoneWhenSavingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);
        var (gone, kept) = (Tame(scene, 3), animals[1]);
        var cancelled = SterilizeBillsOn(animals[0]).Single();
        var keptBill = SterilizeBillsOn(kept).Single();
        cancelled.billStack.Delete(cancelled);
        var removed = Designate(scene, kept, DesignationDefOf.ReleaseAnimalToWild);
        removed.Delete();
        var dead = Colonist(scene);
        dead.Kill(null);
        var deleted = scene.AddArea("CMRTest deleted");
        deleted.Delete();
        gone.Destroy();

        var loaded = WorkDataChecks.RoundTrip(
            scene,
            new LivestockWorkData
            {
                AnimalsToCull =
                [
                    (gone, AgeAndSex.AdultFemale, 1, 1),
                    (kept, AgeAndSex.AdultFemale, 2, 2),
                ],
                OutdatedCullingMarks = [removed],
                OutdatedSterilizeBills = [cancelled, keptBill],
                TrainingsToSet =
                [
                    (gone, TrainableDefOf.Tameness, true),
                    (kept, TrainableDefOf.Tameness, true),
                ],
                AreasToSet =
                [
                    (gone, null, AreaAssignReason.Restrict),
                    (kept, deleted, AreaAssignReason.Restrict),
                ],
                MastersToSet = [(gone, null), (kept, dead)],
                FollowSettingsToSet = [(gone, true, true), (kept, true, true)],
            },
            kept,
            keptBill
        );

        Expect.ReferencesAreEqual(kept, loaded.AnimalsToCull.Single().Animal);
        Expect.IsEmpty(loaded.OutdatedCullingMarks);
        Expect.ReferencesAreEqual(keptBill, loaded.OutdatedSterilizeBills.Single());
        Expect.ReferencesAreEqual(kept, loaded.TrainingsToSet.Single().Animal);
        Expect.IsEmpty(loaded.AreasToSet);
        Expect.IsEmpty(loaded.MastersToSet);
        Expect.ReferencesAreEqual(kept, loaded.FollowSettingsToSet.Single().Animal);
    }

    [Test]
    public static void ATrainingWithAMissingDefIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var animal = Tame(scene, 0);
        var saved = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.DeepHarness<LivestockWorkData>
                {
                    Value = new()
                    {
                        TrainingsToSet =
                        [
                            (animal, TrainableDefOf.Tameness, true),
                            (animal, TrainableDefOf.Obedience, true),
                        ],
                    },
                },
                scene.Map,
                animal
            )
        );
        var loaded = new ScribeRoundTrip.DeepHarness<LivestockWorkData>();

        RemovedMod.ExpectNoProblems(() =>
            ScribeRoundTrip.Load(
                RemovedMod.Rename(saved, TrainableDefOf.Tameness.defName),
                new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, scene.Map, animal)
            )
        );

        Expect.AreEqual(
            (animal, TrainableDefOf.Obedience, true),
            loaded.Value!.TrainingsToSet.Single()
        );
        _ = WorkDataChecks.RoundTrip(scene, loaded.Value, animal);
    }

    // Otherwise the animal would lose its master, or be allowed everywhere.
    [Test]
    [WarningsAllowed("Could not resolve reference")]
    [ErrorsAllowed("Could not resolve reference")]
    public static void WhatIsMissingAfterLoadingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var (missing, kept) = (Tame(scene, 0), Tame(scene, 1));
        var colonist = Colonist(scene);
        var area = scene.AddArea("CMRTest area");
        var saved = new ScribeRoundTrip.DeepHarness<LivestockWorkData>
        {
            Value = new()
            {
                AnimalsToCull =
                [
                    (missing, AgeAndSex.AdultFemale, 1, 1),
                    (kept, AgeAndSex.AdultFemale, 2, 2),
                ],
                AreasToSet =
                [
                    (kept, area, AreaAssignReason.Restrict),
                    (kept, null, AreaAssignReason.Milking),
                ],
                MastersToSet = [(kept, colonist), (kept, null)],
            },
        };
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(scene.Manager, saved, missing, kept, colonist, area)
        );

        var loaded = new ScribeRoundTrip.DeepHarness<LivestockWorkData>();
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, kept));

        Expect.ReferencesAreEqual(kept, loaded.Value!.AnimalsToCull.Single().Animal);
        Expect.AreEqual(AreaAssignReason.Milking, loaded.Value.AreasToSet.Single().Reason);
        Expect.IsNull(loaded.Value.MastersToSet.Single().Master);
    }

    // Executing twice

    [Test]
    public static void AnAnimalThePlayerUnmarkedIsNotMarkedForCullingAgain()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new LivestockWorkData { AnimalsToCull = [(animal, AgeAndSex.AdultFemale, 1, 1)] },
            expectedDetails: 1,
            inBetween: () => Unmark(scene, animal, DesignationDefOf.Slaughter)
        );
    }

    [Test]
    public static void StoppingACullingAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Butcher);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new LivestockWorkData
            {
                CullingsToStop = [.. animals.Select(a => (a, AgeAndSex.AdultFemale, 2, 2))],
            },
            expectedDetails: 2
        );
        Expect.AreEqual(0, CountMarked(scene, animals, DesignationDefOf.Slaughter));
    }

    [Test]
    public static void ASurgeryThePlayerCancelledIsNotAddedAgain()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new LivestockWorkData { AnimalsToCull = [(animal, AgeAndSex.AdultFemale, 1, 1)] },
            expectedDetails: 1,
            inBetween: () =>
            {
                var bill = SterilizeBillsOn(animal).Single();
                bill.billStack.Delete(bill);
            }
        );
        Expect.IsEmpty(SterilizeBillsOn(animal));
    }

    [Test]
    public static void TrainingThePlayerTurnedOffIsNotTurnedOnAgain()
    {
        using var scene = new ManagerScene();
        var animal = Tame(scene, 0);
        var def = TrainableDefOf.Tameness;
        animal.training.SetWanted(def, false);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            NewJob(scene),
            new LivestockWorkData { TrainingsToSet = [(animal, def, true)] },
            expectedDetails: 1,
            inBetween: () => animal.training.SetWanted(def, false)
        );
        Expect.IsFalse(animal.training.GetWanted(def));
    }

    [Test]
    public static void AnAnimalThePlayerMovedToAnotherAreaStaysThere()
    {
        using var scene = new ManagerScene();
        var animals = new[] { Tame(scene, 0), Tame(scene, 1) };
        var planned = scene.AddArea("CMRTest planned");
        var players = scene.AddArea("CMRTest player's");

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            NewJob(scene),
            new LivestockWorkData
            {
                AreasToSet =
                [
                    (animals[0], planned, AreaAssignReason.Restrict),
                    (animals[1], planned, AreaAssignReason.Culling),
                ],
            },
            expectedDetails: 2,
            inBetween: () => animals[0].playerSettings.AreaRestrictionInPawnCurrentMap = players
        );
        Expect.ReferencesAreEqual(
            players,
            animals[0].playerSettings.AreaRestrictionInPawnCurrentMap
        );
        Expect.ReferencesAreEqual(
            planned,
            animals[1].playerSettings.AreaRestrictionInPawnCurrentMap
        );
    }

    [Test]
    public static void MastersAndFollowSettingsThePlayerChangedStayThatWay()
    {
        using var scene = new ManagerScene();
        var animal = TameObedient(scene, 0);
        var colonist = Colonist(scene);
        (animal.playerSettings.followDrafted, animal.playerSettings.followFieldwork) = (
            false,
            false
        );

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            NewJob(scene),
            new LivestockWorkData
            {
                MastersToSet = [(animal, colonist)],
                FollowSettingsToSet = [(animal, true, true)],
            },
            expectedDetails: 3,
            inBetween: () =>
            {
                Expect.ReferencesAreEqual(colonist, animal.playerSettings.Master);
                animal.playerSettings.Master = null;
                animal.playerSettings.followDrafted = false;
            }
        );
        Expect.IsNull(animal.playerSettings.Master);
        Expect.IsFalse(animal.playerSettings.followDrafted);
        Expect.IsTrue(animal.playerSettings.followFieldwork);
    }

    [Test]
    public static void AnAnimalTamedSinceIsNotMarkedForTamingAgain()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        job.TryTameMore = true;
        var animals = new[] { Wild(scene, 0), Wild(scene, 1) };

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new LivestockWorkData
            {
                AnimalsToTame = [.. animals.Select(a => (a, AgeAndSex.AdultFemale, 1, 1))],
            },
            expectedDetails: 2,
            inBetween: () => animals[0].SetFaction(Faction.OfPlayer)
        );
        Expect.AreEqual(1, CountMarked(scene, animals, DesignationDefOf.Tame));
    }

    [Test]
    public static void StoppingATamingAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        job.TryTameMore = true;
        var animal = Wild(scene, 0);
        job.AddDesignation(new(animal, DesignationDefOf.Tame));

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new LivestockWorkData { TamingsToStop = [(animal, AgeAndSex.AdultFemale, 1, 1)] },
            expectedDetails: 1
        );
        Expect.AreEqual(0, CountMarked(scene, [animal], DesignationDefOf.Tame));
    }

    [Test]
    public static void RemovingOutdatedMarksAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);
        job.CullingStrategy = LivestockCullingStrategy.None;
        var (released, tamed) = (Tame(scene, 3), Wild(scene, 0));
        var release = new Designation(released, DesignationDefOf.ReleaseAnimalToWild);
        var tame = new Designation(tamed, DesignationDefOf.Tame);
        job.AddDesignation(release);
        job.AddDesignation(tame);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new LivestockWorkData
            {
                OutdatedCullingMarks = [release],
                OutdatedTamingMarks = [tame],
                OutdatedSterilizeBills = [.. animals.SelectMany(SterilizeBillsOn)],
            },
            expectedDetails: 4
        );
        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(animals.SelectMany(SterilizeBillsOn));
    }

    // Decisions that no longer apply

    [Test]
    public static void AnAnimalTamedBeforeItWasMarkedIsNotMarkedForTaming()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        job.TryTameMore = true;
        var animal = Wild(scene, 0);
        animal.SetFaction(Faction.OfPlayer);

        ExpectNothingIsDone(
            job,
            new LivestockWorkData { AnimalsToTame = [(animal, AgeAndSex.AdultFemale, 1, 1)] }
        );
        Expect.AreEqual(0, CountMarked(scene, [animal], DesignationDefOf.Tame));
    }

    [Test]
    public static void StoppingSkipsAnimalsThatAreNoLongerMarked()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Release);
        job.TryTameMore = true;
        var wild = Wild(scene, 0);
        job.AddDesignation(new(wild, DesignationDefOf.Tame));
        // Both changes of faction remove the animal's marks.
        animals[0].SetFaction(null);
        wild.SetFaction(Faction.OfPlayer);
        Unmark(scene, animals[1], DesignationDefOf.ReleaseAnimalToWild);

        ExpectNothingIsDone(
            job,
            new LivestockWorkData
            {
                CullingsToStop = [.. animals.Select(a => (a, AgeAndSex.AdultFemale, 1, 1))],
                TamingsToStop = [(wild, AgeAndSex.AdultFemale, 1, 1)],
            }
        );
    }

    [Test]
    public static void StoppingSkipsASurgeryTheJobDidNotAdd()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);
        var bill = AddPlayersSterilizeBill(animal);

        ExpectNothingIsDone(
            job,
            new LivestockWorkData { CullingsToStop = [(animal, AgeAndSex.AdultFemale, 1, 1)] }
        );
        Expect.ReferencesAreEqual(bill, SterilizeBillsOn(animal).Single());
    }

    [Test]
    public static void AnAnimalSterilizedSinceGetsNoSurgery()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);
        _ = animal.health.AddHediff(HediffDefOf.Sterilized);

        ExpectNothingIsDone(
            job,
            new LivestockWorkData { AnimalsToCull = [(animal, AgeAndSex.AdultFemale, 1, 1)] }
        );
        Expect.IsEmpty(SterilizeBillsOn(animal));
    }

    [Test]
    public static void AreasThatAreAlreadySetOrDeletedAreSkipped()
    {
        using var scene = new ManagerScene();
        var (moved, other) = (Tame(scene, 0), Tame(scene, 1));
        var (area, deleted) = (scene.AddArea("CMRTest area"), scene.AddArea("CMRTest deleted"));
        moved.playerSettings.AreaRestrictionInPawnCurrentMap = area;
        deleted.Delete();

        ExpectNothingIsDone(
            NewJob(scene),
            new LivestockWorkData
            {
                AreasToSet =
                [
                    (moved, area, AreaAssignReason.Restrict),
                    (other, deleted, AreaAssignReason.Restrict),
                ],
            }
        );
        Expect.IsNull(other.playerSettings.AreaRestrictionInPawnCurrentMap);
    }

    // Giving a master to an animal that isn't obedient logs an error, which fails the test.
    [Test]
    public static void MastersAreNotSetWhenTheyDiedOrTheAnimalIsNoLongerObedient()
    {
        using var scene = new ManagerScene();
        var (obedient, forgetful) = (TameObedient(scene, 0), Tame(scene, 1));
        var living = Colonist(scene);
        var dead = scene.SpawnColonist(scene.Cells(1, 1, 44, 18).First());
        dead.Kill(null);

        ExpectNothingIsDone(
            NewJob(scene),
            new LivestockWorkData { MastersToSet = [(obedient, dead), (forgetful, living)] }
        );
        Expect.IsNull(obedient.playerSettings.Master);
        Expect.IsNull(forgetful.playerSettings.Master);
    }

    // The job's own designations

    [Test]
    public static void ALoadedJobHasEachOfItsDesignationsOnce()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Butcher);
        var wild = Wild(scene, 0);
        job.TryTameMore = true;
        job.AddDesignation(new(wild, DesignationDefOf.Tame));

        var loaded = (ManagerJob_Livestock)
            ScribeRoundTrip.RoundTripJobs(scene.Manager, [job], [.. animals, wild]).Single();

        Expect.AreEqual(3, loaded.Designations.Count);
        Expect.IsTrue(loaded.Designations.ToHashSet().SetEquals(job.Designations));
    }
}
