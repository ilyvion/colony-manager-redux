// MiningWorkDataSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using MiningWorkData = ColonyManagerRedux.Managers.ManagerJob_Mining.MiningWorkData;
using MiningWorkKind = ColonyManagerRedux.Managers.ManagerJob_Mining.MiningWorkKind;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving and loading a Mining plan, and executing it again from the top, as happens after loading
/// a save made in the middle of it.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class MiningWorkDataSceneTests
{
    private static ThingDef SteelVein => SceneJobs.SteelVein;
    private static ThingDef GoldVein => DefDatabase<ThingDef>.GetNamed("MineableGold");
    private static ThingDef SlagChunk => ThingDef.Named("ChunkSlagSteel");

    private static IntVec3 Slot(ManagerScene scene, int slot) =>
        scene.Cells(1, 1, -60 + (slot * 4), -40).First();

    private static Mineable Vein(ManagerScene scene, int slot, ThingDef? def = null) =>
        (Mineable)scene.SpawnThing(def ?? SteelVein, Slot(scene, slot));

    private static Building Wall(ManagerScene scene, int slot) =>
        (Building)scene.SpawnThing(ThingDefOf.Wall, Slot(scene, slot), stuff: ThingDefOf.Steel);

    private static Thing Chunk(ManagerScene scene, int slot) =>
        scene.SpawnThing(SlagChunk, Slot(scene, slot));

    private static Designation Designate(ManagerJob_Mining job, Thing thing, DesignationDef def)
    {
        var designation = new Designation(thing, def);
        job.AddDesignation(designation);
        return designation;
    }

    private static CompFlickable Drill(ManagerScene scene, int slot, bool on)
    {
        var flickable = scene
            .SpawnBuilding(ThingDef.Named("DeepDrill"), Slot(scene, slot))
            .GetComp<CompFlickable>();
        flickable.SwitchIsOn = on;
        flickable.wantSwitchOn = on;
        return flickable;
    }

    private static void AddSteelBelow(ManagerScene scene, CompFlickable drill) =>
        scene.Map.deepResourceGrid.SetAt(drill.parent.Position, ThingDefOf.Steel, 100);

    private static void RemoveResourceBelow(ManagerScene scene, CompFlickable drill) =>
        scene.Map.deepResourceGrid.SetAt(drill.parent.Position, null, 0);

    // Saving and loading

    [Test]
    public static void ThePlanSurvivesSavingAndLoading()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var veins = Enumerable.Range(0, 3).Select(i => Vein(scene, i)).ToArray();
        var walls = Enumerable.Range(3, 2).Select(i => Wall(scene, i)).ToArray();
        var slag = Enumerable.Range(5, 2).Select(i => Chunk(scene, i)).ToArray();
        var rockChunk = scene.SpawnThing(ThingDef.Named("ChunkGranite"), Slot(scene, 7));
        var drill = Drill(scene, 8, on: false);
        var data = new MiningWorkData
        {
            Kind = MiningWorkKind.AddDesignations,
            ShouldEnableDrills = true,
            DrillCandidatesToFlick = [(drill, ThingDefOf.Steel)],
            DisallowedDesignationsToRemove = [Designate(job, veins[0], DesignationDefOf.Mine)],
            MineDesignationsToRemove = [(Designate(job, veins[1], DesignationDefOf.Mine), 11, 22)],
            DeconstructDesignationsToRemove =
            [
                (Designate(job, walls[0], DesignationDefOf.Deconstruct), 33, 44),
            ],
            HaulDesignationsToRemove = [(Designate(job, slag[0], DesignationDefOf.Haul), 55, 66)],
            DesignationsToAdd =
            [
                (veins[2], DesignationDefOf.Mine, 1, 2),
                (walls[1], DesignationDefOf.Deconstruct, 3, 4),
                (slag[1], DesignationDefOf.Haul, 5, 6),
                (rockChunk, DesignationDefOf.Haul, 7, 8),
            ],
        };

        // The rock and the rock chunk that aren't designated can't be referred to.
        ILoadReferenceable[] references = [veins[0], veins[1], drill.parent, .. walls, .. slag];
        var loaded = WorkDataChecks.RoundTrip(scene, data, references);

        Expect.AreEqual(data.Kind, loaded.Kind);
        Expect.IsTrue(loaded.ShouldEnableDrills);
        Expect.AreEqual((drill, ThingDefOf.Steel), loaded.DrillCandidatesToFlick.Single());
        // These hold the game's own designations, which is what the job's own list holds too.
        Expect.That(
            () =>
                data.DisallowedDesignationsToRemove.SequenceEqual(
                    loaded.DisallowedDesignationsToRemove
                ),
            "The disallowed designations"
        );
        Expect.That(
            () => data.MineDesignationsToRemove.SequenceEqual(loaded.MineDesignationsToRemove),
            "The mine designations to remove"
        );
        Expect.That(
            () =>
                data.DeconstructDesignationsToRemove.SequenceEqual(
                    loaded.DeconstructDesignationsToRemove
                ),
            "The deconstruct designations to remove"
        );
        Expect.That(
            () => data.HaulDesignationsToRemove.SequenceEqual(loaded.HaulDesignationsToRemove),
            "The haul designations to remove"
        );
        ExpectSameTargets(scene, data, loaded);

        // Saved again before anything has looked the rocks up.
        ExpectSameTargets(scene, data, WorkDataChecks.RoundTrip(scene, loaded, references));
    }

    private static void ExpectSameTargets(
        ManagerScene scene,
        MiningWorkData expected,
        MiningWorkData actual
    ) =>
        Expect.That(
            () =>
                expected
                    .DesignationsToAdd.Select(d => (d.Target.Thing, d.Def, d.Amount, d.CountAfter))
                    .SequenceEqual(
                        actual.DesignationsToAdd.Select(d =>
                            (d.Target.Find(scene.Map), d.Def, d.Amount, d.CountAfter)
                        )
                    ),
            "The designations to add"
        );

    [Test]
    public static void WhatIsGoneWhenSavingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var (goneVein, goneWall, kept) = (Vein(scene, 0), Wall(scene, 1), Wall(scene, 2));
        var (goneDrill, keptDrill) = (Drill(scene, 3, on: false), Drill(scene, 4, on: false));
        var undesignated = Designate(job, Vein(scene, 5), DesignationDefOf.Mine);
        undesignated.Delete();
        goneVein.Destroy(DestroyMode.Vanish);
        goneWall.Destroy();
        goneDrill.parent.Destroy();

        var loaded = WorkDataChecks.RoundTrip(
            scene,
            new MiningWorkData
            {
                DrillCandidatesToFlick =
                [
                    (goneDrill, ThingDefOf.Steel),
                    (keptDrill, ThingDefOf.Steel),
                ],
                DisallowedDesignationsToRemove = [undesignated],
                MineDesignationsToRemove = [(undesignated, 1, 2)],
                DesignationsToAdd =
                [
                    (goneVein, DesignationDefOf.Mine, 1, 2),
                    (goneWall, DesignationDefOf.Deconstruct, 1, 2),
                    (kept, DesignationDefOf.Deconstruct, 3, 4),
                ],
            },
            kept,
            keptDrill.parent
        );

        Expect.AreEqual((keptDrill, ThingDefOf.Steel), loaded.DrillCandidatesToFlick.Single());
        Expect.IsEmpty(loaded.DisallowedDesignationsToRemove);
        Expect.IsEmpty(loaded.MineDesignationsToRemove);
        Expect.ReferencesAreEqual(kept, loaded.DesignationsToAdd.Single().Target.Thing);
    }

    [Test]
    [WarningsAllowed("Could not resolve reference")]
    [ErrorsAllowed("Could not resolve reference")]
    public static void WhatIsMissingAfterLoadingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var (missing, kept) = (Wall(scene, 0), Wall(scene, 1));
        var missingDrill = Drill(scene, 2, on: false);
        var saved = new ScribeRoundTrip.DeepHarness<MiningWorkData>
        {
            Value = new()
            {
                DrillCandidatesToFlick = [(missingDrill, ThingDefOf.Steel)],
                DesignationsToAdd =
                [
                    (missing, DesignationDefOf.Deconstruct, 1, 2),
                    (kept, DesignationDefOf.Deconstruct, 3, 4),
                ],
            },
        };
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                saved,
                scene.Map,
                missing,
                kept,
                missingDrill.parent
            )
        );

        var loaded = new ScribeRoundTrip.DeepHarness<MiningWorkData>();
        ScribeRoundTrip.Load(
            xml,
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, scene.Map, kept)
        );

        Expect.IsEmpty(loaded.Value!.DrillCandidatesToFlick);
        Expect.ReferencesAreEqual(kept, loaded.Value.DesignationsToAdd.Single().Target.Thing);
    }

    // Def names as they are saved: what a drill is on, a rock's def, and the def of a designation
    // to add or remove.
    [TestCase("Steel")]
    [TestCase("MineableSteel")]
    [TestCase("Deconstruct")]
    [TestCase("Haul")]
    public static void WhatHasAMissingDefIsLeftOutOfThePlan(string missing)
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        _ = job.AllowedMinerals.Add(GoldVein);
        job.TriggerThreshold.ThresholdFilter.SetAllow(ThingDefOf.Gold, true);
        var (vein, wall, chunk) = (Vein(scene, 0), Wall(scene, 1), Chunk(scene, 2));
        var drill = Drill(scene, 3, on: false);
        var gold = Vein(scene, 4, GoldVein);
        ILoadReferenceable[] references = [scene.Map, wall, chunk, drill.parent];
        var data = new MiningWorkData
        {
            Kind = MiningWorkKind.AddDesignations,
            ShouldEnableDrills = true,
            DrillCandidatesToFlick = [(drill, ThingDefOf.Steel)],
            HaulDesignationsToRemove = [(Designate(job, chunk, DesignationDefOf.Haul), 1, 2)],
            DesignationsToAdd =
            [
                (vein, DesignationDefOf.Mine, 1, 2),
                (wall, DesignationDefOf.Deconstruct, 3, 4),
                (gold, DesignationDefOf.Mine, 5, 6),
            ],
        };
        var xml = RemovedMod.Rename(
            ScribeRoundTrip.Save(
                new ScribeRoundTrip.ManagerHarness(
                    scene.Manager,
                    new ScribeRoundTrip.DeepHarness<MiningWorkData> { Value = data },
                    references
                )
            ),
            missing
        );

        var harness = new ScribeRoundTrip.DeepHarness<MiningWorkData>();
        RemovedMod.ExpectNoProblems(() =>
            ScribeRoundTrip.Load(
                xml,
                new ScribeRoundTrip.ManagerHarness(scene.Manager, harness, references)
            )
        );
        var loaded = harness.Value!;

        Expect.AreEqual(missing == "Steel" ? 0 : 1, loaded.DrillCandidatesToFlick.Count);
        Expect.AreEqual(missing == "Haul" ? 0 : 1, loaded.HaulDesignationsToRemove.Count);
        Expect.AreEqual(
            missing is "MineableSteel" or "Deconstruct" ? 2 : 3,
            loaded.DesignationsToAdd.Count
        );

        RemovedMod.ExpectNoProblems(() =>
            WorkDataChecks.Execute(
                job,
                ManagerScene.NewLog(job),
                WorkDataChecks.RoundTrip(scene, loaded, wall, chunk, drill.parent),
                new Boxed<bool>(false)
            )
        );
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationAt(gold.Position, DesignationDefOf.Mine),
            "The rest of the plan is carried out"
        );
    }

    [Test]
    public static void ALoadedRockThatHasBeenMinedIsSkipped()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var (mined, kept) = (Vein(scene, 0), Vein(scene, 1));
        var loaded = WorkDataChecks.RoundTrip(
            scene,
            new MiningWorkData
            {
                Kind = MiningWorkKind.AddDesignations,
                DesignationsToAdd =
                [
                    (mined, DesignationDefOf.Mine, 1, 2),
                    (kept, DesignationDefOf.Mine, 3, 4),
                ],
            }
        );
        mined.Destroy(DestroyMode.Vanish);
        var log = ManagerScene.NewLog(job);

        WorkDataChecks.Execute(job, log, loaded, new Boxed<bool>(false));

        Expect.AreEqual(kept.Position, job.Designations.Single().target.Cell);
        Expect.AreEqual(1, log.Details.Count());
    }

    // Executing twice

    [Test]
    public static void AddingDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var (vein, wall, chunk) = (Vein(scene, 0), Wall(scene, 1), Chunk(scene, 2));

        var job = scene.AddMiningJob();
        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new MiningWorkData
            {
                Kind = MiningWorkKind.AddDesignations,
                DesignationsToAdd =
                [
                    (vein, DesignationDefOf.Mine, 10, 10),
                    (wall, DesignationDefOf.Deconstruct, 5, 15),
                    (chunk, DesignationDefOf.Haul, 2, 17),
                ],
            },
            expectedDetails: 3
        );
        Expect.AreEqual(3, job.Designations.Count);
    }

    [Test]
    public static void AChunkHauledSinceItWasDesignatedIsNotDesignatedAgain()
    {
        using var scene = new ManagerScene();
        var chunk = Chunk(scene, 0);
        var stockpileCell = Slot(scene, 1);
        _ = scene.AddStockpile([stockpileCell]);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            scene.AddMiningJob(),
            new MiningWorkData
            {
                Kind = MiningWorkKind.AddDesignations,
                DesignationsToAdd = [(chunk, DesignationDefOf.Haul, 2, 2)],
            },
            expectedDetails: 1,
            inBetween: () =>
            {
                // Storing a chunk removes its designation.
                scene.Map.designationManager.RemoveAllDesignationsOn(chunk);
                chunk.Position = stockpileCell;
                Expect.IsTrue(chunk.IsInAnyStorage(), "The chunk should be stored.");
            }
        );
        Expect.IsNull(scene.Map.designationManager.DesignationOn(chunk));
    }

    [Test]
    public static void AVeinWithAnotherDesignationIsNotCountedAsDesignated()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var vein = Vein(scene, 0);
        var other = new Designation(vein.Position, DesignationDefOf.SmoothWall);
        scene.Map.designationManager.AddDesignation(other);
        var log = ManagerScene.NewLog(job);
        var workDone = new Boxed<bool>(false);

        try
        {
            WorkDataChecks.Execute(
                job,
                log,
                new MiningWorkData
                {
                    Kind = MiningWorkKind.AddDesignations,
                    DesignationsToAdd = [(vein, DesignationDefOf.Mine, 10, 10)],
                },
                workDone
            );
        }
        finally
        {
            other.Delete();
        }

        Expect.IsEmpty(job.Designations);
        Expect.IsFalse(workDone.Value);
    }

    [Test]
    public static void ABuildingClaimedSinceItWasPlannedIsNotDesignated()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var (claimed, unclaimed) = (Wall(scene, 0), Wall(scene, 1));
        claimed.SetFaction(Faction.OfPlayer);

        WorkDataChecks.Execute(
            job,
            ManagerScene.NewLog(job),
            new MiningWorkData
            {
                Kind = MiningWorkKind.AddDesignations,
                DesignationsToAdd =
                [
                    (claimed, DesignationDefOf.Deconstruct, 5, 5),
                    (unclaimed, DesignationDefOf.Deconstruct, 5, 10),
                ],
            },
            new Boxed<bool>(false)
        );

        var designations = scene.Map.designationManager;
        Expect.IsNull(designations.DesignationOn(claimed));
        Expect.IsNotNull(designations.DesignationOn(unclaimed));
    }

    [Test]
    public static void AVeinThatLeftTheMiningAreaSinceItWasPlannedIsNotDesignated()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var (outside, inside) = (Vein(scene, 0), Vein(scene, 1));
        job.MiningArea = scene.AddArea("CMRTest-mining", [inside.Position]);

        WorkDataChecks.Execute(
            job,
            ManagerScene.NewLog(job),
            new MiningWorkData
            {
                Kind = MiningWorkKind.AddDesignations,
                DesignationsToAdd =
                [
                    (outside, DesignationDefOf.Mine, 10, 10),
                    (inside, DesignationDefOf.Mine, 10, 20),
                ],
            },
            new Boxed<bool>(false)
        );

        var designations = scene.Map.designationManager;
        Expect.IsNull(designations.DesignationAt(outside.Position, DesignationDefOf.Mine));
        Expect.IsNotNull(designations.DesignationAt(inside.Position, DesignationDefOf.Mine));
    }

    [Test]
    public static void ReducingDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new MiningWorkData
            {
                Kind = MiningWorkKind.ReduceDesignations,
                MineDesignationsToRemove =
                [
                    (Designate(job, Vein(scene, 0), DesignationDefOf.Mine), 10, 90),
                ],
                DeconstructDesignationsToRemove =
                [
                    (Designate(job, Wall(scene, 1), DesignationDefOf.Deconstruct), 5, 85),
                ],
                HaulDesignationsToRemove =
                [
                    (Designate(job, Chunk(scene, 2), DesignationDefOf.Haul), 2, 83),
                ],
            },
            expectedDetails: 3
        );
        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void RemovingDisallowedDesignationsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            job,
            new MiningWorkData
            {
                Kind = MiningWorkKind.AddDesignations,
                DisallowedDesignationsToRemove =
                [
                    Designate(job, Vein(scene, 0, GoldVein), DesignationDefOf.Mine),
                ],
            },
            expectedDetails: 1
        );
        Expect.IsEmpty(job.Designations);
    }

    [Test]
    [TestCase(true)]
    [TestCase(false)]
    public static void FlickingADrillAgainDoesNothing(bool enable)
    {
        using var scene = new ManagerScene();
        var drill = Drill(scene, 0, on: !enable);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            scene.AddMiningJob(),
            DrillData(enable, drill),
            expectedDetails: 1
        );
        Expect.AreEqual(enable, drill.wantSwitchOn);
        Expect.IsTrue(drill.WantsFlick());
    }

    [Test]
    public static void ADrillAlreadyFlickedByAColonistIsNotFlickedBack()
    {
        using var scene = new ManagerScene();
        var drill = Drill(scene, 0, on: false);

        WorkDataChecks.ExpectSecondExecuteDoesNothing(
            scene,
            scene.AddMiningJob(),
            DrillData(enable: true, drill),
            expectedDetails: 1,
            inBetween: () =>
            {
                drill.DoFlick();
                FlickUtility.UpdateFlickDesignation(drill.parent);
            }
        );
        Expect.IsTrue(drill.SwitchIsOn);
        Expect.IsFalse(drill.WantsFlick());
    }

    [Test]
    public static void ADrillUninstalledSinceItWasPlannedIsSkipped()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var (uninstalled, installed) = (Drill(scene, 0, on: false), Drill(scene, 1, on: false));
        uninstalled.parent.DeSpawn();

        try
        {
            WorkDataChecks.Execute(
                job,
                ManagerScene.NewLog(job),
                DrillData(enable: true, uninstalled, installed),
                new Boxed<bool>(false)
            );
        }
        finally
        {
            uninstalled.parent.Destroy();
        }

        Expect.IsFalse(uninstalled.wantSwitchOn);
        Expect.IsTrue(installed.wantSwitchOn);
    }

    [Test]
    public static void ADrillForbiddenSinceItWasPlannedIsSkipped()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var drill = Drill(scene, 0, on: false);
        drill.parent.SetForbidden(true, warnOnFail: false);

        WorkDataChecks.Execute(
            job,
            ManagerScene.NewLog(job),
            DrillData(enable: true, drill),
            new Boxed<bool>(false)
        );

        Expect.IsFalse(drill.wantSwitchOn);
    }

    [Test]
    public static void AnUninstalledDrillIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var (uninstalled, installed) = (Drill(scene, 0, on: true), Drill(scene, 1, on: true));
        AddSteelBelow(scene, installed);
        // The job remembers the map's drills for a while.
        Expect.AreEqual(2, job._cachedDeepDrills.Value.Count(d => d.building.Spawned));
        uninstalled.parent.DeSpawn();
        var data = new MiningWorkData();

        try
        {
            job.PlanDeepDrillUpdates(null, null, data);
        }
        finally
        {
            RemoveResourceBelow(scene, installed);
            uninstalled.parent.Destroy();
        }

        Expect.ReferencesAreEqual(installed, data.DrillCandidatesToFlick.Single().Flickable);
    }

    [Test]
    public static void CleaningUpACompletedJobAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        job.ControlDeepDrills = true;
        _ = Designate(job, Vein(scene, 0), DesignationDefOf.Mine);
        var (forbidden, drill) = (Drill(scene, 1, on: true), Drill(scene, 2, on: true));
        forbidden.parent.SetForbidden(true, warnOnFail: false);
        AddSteelBelow(scene, forbidden);
        AddSteelBelow(scene, drill);

        try
        {
            // The designation that is removed, the forbidden drill, and the drill turned off.
            WorkDataChecks.ExpectSecondExecuteDoesNothing(
                scene,
                job,
                new MiningWorkData { Kind = MiningWorkKind.CleanUpAndDisableDrills },
                expectedDetails: 3
            );
        }
        finally
        {
            RemoveResourceBelow(scene, forbidden);
            RemoveResourceBelow(scene, drill);
        }
        Expect.IsEmpty(job.Designations);
        Expect.IsFalse(drill.wantSwitchOn);
        Expect.IsTrue(job.IsCompleted);
    }

    private static MiningWorkData DrillData(bool enable, params CompFlickable[] drills) =>
        new()
        {
            Kind = MiningWorkKind.AddDesignations,
            ShouldEnableDrills = enable,
            DrillCandidatesToFlick = [.. drills.Select(d => (d, ThingDefOf.Steel))],
        };

    // The run's log

    [Test]
    public static void ALogKeepsPointingAtARockThatIsSavedAsPartOfTheMap()
    {
        using var scene = new ManagerScene();
        var vein = Vein(scene, 0);
        var designated = Vein(scene, 1);
        scene.Map.designationManager.AddDesignation(
            new Designation(designated, DesignationDefOf.Mine)
        );
        var loaded = new ScribeRoundTrip.DeepHarness<LogDetails>();

        // The game only has this while it is saving the map.
        scene.Map.compressor = new MapFileCompressor(scene.Map);
        string xml;
        try
        {
            scene.Map.compressor.BuildCompressedString();
            xml = ScribeRoundTrip.Save(
                new ScribeRoundTrip.ManagerHarness(
                    scene.Manager,
                    new ScribeRoundTrip.DeepHarness<LogDetails>
                    {
                        Value = new("Test", vein, designated),
                    },
                    designated
                )
            );
        }
        finally
        {
            scene.Map.compressor = null;
        }
        // Only the designated vein is saved by itself, so the other can't be referred to.
        ScribeRoundTrip.Load(
            xml,
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, designated)
        );

        Expect.That(() =>
            loaded.Value!.Targets.SequenceEqual([
                new LocalTargetInfo(vein.Position),
                new LocalTargetInfo(designated),
            ])
        );
    }
}
