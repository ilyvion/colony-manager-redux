// ManagerJobLivestockSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The parts of <see cref="ManagerJob_Livestock"/> that act on real tame animals: the culling
/// actions, adopting designations placed by the player, and loading the old butcherExcess flag.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobLivestockSceneTests
{
    private static readonly PawnKindDef Kind = PawnKindDefOf.Muffalo;
    private const AgeAndSex TestAgeSex = AgeAndSex.AdultFemale;

    internal static ManagerJob_Livestock NewJob(
        ManagerScene scene,
        LivestockCullingStrategy strategy = LivestockCullingStrategy.Butcher
    )
    {
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = Kind;
        job.CullingStrategy = strategy;
        InvalidateCaches(scene.Manager);
        return job;
    }

    // The livestock caches expire by game tick and the tests never advance the game, so anything
    // cached by an earlier test would otherwise be served here.
    internal static void InvalidateCaches(Manager manager)
    {
        var caches = manager.LivestockCaches();
        var mapId = manager.map.uniqueID;
        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            caches.AllSexedCache.Invalidate((Kind, mapId, ageSex));
            caches.TameSexedCache.Invalidate((Kind, mapId, ageSex, true));
            caches.TameSexedCache.Invalidate((Kind, mapId, ageSex, false));
            caches.WildSexedCache.Invalidate((Kind, mapId, ageSex));
        }
        caches.AllCache.Invalidate((Kind, mapId));
        caches.WildCache.Invalidate((Kind, mapId));
        caches.TameCache.Invalidate((Kind, mapId, true));
        caches.TameCache.Invalidate((Kind, mapId, false));
    }

    internal static Pawn Tame(ManagerScene scene, int slot)
    {
        var pawn = scene.SpawnAnimal(
            Kind,
            scene.Cells(1, 1, 40 + (slot * 2), 10).First(),
            Faction.OfPlayer
        );
        pawn.gender = Gender.Female;
        pawn.ageTracker.AgeBiologicalTicks = 10L * GenDate.TicksPerYear;
        return pawn;
    }

    internal static Pawn Wild(ManagerScene scene, int slot) =>
        scene.SpawnAnimal(Kind, scene.Cells(1, 1, 40 + (slot * 2), 14).First());

    internal static Designation Designate(ManagerScene scene, Pawn pawn, DesignationDef def)
    {
        var designation = new Designation(pawn, def);
        scene.Map.designationManager.AddDesignation(designation);
        return designation;
    }

    // PostMake

    /// <summary>
    /// Runs <paramref name="assertions"/> against a job made while the livestock defaults are
    /// <paramref name="defaults"/> plus <paramref name="overrideForKind"/> as the override for
    /// <paramref name="kind"/> (when given).
    /// </summary>
    private static void WithSettings(
        PawnKindSettings defaults,
        PawnKindSettings? overrideForKind,
        Action<ManagerJob_Livestock> assertions,
        PawnKindDef? kind = null
    )
    {
        kind ??= Kind;
        using var scene = new ManagerScene();
        var sceneDefaults = ManagerScene.DefaultSettings<ManagerDefaultSettings_Livestock>(
            "CM_LivestockManager"
        );
        sceneDefaults.defaults = defaults;
        sceneDefaults.overrides = overrideForKind is null ? [] : new() { [kind] = overrideForKind };
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = kind;
        job.PostMake();
        assertions(job);
    }

    // Muffalo cannot be trained; Husky can learn both tameness and obedience.
    private static readonly PawnKindDef TrainableKind = DefDatabase<PawnKindDef>.GetNamed("Husky");

    private static PawnKindSettings Configured(
        int countOffset,
        bool tameMore,
        TrainableDef target
    ) =>
        new()
        {
            DefaultCountTargets =
            [
                .. Utilities_Livestock.AgeSexArray.Select((_, i) => countOffset + i),
            ],
            DefaultTryTameMore = tameMore,
            DefaultTamePastTargets = tameMore,
            DefaultCullingStrategy = LivestockCullingStrategy.Release,
            DefaultCullTrained = tameMore,
            EnabledTrainingTargets = [target],
        };

    [Test]
    public static void PostMakeSeedsTheJobFromTheSharedDefaultsWithoutAnOverride()
    {
        var defaults = Configured(20, true, TrainableDefOf.Obedience);

        WithSettings(
            defaults,
            null,
            job =>
            {
                Expect.AreEqual(
                    string.Join(",", defaults.DefaultCountTargets),
                    string.Join(",", job.TriggerPawnKind.CountTargets)
                );
                Expect.IsTrue(job.TryTameMore);
                Expect.IsTrue(job.TamePastTargets);
                Expect.IsTrue(job.CullTrained);
                Expect.AreEqual(LivestockCullingStrategy.Release, job.CullingStrategy);
                Expect.IsTrue(job.Training[TrainableDefOf.Obedience]);
                Expect.IsTrue(job.Training[TrainableDefOf.Tameness]);
            },
            TrainableKind
        );
    }

    [Test]
    public static void PostMakePrefersTheOverrideForItsPawnKind()
    {
        var defaults = Configured(20, true, TrainableDefOf.Obedience);
        var @override = Configured(50, false, TrainableDefOf.Tameness);
        @override.DefaultCullingStrategy = LivestockCullingStrategy.Butcher;

        WithSettings(
            defaults,
            @override,
            job =>
            {
                Expect.AreEqual(
                    string.Join(",", @override.DefaultCountTargets),
                    string.Join(",", job.TriggerPawnKind.CountTargets)
                );
                Expect.IsFalse(job.TryTameMore);
                Expect.IsFalse(job.TamePastTargets);
                Expect.IsFalse(job.CullTrained);
                Expect.AreEqual(LivestockCullingStrategy.Butcher, job.CullingStrategy);
                Expect.IsTrue(job.Training[TrainableDefOf.Tameness]);
                Expect.IsFalse(job.Training[TrainableDefOf.Obedience]);
            },
            TrainableKind
        );
    }

    [Test]
    public static void PostMakeSeedsTheCullingExceptions()
    {
        var defaults = new PawnKindSettings
        {
            DefaultCullPregnant = true,
            DefaultCullBonded = true,
            DefaultAvoidCullingNamed = true,
            DefaultAvoidCullingMilkable = true,
            DefaultAvoidCullingMilkableThreshold = 0.25f,
            DefaultAvoidCullingShearable = true,
            DefaultAvoidCullingShearableThreshold = 0.4f,
        };

        WithSettings(
            defaults,
            null,
            job =>
            {
                Expect.IsTrue(job.CullPregnant);
                Expect.IsTrue(job.CullBonded);
                Expect.IsTrue(job.AvoidCullingNamed);
                Expect.IsTrue(job.AvoidCullingMilkable);
                Expect.AreEqual(0.25f, job.AvoidCullingMilkableThreshold);
                Expect.IsTrue(job.AvoidCullingShearable);
                Expect.AreEqual(0.4f, job.AvoidCullingShearableThreshold);
            }
        );
    }

    [Test]
    public static void PostMakeSeedsTheMeatSettings()
    {
        var defaults = new PawnKindSettings
        {
            DefaultCullingStrategy = LivestockCullingStrategy.Butcher,
            DefaultMeatMode = LivestockMeatMode.AlsoSlaughterForMeat,
            DefaultOverrideMeatTarget = true,
            DefaultMeatTargetCount = 321,
            DefaultMinimumCounts = [4, 3, 2, 1],
        };

        WithSettings(
            defaults,
            null,
            job =>
            {
                Expect.AreEqual(LivestockMeatMode.AlsoSlaughterForMeat, job.MeatMode);
                Expect.AreEqual(321, job.MeatThreshold.TargetCount);
                Expect.AreEqual("4,3,2,1", string.Join(",", job.MinimumCounts));
                Expect.ReferencesAreNotEqual(defaults.DefaultMinimumCounts, job.MinimumCounts);
            }
        );
    }

    [Test]
    public static void PostMakeKeepsTheGlobalMeatTargetWithoutTheOverride()
    {
        var defaults = new PawnKindSettings
        {
            DefaultMeatMode = LivestockMeatMode.OnlyWhenLowOnMeat,
            DefaultOverrideMeatTarget = false,
            DefaultMeatTargetCount = 321,
        };

        WithSettings(
            defaults,
            null,
            job =>
                Expect.AreEqual(
                    ColonyManagerReduxMod.Settings.DefaultTarget.TargetCount,
                    job.MeatThreshold.TargetCount
                )
        );
    }

    [Test]
    public static void PostMakePrefersTheOverridesMeatSettings()
    {
        var defaults = new PawnKindSettings { DefaultMeatMode = LivestockMeatMode.Off };
        var @override = new PawnKindSettings
        {
            DefaultMeatMode = LivestockMeatMode.OnlyWhenLowOnMeat,
            DefaultOverrideMeatTarget = true,
            DefaultMeatTargetCount = 77,
            DefaultMinimumCounts = [9, 8, 7, 6],
        };

        WithSettings(
            defaults,
            @override,
            job =>
            {
                Expect.AreEqual(LivestockMeatMode.OnlyWhenLowOnMeat, job.MeatMode);
                Expect.AreEqual(77, job.MeatThreshold.TargetCount);
                Expect.AreEqual("9,8,7,6", string.Join(",", job.MinimumCounts));
            }
        );
    }

    [Test]
    public static void CountTargetsAndDefaultCountTargetsHaveTheSameLength() =>
        WithSettings(
            new PawnKindSettings(),
            null,
            job =>
                Expect.AreEqual(
                    new PawnKindSettings().DefaultCountTargets.Length,
                    job.TriggerPawnKind.CountTargets.Length
                )
        );

    // CullingStrategyAction

    [Test]
    public static void CullingStrategyActionIsTheSameInstanceOnEveryRead()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);

        Expect.ReferencesAreEqual(job.CullingStrategyAction, job.CullingStrategyAction);
    }

    [Test]
    public static void CullingStrategyActionFollowsAStrategyChange()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var butcher = (DesignationCullingAction)job.CullingStrategyAction;
        Expect.AreEqual(DesignationDefOf.Slaughter, butcher.DesignationDef);

        job.CullingStrategy = LivestockCullingStrategy.Release;
        var release = (DesignationCullingAction)job.CullingStrategyAction;
        Expect.AreEqual(DesignationDefOf.ReleaseAnimalToWild, release.DesignationDef);

        job.CullingStrategy = LivestockCullingStrategy.Sterilize;
        Expect.IsTrue(job.CullingStrategyAction is SterilizeCullingAction);

        job.CullingStrategy = LivestockCullingStrategy.None;
        Expect.IsTrue(job.CullingStrategyAction is NoneCullingAction);

        job.CullingStrategy = LivestockCullingStrategy.Butcher;
        var butcherAgain = (DesignationCullingAction)job.CullingStrategyAction;
        Expect.AreEqual(DesignationDefOf.Slaughter, butcherAgain.DesignationDef);
    }

    // DesignationCullingAction

    [Test]
    public static void DesignationCullAddsATrackedGameDesignation()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var action = (DesignationCullingAction)job.CullingStrategyAction;

        Expect.IsFalse(action.IsAlreadyCulling(animal));
        action.Cull(animal);

        Expect.IsTrue(action.IsAlreadyCulling(animal));
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Slaughter)
        );
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void DesignationPeekReturnsAtMostTheRequestedCountNewestFirst()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animals = new[] { Tame(scene, 0), Tame(scene, 1), Tame(scene, 2) };
        var action = job.CullingStrategyAction;
        foreach (var animal in animals)
        {
            action.Cull(animal);
        }

        var two = action.PeekCullingToStop(TestAgeSex, 2);
        var many = action.PeekCullingToStop(TestAgeSex, 10);

        Expect.That(() => two.SequenceEqual([animals[2], animals[1]]));
        Expect.AreEqual(3, many.Count);
        Expect.IsEmpty(action.PeekCullingToStop(TestAgeSex, 0));
        Expect.IsEmpty(action.PeekCullingToStop(AgeAndSex.AdultMale, 3));
    }

    [Test]
    public static void DesignationStopCullingRemovesItAndASecondStopIsANoOp()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var other = Tame(scene, 1);
        var action = job.CullingStrategyAction;
        action.Cull(animal);
        action.Cull(other);

        _ = action.StopCulling(animal);
        _ = action.StopCulling(animal);

        Expect.IsFalse(action.IsAlreadyCulling(animal));
        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Slaughter)
        );
        Expect.IsTrue(action.IsAlreadyCulling(other));
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void DesignationActionRemovesAnimalsAndCountsOnlyItsOwnDesignation()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var action = job.CullingStrategyAction;

        action.Cull(animal);
        InvalidateCaches(scene.Manager);

        Expect.IsTrue(action.CullingRemovesAnimals);
        Expect.AreEqual(1, action.GetAlreadyCullingCountForAgeSex(TestAgeSex));
        Expect.AreEqual(0, action.GetAlreadyCulledForAgeSex(TestAgeSex));
    }

    // SterilizeCullingAction

    private static Bill_Medical OtherSurgeryBill() => new(RecipeDefOf.RemoveBodyPart, null);

    [Test]
    public static void SterilizeCullAddsASterilizeBill()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);
        var action = job.CullingStrategyAction;

        Expect.IsFalse(action.IsAlreadyCulling(animal));
        action.Cull(animal);

        Expect.IsTrue(action.IsAlreadyCulling(animal));
        Expect.IsFalse(action.IsAlreadyCulled(animal));
        Expect.IsFalse(action.CullingRemovesAnimals);
    }

    [Test]
    public static void SterilizeStopCullingRemovesOnlySterilizeBills()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);
        var action = job.CullingStrategyAction;
        action.Cull(animal);
        animal.health.surgeryBills.AddBill(OtherSurgeryBill());

        _ = action.StopCulling(animal);

        Expect.IsFalse(action.IsAlreadyCulling(animal));
        Expect.AreEqual(1, animal.health.surgeryBills.Bills.Count);
        Expect.AreEqual(
            RecipeDefOf.RemoveBodyPart,
            ((Bill_Medical)animal.health.surgeryBills.Bills[0]).recipe
        );
    }

    [Test]
    public static void SterilizeStopCullingWithoutABillLeavesOtherBillsAlone()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);
        animal.health.surgeryBills.AddBill(OtherSurgeryBill());

        _ = job.CullingStrategyAction.StopCulling(animal);

        Expect.AreEqual(1, animal.health.surgeryBills.Bills.Count);
    }

    [Test]
    public static void SterilizedAnimalCountsAsCulledNotCulling()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);
        var action = job.CullingStrategyAction;
        _ = animal.health.AddHediff(HediffDefOf.Sterilized);
        InvalidateCaches(scene.Manager);

        Expect.IsTrue(action.IsAlreadyCulled(animal));
        Expect.IsFalse(action.IsAlreadyCulling(animal));
        Expect.AreEqual(1, action.GetAlreadyCulledForAgeSex(TestAgeSex));
        Expect.AreEqual(0, action.GetAlreadyCullingCountForAgeSex(TestAgeSex));
    }

    [Test]
    public static void SterilizePeekReturnsOnlyAnimalsWithABillUpToTheCount()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animals = new[] { Tame(scene, 0), Tame(scene, 1), Tame(scene, 2) };
        var action = job.CullingStrategyAction;
        action.Cull(animals[0]);
        action.Cull(animals[2]);
        InvalidateCaches(scene.Manager);

        var peeked = action.PeekCullingToStop(TestAgeSex, 1);
        var all = action.PeekCullingToStop(TestAgeSex, 5);

        Expect.AreEqual(1, peeked.Count);
        Expect.AreEqual(2, all.Count);
        Expect.IsFalse(all.Contains(animals[1]));
        Expect.AreEqual(2, action.GetAlreadyCullingCountForAgeSex(TestAgeSex));
    }

    [Test]
    public static void SterilizeStopCullingKeepsABillTheJobDidNotAdd()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var animal = Tame(scene, 0);
        animal.health.surgeryBills.AddBill(new Bill_Medical(RecipeDefOf.Sterilize, null));

        _ = job.CullingStrategyAction.StopCulling(animal);

        Expect.AreEqual(1, animal.health.surgeryBills.Bills.Count);
    }

    [Test]
    public static void SterilizePeekSkipsAnimalsWhoseBillTheJobDidNotAdd()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.Sterilize);
        var external = Tame(scene, 0);
        var own = Tame(scene, 1);
        external.health.surgeryBills.AddBill(new Bill_Medical(RecipeDefOf.Sterilize, null));
        job.CullingStrategyAction.Cull(own);
        InvalidateCaches(scene.Manager);

        var peeked = job.CullingStrategyAction.PeekCullingToStop(TestAgeSex, 5);

        Expect.ReferencesAreEqual(own, peeked.Single());
    }

    // AddRelevantGameDesignations

    [Test]
    public static void AddRelevantGameDesignationsAdoptsOnlyThisKindsDesignations()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        job.TryTameMore = true;
        var slaughtered = Tame(scene, 0);
        var wild = Wild(scene, 0);
        var otherKind = scene.SpawnAnimal(
            PawnKindDef.Named("Alpaca"),
            scene.Cells(1, 1, 60, 10).First(),
            Faction.OfPlayer
        );
        var slaughter = Designate(scene, slaughtered, DesignationDefOf.Slaughter);
        var tame = Designate(scene, wild, DesignationDefOf.Tame);
        _ = Designate(scene, otherKind, DesignationDefOf.Slaughter);
        var log = ManagerScene.NewLog(job);

        ManagerScene.RunToCompletion(job.AddRelevantGameDesignations(log));

        var adopted = job.Designations;
        Expect.AreEqual(2, adopted.Count);
        Expect.IsTrue(adopted.Contains(slaughter));
        Expect.IsTrue(adopted.Contains(tame));
    }

    [Test]
    public static void AddRelevantGameDesignationsAdoptsEachDesignationOnlyOnce()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        _ = Designate(scene, Tame(scene, 0), DesignationDefOf.Slaughter);
        var log = ManagerScene.NewLog(job);

        ManagerScene.RunToCompletion(job.AddRelevantGameDesignations(log));
        ManagerScene.RunToCompletion(job.AddRelevantGameDesignations(log));

        Expect.AreEqual(1, job.Designations.Count);
        Expect.AreEqual(1, log.Details.Count());
    }

    [Test]
    public static void AddRelevantGameDesignationsLogsNothingWhenThereIsNothingToAdopt()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var log = ManagerScene.NewLog(job);

        ManagerScene.RunToCompletion(job.AddRelevantGameDesignations(log));

        Expect.IsEmpty(job.Designations);
        Expect.IsEmpty(log.Details);
    }

    [Test]
    public static void AddRelevantGameDesignationsSkipsTheCullingDesignationWhenNotCulling()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.None);
        _ = Designate(scene, Tame(scene, 0), DesignationDefOf.Slaughter);
        var log = ManagerScene.NewLog(job);

        ManagerScene.RunToCompletion(job.AddRelevantGameDesignations(log));

        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void AddRelevantGameDesignationsSkipsTheTamingDesignationWhenNotTaming()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        job.TryTameMore = false;
        _ = Designate(scene, Wild(scene, 0), DesignationDefOf.Tame);
        var log = ManagerScene.NewLog(job);

        ManagerScene.RunToCompletion(job.AddRelevantGameDesignations(log));

        Expect.IsEmpty(job.Designations);
    }

    // ForwardCompatibleButcherExcess

    private static ManagerJob_Livestock LoadWithButcherExcess(ManagerScene scene, string? value)
    {
        var job = NewJob(scene, LivestockCullingStrategy.Release);
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );
        const string anchor = "<cullingStrategy>Release</cullingStrategy>";
        Expect.IsTrue(
            xml.Contains(anchor, StringComparison.Ordinal),
            "The saved job has no cullingStrategy element."
        );
        if (value != null)
        {
            xml = xml.Replace(
                anchor,
                $"<butcherExcess>{value}</butcherExcess>{anchor}",
                StringComparison.Ordinal
            );
        }

        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));
        return (ManagerJob_Livestock)loaded.Jobs.Single();
    }

    [Test]
    public static void OldButcherExcessFalseLoadsAsNoCulling()
    {
        using var scene = new ManagerScene();

        var loaded = LoadWithButcherExcess(scene, "false");

        Expect.AreEqual(LivestockCullingStrategy.None, loaded.CullingStrategy);
        Expect.IsTrue(loaded.CullingStrategyAction is NoneCullingAction);
    }

    [Test]
    public static void OldButcherExcessTrueKeepsTheSavedStrategy()
    {
        using var scene = new ManagerScene();

        var loaded = LoadWithButcherExcess(scene, "true");

        Expect.AreEqual(LivestockCullingStrategy.Release, loaded.CullingStrategy);
    }

    [Test]
    public static void MissingButcherExcessKeepsTheSavedStrategy()
    {
        using var scene = new ManagerScene();

        var loaded = LoadWithButcherExcess(scene, null);

        Expect.AreEqual(LivestockCullingStrategy.Release, loaded.CullingStrategy);
    }

    // PlanMaster

    private static Pawn TameWithMaster(ManagerScene scene, int slot, Pawn master)
    {
        var animal = Tame(scene, slot);
        // The Master property only accepts pawns with the skill to train the animal.
        animal.playerSettings.master = master;
        return animal;
    }

    [Test]
    public static void PlanMasterPlansASpecificMasterTheAnimalDoesNotHave()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var colonist = scene.SpawnColonist(scene.Cells(1, 1, 40, 18).First());
        var data = new LivestockWorkData();

        job.PlanMaster(animal, MasterMode.Specific, colonist, data);

        Expect.AreEqual(1, data.MastersToSet.Count);
        Expect.ReferencesAreEqual(animal, data.MastersToSet[0].Animal);
        Expect.ReferencesAreEqual(colonist, data.MastersToSet[0].Master);
    }

    [Test]
    public static void PlanMasterPlansNothingWhenTheAnimalAlreadyHasTheSpecificMaster()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var colonist = scene.SpawnColonist(scene.Cells(1, 1, 40, 18).First());
        var animal = TameWithMaster(scene, 0, colonist);
        var data = new LivestockWorkData();

        job.PlanMaster(animal, MasterMode.Specific, colonist, data);

        Expect.IsEmpty(data.MastersToSet);
    }

    [Test]
    public static void PlanMasterPlansToClearTheMasterWhenNoSpecificMasterIsChosen()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var colonist = scene.SpawnColonist(scene.Cells(1, 1, 40, 18).First());
        var animal = TameWithMaster(scene, 0, colonist);
        var data = new LivestockWorkData();

        job.PlanMaster(animal, MasterMode.Specific, null, data);

        Expect.AreEqual(1, data.MastersToSet.Count);
        Expect.IsNull(data.MastersToSet[0].Master);
    }

    [Test]
    public static void PlanMasterPlansNothingWithNoSpecificMasterAndNoCurrentMaster()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var data = new LivestockWorkData();

        job.PlanMaster(animal, MasterMode.Specific, null, data);

        Expect.IsEmpty(data.MastersToSet);
    }

    [Test]
    public static void PlanMasterPlansNothingInManualMode()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var colonist = scene.SpawnColonist(scene.Cells(1, 1, 40, 18).First());
        var data = new LivestockWorkData();

        job.PlanMaster(animal, MasterMode.Manual, colonist, data);

        Expect.IsEmpty(data.MastersToSet);
    }

    // Meat target

    /// <summary>
    /// A job with <paramref name="animals"/> tame adult females, a target of
    /// <paramref name="target"/> and a minimum of <paramref name="minimum"/> for them, and
    /// <paramref name="storedMeat"/> counted by its meat threshold. Every other group's target is
    /// out of reach, so only adult females are culled.
    /// </summary>
    private static (ManagerJob_Livestock Job, Pawn[] Animals) MeatJob(
        ManagerScene scene,
        LivestockMeatMode mode,
        int animals,
        int target,
        int storedMeat,
        int meatTarget,
        int minimum = 0,
        LivestockCullingStrategy strategy = LivestockCullingStrategy.Butcher
    )
    {
        var job = NewJob(scene, strategy);
        var spawned = Enumerable.Range(0, animals).Select(i => Tame(scene, i)).ToArray();
        InvalidateCaches(scene.Manager);
        Expect.AreEqual(
            animals,
            Kind.GetTame(scene.Manager, TestAgeSex, includeGuests: false).Count(),
            "The map has tame adult female muffalo the test didn't spawn."
        );

        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            job.TriggerPawnKind.CountTargets[(int)ageSex] = 1000;
        }
        job.TriggerPawnKind.CountTargets[(int)TestAgeSex] = target;
        job.MinimumCounts[(int)TestAgeSex] = minimum;
        job.MeatMode = mode;
        job.MeatThreshold.TargetCount = meatTarget;
        job.MeatThreshold.TryCountCurrentItems = (out count, out thrown) =>
        {
            count = storedMeat;
            thrown = null;
            return true;
        };
        return (job, spawned);
    }

    private static LivestockWorkData PlanCulling(ManagerJob_Livestock job)
    {
        var data = new LivestockWorkData();
        ManagerScene.RunToCompletion(
            job.PlanCullingJobs(ManagerScene.NewLog(job), job.CullingStrategyAction, data)
        );
        return data;
    }

    [Test]
    public static void OnlyWhenLowOnMeatCullsNothingWithEnoughStoredMeat()
    {
        using var scene = new ManagerScene();
        var (job, _) = MeatJob(scene, LivestockMeatMode.OnlyWhenLowOnMeat, 3, 1, 100, 100);

        Expect.IsEmpty(PlanCulling(job).AnimalsToCull);
    }

    [Test]
    public static void OnlyWhenLowOnMeatCullsOnlyAsManyAsTheMeatShortfallNeeds()
    {
        using var scene = new ManagerScene();
        var (job, _) = MeatJob(scene, LivestockMeatMode.OnlyWhenLowOnMeat, 3, 1, 0, 1);

        Expect.AreEqual(1, PlanCulling(job).AnimalsToCull.Count);
    }

    [Test]
    public static void OffCullsTheExcessWithEnoughStoredMeat()
    {
        using var scene = new ManagerScene();
        var (job, _) = MeatJob(scene, LivestockMeatMode.Off, 3, 1, 100, 100);

        Expect.AreEqual(2, PlanCulling(job).AnimalsToCull.Count);
    }

    [Test]
    public static void AlsoSlaughterForMeatCullsBelowTheTargetDownToTheMinimum()
    {
        using var scene = new ManagerScene();
        var (job, _) = MeatJob(
            scene,
            LivestockMeatMode.AlsoSlaughterForMeat,
            3,
            3,
            0,
            1_000_000,
            minimum: 1
        );

        var data = PlanCulling(job);

        Expect.AreEqual(2, data.AnimalsToCull.Count);
        Expect.IsEmpty(data.CullingsToStop);
    }

    [Test]
    public static void TheMeatModeIsIgnoredWhenNotButchering()
    {
        using var scene = new ManagerScene();
        var (job, _) = MeatJob(
            scene,
            LivestockMeatMode.AlsoSlaughterForMeat,
            3,
            3,
            0,
            1_000_000,
            minimum: 1,
            strategy: LivestockCullingStrategy.Release
        );

        Expect.IsEmpty(PlanCulling(job).AnimalsToCull);
    }

    [Test]
    public static void MeatInAnimalsMarkedForSlaughterCountsTowardsTheMeatTarget()
    {
        using var scene = new ManagerScene();
        var (job, animals) = MeatJob(scene, LivestockMeatMode.AlsoSlaughterForMeat, 3, 3, 0, 1);
        job.MeatThreshold.TargetCount = animals[0].EstimatedMeatCount();
        job.CullingStrategyAction.Cull(animals[0]);

        var data = PlanCulling(job);

        Expect.IsEmpty(data.AnimalsToCull);
        Expect.IsEmpty(data.CullingsToStop);
    }

    [Test]
    public static void SlaughterBelowTheTargetIsStoppedOnceStoredMeatAloneMeetsTheMeatTarget()
    {
        using var scene = new ManagerScene();
        var (job, animals) = MeatJob(scene, LivestockMeatMode.AlsoSlaughterForMeat, 3, 3, 100, 100);
        job.CullingStrategyAction.Cull(animals[0]);

        var data = PlanCulling(job);

        Expect.AreEqual(1, data.CullingsToStop.Count);
        Expect.ReferencesAreEqual(animals[0], data.CullingsToStop[0].Animal);
    }

    [Test]
    public static void MeatInCorpsesOfTheseAnimalsCountsTowardsTheMeatTarget()
    {
        using var scene = new ManagerScene();
        var (job, _) = MeatJob(scene, LivestockMeatMode.OnlyWhenLowOnMeat, 3, 1, 0, 1);
        var corpse = scene.SpawnCorpse(Kind, scene.Cells(1, 1, 40, 18).First());
        corpse.SetForbidden(false);

        Expect.IsEmpty(PlanCulling(job).AnimalsToCull);
    }

    [Test]
    public static void MeatInCorpsesOfOtherAnimalsDoesNotCount()
    {
        using var scene = new ManagerScene();
        var (job, _) = MeatJob(scene, LivestockMeatMode.OnlyWhenLowOnMeat, 3, 1, 0, 1);
        var corpse = scene.SpawnCorpse(
            PawnKindDef.Named("Alpaca"),
            scene.Cells(1, 1, 40, 18).First()
        );
        corpse.SetForbidden(false);

        Expect.AreEqual(1, PlanCulling(job).AnimalsToCull.Count);
    }

    private static string SaveJob(ManagerScene scene, ManagerJob_Livestock job) =>
        ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );

    private static ManagerJob_Livestock LoadJob(ManagerScene scene, string xml)
    {
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));
        return (ManagerJob_Livestock)loaded.Jobs.Single();
    }

    private static void ExpectMeatThresholdIsConfigured(Trigger_Threshold threshold)
    {
        Expect.That(() => threshold.SupportedOps.SequenceEqual([Trigger_Threshold.Ops.LowerThan]));
        Expect.IsTrue(threshold.ParentFilter.Allows(Kind.RaceProps.meatDef));
        Expect.IsFalse(threshold.ParentFilter.Allows(ThingDefOf.Steel));
    }

    [Test]
    public static void MeatSettingsSurviveASaveAndLoad()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        job.MeatMode = LivestockMeatMode.AlsoSlaughterForMeat;
        job.MinimumCounts = [3, 2, 1, 4];
        job.MeatThreshold.TargetCount = 123;
        job.MeatThreshold.ThresholdFilter.SetAllow(Kind.RaceProps.meatDef, false);

        var loaded = LoadJob(scene, SaveJob(scene, job));

        Expect.AreEqual(LivestockMeatMode.AlsoSlaughterForMeat, loaded.MeatMode);
        Expect.That(() => loaded.MinimumCounts.SequenceEqual([3, 2, 1, 4]));
        Expect.AreEqual(123, loaded.MeatThreshold.TargetCount);
        Expect.IsFalse(loaded.MeatThreshold.ThresholdFilter.Allows(Kind.RaceProps.meatDef));
        ExpectMeatThresholdIsConfigured(loaded.MeatThreshold);
    }

    [Test]
    public static void ASaveWithoutMeatSettingsLoadsTheDefaults()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        job.MeatMode = LivestockMeatMode.AlsoSlaughterForMeat;
        job.MinimumCounts = [3, 2, 1, 4];
        var xml = SaveJob(scene, job);
        foreach (
            var pattern in new[]
            {
                @"<meatThreshold>[\s\S]*?</meatThreshold>",
                @"<meatMode>\w+</meatMode>",
                @"<(\w+MinimumCount)>\d+</\1>",
            }
        )
        {
            Expect.IsTrue(
                Regex.IsMatch(xml, pattern),
                $"The saved job has no match for {pattern}."
            );
            xml = Regex.Replace(xml, pattern, "");
        }

        var loaded = LoadJob(scene, xml);

        Expect.AreEqual(LivestockMeatMode.Off, loaded.MeatMode);
        Expect.That(() => loaded.MinimumCounts.SequenceEqual(DefaultMinimumCounts));
        Expect.IsTrue(loaded.MeatThreshold.ThresholdFilter.Allows(Kind.RaceProps.meatDef));
        Expect.IsFalse(loaded.MeatThreshold.ThresholdFilter.Allows(ThingDefOf.Meat_Human));
        ExpectMeatThresholdIsConfigured(loaded.MeatThreshold);
    }
}
