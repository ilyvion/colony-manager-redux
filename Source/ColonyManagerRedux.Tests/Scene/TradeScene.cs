// TradeScene.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using Verse.AI.Group;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Shared, disposable scene for trading tests: a <see cref="ManagerJob_Trading"/> job, a capable
/// negotiator, a powered comms console and orbital trade beacon, colony silver in a stockpile
/// next to the beacon, and orbital traders. Everything is undone in <see cref="Dispose"/>, since
/// all <c>Playing</c> fixtures share one map.
/// </summary>
internal sealed class TradeScene : IDisposable
{
    private readonly List<TradeShip> _ships = [];
    private readonly List<Lord> _lords = [];
    private readonly HashSet<Window> _windowsBefore;
    private readonly HashSet<Thing> _skyfallersBefore;

    public Map Map => Scene.Map;
    public ManagerScene Scene { get; }
    public ManagerJob_Trading Job { get; }
    public Pawn Negotiator { get; }
    public Building_CommsConsole Console { get; }
    public Building_OrbitalTradeBeacon Beacon { get; }

    /// <summary>Cells next to the beacon, inside its trade range.</summary>
    public List<IntVec3> StockCells { get; }

    public TradeScene()
    {
        Scene = new ManagerScene();
        _windowsBefore = [.. Find.WindowStack.Windows];
        _skyfallersBefore = [.. SkyfallersOnMap()];

        Job = Scene.AddJob<ManagerJob_Trading>("CM_TradingManager");
        Job.Mode = TradeMode.AutoTrade;
        Job.ExcludeImpairedPawns = true;
        Job.ReserveSilver = 0;

        Negotiator = SpawnCapableColonist(Scene.Cells(1, 1, 30, 4).First());

        Console = (Building_CommsConsole)
            Scene.SpawnBuilding(ThingDefOf.CommsConsole, Scene.Cells(1, 1, 30, 10).First());
        Console.GetComp<CompPowerTrader>().PowerOn = true;

        Beacon = (Building_OrbitalTradeBeacon)
            Scene.SpawnBuilding(
                ThingDef.Named("OrbitalTradeBeacon"),
                Scene.Cells(1, 1, 30, 20).First()
            );
        Beacon.GetComp<CompPowerTrader>().PowerOn = true;

        StockCells = [.. Scene.Cells(4, 4, 27, 22)];
        _ = Scene.AddStockpile(StockCells);
    }

