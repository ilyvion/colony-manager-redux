// TradeCullingSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Culling livestock by trade: Livestock jobs mark animals, and the map's Trading job sells
/// exactly those.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TradeCullingSceneTests
{
    private static readonly PawnKindDef Kind = PawnKindDefOf.Muffalo;

    private static ManagerJob_Livestock AddLivestockJob(
        ManagerScene scene,
        LivestockCullingStrategy strategy = LivestockCullingStrategy.Trade
    )
    {
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = Kind;
        job.CullingStrategy = strategy;
        scene.OnDispose(() => ManagerJobLivestockSceneTests.InvalidateCaches(scene.Manager));
        return job;
    }

    private static Pawn[] SpawnMuffalo(ManagerScene scene, int count, Faction? faction) =>
        [
            .. Enumerable
                .Range(0, count)
                .Select(i =>
                {
                    var animal = scene.SpawnAnimal(
                        Kind,
                        scene.Cells(1, 1, 40 + (i * 2), 14).First(),
                        faction
                    );
                    animal.gender = Gender.Female;
                    animal.ageTracker.AgeBiologicalTicks = 10L * GenDate.TicksPerYear;
                    return animal;
                }),
        ];

    private static Pawn[] Herd(ManagerScene scene, int count) =>
        SpawnMuffalo(scene, count, Faction.OfPlayer);

    private static void MarkForTrade(ManagerScene scene, params Pawn[] animals)
    {
        foreach (var animal in animals)
        {
            scene.Map.designationManager.AddDesignation(
                new Designation(animal, ManagerDesignationDefOf.CMR_TradeAnimal)
            );
        }
    }

    private static void Trade(TradeScene scene)
    {
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, scene.Console);
        ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();
    }

    private static int Planned(TradeScene scene, ITrader trader) =>
        scene.Job.ComputeDesiredTrade(trader, scene.Negotiator).Sum(t => t.SignedCount);

    // Marking

    [Test]
    public static void CullingMarksTheAnimalAndStoppingRemovesTheMark()
    {
        using var scene = new ManagerScene();
        var action = AddLivestockJob(scene).CullingStrategyAction;
        var animal = Herd(scene, 1)[0];

        action.Cull(animal);

        Expect.IsTrue(action is TradeCullingAction);
        Expect.IsTrue(action.IsAlreadyCulling(animal));
        Expect.IsTrue(action.CullingRemovesAnimals);
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(
                animal,
                ManagerDesignationDefOf.CMR_TradeAnimal
            )
        );

        _ = action.StopCulling(animal);

        Expect.IsFalse(action.IsAlreadyCulling(animal));
    }

    [Test]
    public static void OnlyAMarkedAnimalsInspectTextSaysItIsMarked()
    {
        using var scene = new ManagerScene();
        var action = AddLivestockJob(scene).CullingStrategyAction;
        var animal = Herd(scene, 1)[0];
        var line = "ColonyManagerRedux.Livestock.MarkedForTrade".Translate().ToString();
        var unmarked = animal.GetInspectString();
        Expect.IsFalse(
            unmarked.EndsWith(line, StringComparison.Ordinal),
            "An unmarked animal says it is marked."
        );

        action.Cull(animal);
        Expect.AreEqual($"{unmarked}\n{line}", animal.GetInspectString());

        _ = action.StopCulling(animal);
        Expect.AreEqual(unmarked, animal.GetInspectString());
    }

    [Test]
    public static void RunningTheJobMarksTheExcessAndCreatesTheTradingJob()
    {
        using var scene = new ManagerScene();
        _ = scene.SpawnManagingColonist(scene.Cells(1, 1, 30, 4).First());
        var job = AddLivestockJob(scene);
        var animals = Herd(scene, 3);
        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            job.TriggerPawnKind.CountTargets[(int)ageSex] = 1;
        }
        ManagerJobLivestockSceneTests.InvalidateCaches(scene.Manager);

        scene.RunJob(job);

        Expect.AreEqual(2, animals.Count(job.CullingStrategyAction.IsAlreadyCulling));
        var tradingJob = ManagerJob_Trading.For(scene.Manager);
        Expect.IsNotNull(tradingJob);
        Expect.IsTrue(tradingJob?.IsManaged ?? false);
        Expect.IsFalse(tradingJob?.IsUnusedAutoCreatedJob ?? true);
    }

    [Test]
    public static void RunningAJobThatCullsAnotherWayCreatesNoTradingJob()
    {
        using var scene = new ManagerScene();
        var job = AddLivestockJob(scene, LivestockCullingStrategy.Butcher);

        scene.RunJob(job);

        Expect.IsNull(ManagerJob_Trading.For(scene.Manager));
    }

    [Test]
    public static void ADisabledTradingManagerCreatesNoJobAndIsReported()
    {
        using var scene = new ManagerScene();
        var job = AddLivestockJob(scene);
        Expect.IsTrue(job.CurrentTradeCullingBlocker is null);

        // The scene restores the disabled managers on dispose.
        _ = ColonyManagerReduxMod.Settings.DisabledManagers.Add(ManagerDefOf.CM_TradingManager);
        scene.RunJob(job);

        Expect.IsNull(ManagerJob_Trading.For(scene.Manager));
        Expect.AreEqual(TradeCullingBlocker.TradingManagerDisabled, job.CurrentTradeCullingBlocker);
    }

    [Test]
    public static void ASuspendedTradingJobIsReportedOnlyWhenCullingByTrade()
    {
        using var scene = new ManagerScene();
        var job = AddLivestockJob(scene);
        var tradingJob = ManagerJob_Trading.GetOrCreateFor(scene.Manager);
        Expect.IsTrue(job.CurrentTradeCullingBlocker is null);

        tradingJob.IsSuspended = true;
        Expect.AreEqual(TradeCullingBlocker.TradingJobSuspended, job.CurrentTradeCullingBlocker);

        job.CullingStrategy = LivestockCullingStrategy.Butcher;
        Expect.IsTrue(job.CurrentTradeCullingBlocker is null);
    }

    [Test]
    public static void ATradingJobIsInUseWhileLivestockIsCulledByTrade()
    {
        using var scene = new ManagerScene();
        var job = AddLivestockJob(scene, LivestockCullingStrategy.Butcher);
        var tradingJob = ManagerJob_Trading.GetOrCreateFor(scene.Manager);
        Expect.IsTrue(tradingJob.IsUnusedAutoCreatedJob);

        job.CullingStrategy = LivestockCullingStrategy.Trade;

        Expect.IsFalse(tradingJob.IsUnusedAutoCreatedJob);
        Expect.ReferencesAreEqual(tradingJob, ManagerJob_Trading.GetOrCreateFor(scene.Manager));
    }

    // Selling

    [Test]
    public static void AutoTradeSellsExactlyTheMarkedAnimalsWithoutAnEntry()
    {
        using var scene = new TradeScene();
        var animals = Herd(scene.Scene, 3);
        MarkForTrade(scene.Scene, animals[2]);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));

        Trade(scene);

        Expect.IsTrue(ship.Goods.Contains(animals[2]), "The marked animal was not sold.");
        Expect.IsTrue(animals[0].Spawned && animals[1].Spawned, "An unmarked animal was sold.");
    }

    [Test]
    public static void MarkedAnimalsAreSoldOutsideTheStockArea()
    {
        using var scene = new TradeScene();
        var animals = Herd(scene.Scene, 3);
        MarkForTrade(scene.Scene, animals[0]);
        scene.Job.StockArea = scene.Scene.AddArea(
            "CMRTest-stock",
            [animals[1].Position, animals[2].Position]
        );
        var entry = scene.WantToSell(Kind.race, 2);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));

        Expect.AreEqual(1, Planned(scene, ship));

        // The marked animal isn't part of the entry's stock, so it doesn't use up its surplus.
        entry.Count = 1;
        Expect.AreEqual(2, Planned(scene, ship));

        entry.Count = 2;
        Trade(scene);

        Expect.IsTrue(ship.Goods.Contains(animals[0]), "The marked animal was not sold.");
        Expect.IsTrue(animals[1].Spawned && animals[2].Spawned, "An unmarked animal was sold.");
    }

    [Test]
    public static void ASellEntryCountsMarkedAnimalsAsPartOfItsSurplus()
    {
        using var scene = new TradeScene();
        MarkForTrade(scene.Scene, [.. Herd(scene.Scene, 4).Take(2)]);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        var entry = scene.WantToSell(Kind.race, 3);

        Expect.AreEqual(2, Planned(scene, ship));

        entry.Count = 1;
        Expect.AreEqual(3, Planned(scene, ship));
    }

    [Test]
    public static void OnlyTradersThatBuyTheMarkedAnimalsAreApproached()
    {
        using var scene = new TradeScene();
        var animal = Herd(scene.Scene, 1)[0];
        var buyer = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        var other = scene.AddTradeShipOfKind("Orbital_CombatSupplier", (ThingDefOf.Silver, 5000));
        Expect.IsFalse(scene.Job.ShouldApproach(scene.Negotiator, buyer), "Nothing is marked.");

        MarkForTrade(scene.Scene, animal);

        Expect.IsTrue(scene.Job.ShouldApproach(scene.Negotiator, buyer));
        Expect.IsFalse(scene.Job.ShouldApproach(scene.Negotiator, other));
        Expect.AreEqual(0, Planned(scene, other));
    }

    [Test]
    public static void MarkedAnimalsThatAreNotTheColonysToSellAreLeftOut()
    {
        using var scene = new TradeScene();
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        var wild = SpawnMuffalo(scene.Scene, 1, faction: null)[0];
        MarkForTrade(scene.Scene, wild);
        Expect.AreEqual(0, Planned(scene, ship), "A wild animal is being sold.");

        wild.SetFaction(Faction.OfPlayer);
        MarkForTradeIfUnmarked(scene.Scene, wild);
        Expect.AreEqual(1, Planned(scene, ship));

        scene.FormCaravan(wild);
        Expect.AreEqual(0, Planned(scene, ship), "An animal leaving with a caravan is being sold.");
    }

    // Changing an animal's faction can clear its designations.
    private static void MarkForTradeIfUnmarked(ManagerScene scene, Pawn animal)
    {
        if (
            scene.Map.designationManager.DesignationOn(
                animal,
                ManagerDesignationDefOf.CMR_TradeAnimal
            ) == null
        )
        {
            MarkForTrade(scene, animal);
        }
    }
}
