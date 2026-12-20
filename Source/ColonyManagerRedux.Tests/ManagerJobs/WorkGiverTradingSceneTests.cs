// WorkGiverTradingSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using Verse.AI;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="WorkGiver_Trading"/> against a real comms console, orbital trader and colonists.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class WorkGiverTradingSceneTests
{
    private static readonly WorkGiver_Trading Giver = new();

    // The colony has silver to spend and the trader stocks steel the job wants more of.
    private static TradeShip ShipWithSomethingToBuy(TradeScene scene)
    {
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 200));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        return ship;
    }

    [Test]
    public static void EligiblePawnAndOpenTradeOpportunityGivesWorkAtTheConsole()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);

        var hasJob = Giver.HasJobOnThing(scene.Negotiator, scene.Console);
        Expect.IsTrue(hasJob, hasJob ? "" : WhyTheConsoleGivesNoWork(scene));

        var job = Giver.JobOnThing(scene.Negotiator, scene.Console);
        Expect.AreEqual(TradingJobDefOf.CMR_TradeWithVisitor, job.def);
        Expect.ReferencesAreEqual(scene.Console, job.targetA.Thing);
    }

    [Test]
    public static void PotentialWorkThingsIncludeTheConsoleWhenThereIsAnOpportunity()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);

        var listed = Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(scene.Console);
        Expect.IsTrue(listed, listed ? "" : WhyTheConsoleGivesNoWork(scene));
    }

    // A colonist can't know what a trader has before talking to them.
    [Test]
    public static void OrbitalTraderWithNothingToTradeStillGivesWork()
    {
        using var scene = new TradeScene();
        _ = scene.AddTradeShip((ThingDefOf.WoodLog, 200));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        var givesWork = GivesWork(scene, scene.Console);
        Expect.IsTrue(givesWork, givesWork ? "" : WhyTheConsoleGivesNoWork(scene));
    }

    // Each condition WorkGiver_Trading.HasJobOnThing and PotentialWorkThingsGlobal check for a
    // comms console, and each passing ship's part in ShouldCallAnyShip.
    private static string WhyTheConsoleGivesNoWork(TradeScene scene)
    {
        var pawn = scene.Negotiator;
        var console = scene.Console;
        var map = scene.Map;
        if (WorkGiver_Trading.ActiveJob(map) is not { } job)
        {
            return "The map has no trading job that isn't suspended.";
        }

        var conditions = map.gameConditionManager.ActiveConditions.Select(c => c.def.defName);
        var lines = new List<string>
        {
            $"Job: is the scene's={ReferenceEquals(job, scene.Job)}, "
                + $"trading jobs on the map={Manager.For(map).JobTracker.JobsOfType<ManagerJob_Trading>().Count()}, "
                + $"buy entries={job.BuyEntries.Count}, excludes impaired pawns={job.ExcludeImpairedPawns}",
            $"Orbital trade integration: {OrbitalTradeIntegration.Current.GetType().Name}",
            $"Map: electricity disabled={map.gameConditionManager.ElectricityDisabled(map)}, "
                + $"game conditions=[{string.Join(", ", conditions)}]",
            $"Negotiator {pawn}: impaired={ManagerJob_Trading.IsTradingAbilityImpaired(pawn)}, "
                + $"dead={pawn.Dead}, downed={pawn.Downed}, burning={pawn.IsBurning()}, "
                + $"can reach console={pawn.CanReach(console, PathEndMode.InteractionCell, Danger.Some)}, "
                + $"can reserve console={pawn.CanReserve(console)}, "
                + $"console reserved by={pawn.Map.reservationManager.FirstRespectedReserver(console, pawn)?.ToString() ?? "nobody"}",
            $"Console: can use comms now={console.CanUseCommsNow}, "
                + $"power on={console.GetComp<CompPowerTrader>().PowerOn}, "
                + $"burning={console.IsBurning()}, spawned={console.Spawned}, faction={console.Faction}, "
                + $"listed as a colony building={map.listerBuildings.AllBuildingsColonistOfClass<Building_CommsConsole>().Contains(console)}",
        };
        var ships = scene.Map.passingShipManager.passingShips;
        if (ships.Count == 0)
        {
            lines.Add("No ships are passing.");
        }
        foreach (var ship in ships)
        {
            if (ship is not TradeShip tradeShip)
            {
                lines.Add(
                    $"Passing ship {ship.GetType().Name} '{ship.FullTitle}' isn't a trade ship"
                );
                continue;
            }
            var canTradeWith = pawn.CanTradeWith(tradeShip.Faction, tradeShip.TraderKind);
            lines.Add(
                $"Trade ship '{tradeShip.FullTitle}' ({tradeShip.TraderKind.defName}): "
                    + $"can trade now={tradeShip.CanTradeNow}, "
                    + $"suppressed={job.IsSuppressed(tradeShip)}, "
                    + $"refusing comms={job.IsRefusingComms(tradeShip)}, "
                    + $"integration will trade={OrbitalTradeIntegration.Current.WillTrade(tradeShip)}, "
                    + $"currency={tradeShip.TradeCurrency}, "
                    + $"negotiator may trade with it={canTradeWith.Accepted} ('{canTradeWith.Reason}'), "
                    + $"deals in wanted goods={job.DealsInWantedGoods(tradeShip.TraderKind)}"
            );
        }
        return string.Join("\n", lines);
    }

    [Test]
    public static void JobWithoutEntriesGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 200));
        var trader = VisitingTrader(scene);

        Expect.IsFalse(GivesWork(scene, scene.Console));
        Expect.IsFalse(GivesWork(scene, trader));
    }

    [Test]
    public static void NoTraderInOrbitGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
    }

    [Test]
    public static void DepartedTraderGivesNoWork()
    {
        using var scene = new TradeScene();
        var ship = ShipWithSomethingToBuy(scene);

        ship.Depart();

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
    }

    [Test]
    public static void SuppressedTraderGivesNoWork()
    {
        using var scene = new TradeScene();
        var ship = ShipWithSomethingToBuy(scene);

        scene.Job.MarkSuppressed(ship);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void UnpoweredConsoleGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);

        scene.Console.GetComp<CompPowerTrader>().PowerOn = false;

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void NoTradingJobGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);

        scene.Scene.Manager.JobTracker.Delete(scene.Job);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void SuspendedTradingJobGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        var trader = VisitingTrader(scene);

        scene.Job.IsSuspended = true;

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, trader));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void SuspendedTradingJobMakesNoTrade()
    {
        using var scene = new TradeScene();
        var ship = ShipWithSomethingToBuy(scene);
        var trader = VisitingTrader(scene);
        scene.Job.Mode = TradeMode.AutoTrade;

        scene.Job.IsSuspended = true;
        foreach (var target in new Thing[] { scene.Console, trader })
        {
            var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, target);
            ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();
        }

        Expect.AreEqual(200, SteelHeld(ship));
        Expect.AreEqual(200, SteelHeld(trader));
        Expect.IsFalse(scene.Job.IsSuppressed(ship));
        Expect.IsFalse(scene.Job.IsSuppressed(trader));
    }

    [Test]
    public static void SuspendingTheTradingJobEndsATradeInProgress()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        var trader = VisitingTrader(scene);

        foreach (var target in new Thing[] { scene.Console, trader })
        {
            scene.Job.IsSuspended = false;
            scene.Negotiator.jobs.StartJob(
                JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, target),
                JobCondition.InterruptForced
            );
            scene.Negotiator.jobs.curDriver.DriverTick();
            Expect.AreEqual(
                TradingJobDefOf.CMR_TradeWithVisitor,
                scene.Negotiator.CurJobDef,
                "The trade ended before the job was suspended."
            );

            scene.Job.IsSuspended = true;
            scene.Negotiator.jobs.curDriver.DriverTick();

            Expect.AreNotEqual(TradingJobDefOf.CMR_TradeWithVisitor, scene.Negotiator.CurJobDef);
        }
    }

    private static int SteelHeld(ITrader trader) =>
        trader.Goods.Where(t => t.def == ThingDefOf.Steel).Sum(t => t.stackCount);

    [Test]
    public static void ImpairedPawnIsExcludedWhenTheSettingIsOn()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        TradeScene.Impair(scene.Negotiator);
        scene.Job.ExcludeImpairedPawns = true;

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void ImpairedPawnIsAllowedWhenTheSettingIsOff()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        TradeScene.Impair(scene.Negotiator);
        scene.Job.ExcludeImpairedPawns = false;

        Expect.IsTrue(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsTrue(Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(scene.Console));
    }

    [Test]
    public static void DownedPawnGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        scene.Job.ExcludeImpairedPawns = false;
        _ = scene.Negotiator.health.AddHediff(HediffDefOf.Anesthetic);
        Expect.IsTrue(scene.Negotiator.Downed, "The anesthetic did not down the pawn.");

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
    }

    [Test]
    public static void OnlyConsolesAndTradersAreValidTargets()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        var colonist = scene.Scene.SpawnColonist(scene.Scene.Cells(1, 1, 33, 4).First());

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Beacon));
        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, colonist));
    }

    // Visiting traders

    private static Pawn VisitingTrader(TradeScene scene) =>
        scene.AddCaravanTrader(travelling: false, (ThingDefOf.Steel, 200));

    [Test]
    public static void ArrivedVisitingTraderWithAnOpportunityGivesWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        var trader = VisitingTrader(scene);

        Expect.IsTrue(Giver.HasJobOnThing(scene.Negotiator, trader));
        Expect.IsTrue(Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(trader));
    }

    [Test]
    public static void SuppressedOrDismissedVisitingTraderGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        var suppressed = VisitingTrader(scene);
        var dismissed = VisitingTrader(scene);
        scene.Job.MarkSuppressed(suppressed);
        dismissed.mindState.traderDismissed = true;

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, suppressed));
        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, dismissed));
    }

    [Test]
    public static void VisitingTraderWithNothingToTradeStillGivesWork()
    {
        using var scene = new TradeScene();
        var trader = scene.AddCaravanTrader(travelling: false, (ThingDefOf.Cloth, 200));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        Expect.IsTrue(GivesWork(scene, trader));
    }

    private static bool GivesWork(TradeScene scene, Thing target)
    {
        var givesWork = Giver.HasJobOnThing(scene.Negotiator, target);
        Expect.AreEqual(
            givesWork,
            Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(target)
        );
        return givesWork;
    }

    // Kinds of traders

    [Test]
    public static void OrbitalTraderOfAKindThatNeverSellsWhatIsWantedGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = scene.AddTradeShipOfKind("Orbital_PirateMerchant", (ThingDefOf.Chemfuel, 50));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        Expect.IsFalse(GivesWork(scene, scene.Console));

        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 10);

        Expect.IsTrue(GivesWork(scene, scene.Console));
    }

    [Test]
    public static void VisitingTraderOfAKindThatNeverSellsWhatIsWantedGivesNoWork()
    {
        using var scene = new TradeScene();
        var trader = scene.AddCaravanTraderOfKind(
            "Caravan_Neolithic_Slaver",
            (ThingDefOf.MedicineHerbal, 10)
        );
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        Expect.IsFalse(GivesWork(scene, trader));

        _ = scene.WantToBuy(ThingDefOf.MedicineHerbal, 100);

        Expect.IsTrue(GivesWork(scene, trader));
    }

    [Test]
    public static void ATraderThatOnlyBuysSomethingIsOnlyOfInterestForSellingIt()
    {
        using var scene = new TradeScene();
        var kind = DefDatabase<TraderKindDef>.GetNamed("Orbital_PirateMerchant");
        Expect.IsTrue(kind.WillTrade(ThingDefOf.Gold));
        _ = scene.WantToBuy(ThingDefOf.Gold, 100);

        Expect.IsFalse(scene.Job.DealsInWantedGoods(kind));

        _ = scene.WantToSell(ThingDefOf.Gold, 200);

        Expect.IsTrue(scene.Job.DealsInWantedGoods(kind));
    }

    [Test]
    public static void ATraderIsOfInterestWhenItDealsInPartOfACategory()
    {
        using var scene = new TradeScene();
        var kind = DefDatabase<TraderKindDef>.GetNamed("Orbital_BulkGoods");
        scene.Job.BuyEntries.Add(new(ThingCategoryDefOf.Weapons, TradeDirection.Buy));
        Expect.IsFalse(scene.Job.DealsInWantedGoods(kind));

        scene.Job.BuyEntries.Clear();
        scene.Job.BuyEntries.Add(new(ThingCategoryDefOf.Apparel, TradeDirection.Buy));

        Expect.IsTrue(scene.Job.DealsInWantedGoods(kind));
    }

    private sealed class CountingStockGenerator : StockGenerator
    {
        public int Calls { get; private set; }

        public override IEnumerable<Thing> GenerateThings(
            RimWorld.Planet.PlanetTile forTile,
            Faction? faction = null
        ) => [];

        public override bool HandlesThingDef(ThingDef thingDef)
        {
            Calls++;
            return false;
        }
    }

    [Test]
    public static void ATraderKindIsOnlyCheckedAgainOnceWhatTheEntriesCoverChanges()
    {
        using var scene = new TradeScene();
        var generator = new CountingStockGenerator();
        var kind = new TraderKindDef
        {
            defName = "CMR_TestCountingTraderKind",
            stockGenerators = [generator],
        };
        var entry = scene.WantToBuy(ThingDefOf.Steel, 100);
        _ = scene.Job.DealsInWantedGoods(kind);
        var calls = generator.Calls;
        Expect.IsTrue(calls > 0);

        _ = scene.Job.DealsInWantedGoods(kind);
        entry.Count = 200;
        _ = scene.Job.DealsInWantedGoods(kind);
        Expect.AreEqual(calls, generator.Calls);

        entry.Thing = ThingDefOf.Plasteel;
        _ = scene.Job.DealsInWantedGoods(kind);
        Expect.IsTrue(generator.Calls > calls);
    }

    [Test]
    public static void ScanEvaluatesShipsOnceHoweverManyConsolesThereAre()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = ShipWithSomethingToBuy(scene);
        var otherConsole = (Building_CommsConsole)
            scene.Scene.SpawnBuilding(
                ThingDefOf.CommsConsole,
                scene.Scene.Cells(1, 1, 36, 10).First()
            );
        otherConsole.GetComp<CompPowerTrader>().PowerOn = true;

        var targets = Giver.PotentialWorkThingsGlobal(scene.Negotiator).ToList();

        Expect.IsTrue(targets.Contains(scene.Console));
        Expect.IsTrue(targets.Contains(otherConsole));
        Expect.AreEqual(1, integration.WillTradeCalls);
    }
}