    private List<Thing> SkyfallersOnMap() =>
        Map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming);

    // A random colonist can have TradePriceImprovement disabled, which logs an error and fails
    // the test that trades with them. One whose Moving is already low is downed by the woozy
    // anesthetic stage that Impair relies on, so it could never be impaired without being downed.
    private Pawn SpawnCapableColonist(IntVec3 cell)
    {
        Pawn pawn;
        var attempts = 0;
        do
        {
            pawn = Scene.SpawnColonist(cell);
            if (
                StatDefOf.TradePriceImprovement.Worker.IsDisabledFor(pawn)
                || pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving) < MinMovingLevel
            )
            {
                pawn.Destroy();
                pawn = null!;
            }
        } while (pawn == null && ++attempts < 30);
        Expect.IsNotNull(pawn, "Could not generate a colonist able to negotiate.");
        return pawn!;
    }

    private const float MinMovingLevel = 0.5f;

    private int _nextStockCell;

    /// <summary>
    /// Puts <paramref name="count"/> of <paramref name="def"/> in the stockpile next to the
    /// beacon, one stack per cell, and returns the first stack.
    /// </summary>
    public Thing StockColony(ThingDef def, int count)
    {
        Thing? first = null;
        for (var left = count; left > 0; left -= def.stackLimit)
        {
            var stack = Scene.SpawnThing(
                def,
                StockCells[_nextStockCell++],
                Math.Min(left, def.stackLimit)
            );
            first ??= stack;
        }
        Map.resourceCounter.UpdateResourceCounts();
        return first!;
    }

    /// <summary>
    /// Makes a single, unspawned <paramref name="def"/> of the given quality (if it has one) and
    /// share of its hit points.
    /// </summary>
    public static Thing MakeItem(
        ThingDef def,
        QualityCategory? quality = null,
        float hitPointsPercent = 1f
    )
    {
        var thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        if (quality is { } q)
        {
            thing.TryGetComp<CompQuality>().SetQuality(q, null);
        }
        thing.HitPoints = Mathf.RoundToInt(thing.MaxHitPoints * hitPointsPercent);
        return thing;
    }

    /// <summary>
    /// Puts a single <paramref name="def"/> of the given quality and share of its hit points in
    /// the stockpile next to the beacon.
    /// </summary>
    public Thing StockColonyItem(
        ThingDef def,
        QualityCategory? quality = null,
        float hitPointsPercent = 1f
    ) => Scene.Spawn(MakeItem(def, quality, hitPointsPercent), StockCells[_nextStockCell++]);

    /// <summary>Creates an orbital trader stocking <paramref name="goods"/> and puts it in orbit.</summary>
    public TradeShip AddTradeShip(params (ThingDef Def, int Count)[] goods) =>
        AddTradeShip([
            .. goods.Select(g =>
            {
                var thing = ThingMaker.MakeThing(g.Def, GenStuff.DefaultStuffFor(g.Def));
                thing.stackCount = g.Count;
                return thing;
            }),
        ]);

    /// <summary>Creates an orbital trader stocking <paramref name="goods"/> and puts it in orbit.</summary>
    public TradeShip AddTradeShip(params Thing[] goods)
    {
        var ship = new TradeShip(DefDatabase<TraderKindDef>.GetNamed("Orbital_BulkGoods"));
        foreach (var thing in goods)
        {
            _ = ship.GetDirectlyHeldThings().TryAdd(thing, canMergeWithExistingStacks: false);
        }
        ship.ticksUntilDeparture = GenDate.TicksPerDay;
        Map.passingShipManager.AddShip(ship);
        _ships.Add(ship);
        return ship;
    }

    /// <summary>
    /// Puts a visiting trader on the map, stocking <paramref name="goods"/>. A trader that is
    /// still <paramref name="travelling"/> has not arrived, so cannot be traded with yet.
    /// </summary>
    public Pawn AddCaravanTrader(bool travelling, params (ThingDef Def, int Count)[] goods) =>
        AddCaravanTrader(travelling, atTravelDestination: false, goods);

    /// <summary>
    /// Puts a visiting trader on the map that is still travelling, but has already reached its
    /// travel destination. A second lord member waits far from it, so the lord as a whole has not
    /// arrived.
    /// </summary>
    public Pawn AddCaravanTraderAtTravelDestination(params (ThingDef Def, int Count)[] goods)
    {
        var trader = AddCaravanTrader(travelling: true, atTravelDestination: true, goods);
        var straggler = Scene.SpawnAnimal(
            PawnKindDefOf.Villager,
            Scene.Cells(1, 1, 24, 40).First()
        );
        trader.GetLord().AddPawn(straggler);
        return trader;
    }

    private Pawn AddCaravanTrader(
        bool travelling,
        bool atTravelDestination,
        (ThingDef Def, int Count)[] goods
    )
    {
        var pawn = Scene.SpawnAnimal(
            PawnKindDefOf.Villager,
            Scene.Cells(1, 1, 24, 4 + (_lords.Count * 2)).First()
        );
        pawn.trader ??= new Pawn_TraderTracker(pawn);
        pawn.trader.traderKind = DefDatabase<TraderKindDef>.GetNamed("Caravan_Outlander_BulkGoods");
        pawn.mindState.wantsToTradeWithColony = true;
        foreach (var (def, count) in goods)
        {
            var thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
            thing.stackCount = count;
            _ = pawn.inventory.innerContainer.TryAdd(thing, canMergeWithExistingStacks: false);
        }
        var spot = atTravelDestination ? pawn.Position : Scene.Cells(1, 1, 24, 40).First();
#pragma warning disable CA2000 // The lord owns its job.
        LordJob lordJob = travelling ? new LordJob_Travel(spot) : new LordJob_DefendPoint(spot);
#pragma warning restore CA2000
        _lords.Add(LordMaker.MakeNewLord(null, lordJob, Map, [pawn]));
        return pawn;
    }

    /// <summary>Adds a buy entry, so the job wants to buy <paramref name="def"/> up to <paramref name="target"/>.</summary>
    public TradeEntry WantToBuy(ThingDef def, int target)
    {
        var entry = new TradeEntry(def, TradeDirection.Buy) { Count = target };
        Job.BuyEntries.Add(entry);
        return entry;
    }

    /// <summary>Adds a sell entry, so the job wants to sell <paramref name="def"/> above <paramref name="keep"/>.</summary>
    public TradeEntry WantToSell(ThingDef def, int keep)
    {
        var entry = new TradeEntry(def, TradeDirection.Sell) { Count = keep };
        Job.SellEntries.Add(entry);
        return entry;
    }

    /// <summary>
    /// Gives <paramref name="pawn"/> an anesthetic dose that lowers consciousness below the
    /// trading threshold without downing them.
    /// </summary>
    public static void Impair(Pawn pawn)
    {
        var hediff = pawn.health.AddHediff(HediffDefOf.Anesthetic);
        for (var severity = 0.05f; severity <= 1f; severity += 0.05f)
        {
            hediff.Severity = severity;
            pawn.health.capacities.Notify_CapacityLevelsDirty();
            var level = pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness);
            if (
                level is > 0.4f and < ManagerJob_Trading.ImpairedConsciousnessThreshold - 0.01f
                && !pawn.Downed
            )
            {
                return;
            }
        }
        Test.Fail("Could not find an anesthetic dose that impairs without downing the pawn.");
    }

    public void Dispose()
    {
        try
        {
            if (TradeSession.Active)
            {
                TradeSession.Close();
            }
            foreach (
                var window in Find
                    .WindowStack.Windows.Where(w => !_windowsBefore.Contains(w))
                    .ToList()
            )
            {
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            }
            foreach (var lord in _lords.Where(Map.lordManager.lords.Contains))
            {
                Map.lordManager.RemoveLord(lord);
            }
            _lords.Clear();
            foreach (var ship in _ships.Where(Map.passingShipManager.passingShips.Contains))
            {
                ship.Depart();
            }
            _ships.Clear();
            foreach (
                var skyfaller in SkyfallersOnMap()
                    .Where(t => !_skyfallersBefore.Contains(t))
                    .ToList()
            )
            {
                skyfaller.Destroy();
            }
        }
        finally
        {
            Scene.Dispose();
        }
    }
}
