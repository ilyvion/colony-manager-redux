// TradeScene.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using RimWorld.Planet;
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

    /// <summary>
    /// Sets the Trading settings' retry time for orbital traders that refused comms, until the
    /// scene is disposed.
    /// </summary>
    public void SetRefusedCommsRetryHours(int hours)
    {
        var settings = Job.ManagerSettings;
        Scene.Set(
            () => settings.RefusedCommsRetryHours,
            value => settings.RefusedCommsRetryHours = value,
            hours
        );
    }

    /// <summary>Moves the game clock forward without running the ticks in between.</summary>
    public void SkipTicks(int ticks) => Scene.SkipTicks(ticks);

    private IEnumerable<Thing> SkyfallersOnMap() =>
        Map
            .listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming)
            .Concat(Map.listerThings.ThingsOfDef(ThingDefOf.ActiveDropPod));

    // A random colonist can have TradePriceImprovement disabled, which logs an error and fails
    // the test that trades with them. One whose Moving is already low is downed by the woozy
    // anesthetic stage that Impair relies on, so it could never be impaired without being downed.
    public Pawn SpawnCapableColonist(IntVec3 cell)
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

    // The woozy stage scales Moving by its consciousness cap (0.7), then takes 0.2 off before the
    // pawn's own capacity factors apply, lowering Moving by up to about 0.5; below 0.15 downs.
    private const float MinMovingLevel = 0.9f;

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

    /// <summary>Puts a packed <paramref name="def"/> in the stockpile next to the beacon.</summary>
    public MinifiedThing StockColonyPacked(ThingDef def) =>
        Scene.Spawn(MakeItem(def).MakeMinified(), StockCells[_nextStockCell++]);

    /// <summary>Creates an orbital trader stocking <paramref name="goods"/> and puts it in orbit.</summary>
    public TradeShip AddTradeShip(params (ThingDef Def, int Count)[] goods) =>
        AddTradeShip([.. goods.Select(MakeStack)]);

    /// <summary>Creates an orbital trader stocking <paramref name="goods"/> and puts it in orbit.</summary>
    public TradeShip AddTradeShip(params Thing[] goods) =>
        AddTradeShip(
            DefDatabase<TraderKindDef>.GetNamed("Orbital_BulkGoods"),
            faction: null,
            goods
        );

    /// <summary>
    /// Creates an orbital trader of the given kind stocking <paramref name="goods"/> and puts it
    /// in orbit.
    /// </summary>
    public TradeShip AddTradeShipOfKind(
        string traderKind,
        params (ThingDef Def, int Count)[] goods
    ) =>
        AddTradeShip(
            DefDatabase<TraderKindDef>.GetNamed(traderKind),
            faction: null,
            [.. goods.Select(MakeStack)]
        );

    /// <summary>
    /// Creates an Empire orbital trader, which only trades with holders of
    /// <see cref="OrbitalPermit"/>, and puts it in orbit. Requires Royalty.
    /// </summary>
    public TradeShip AddEmpireTradeShip(params (ThingDef Def, int Count)[] goods) =>
        AddTradeShip(
            DefDatabase<TraderKindDef>.GetNamed("Orbital_Empire"),
            Empire,
            [.. goods.Select(MakeStack)]
        );

    private static Thing MakeStack((ThingDef Def, int Count) good)
    {
        var thing = ThingMaker.MakeThing(good.Def, GenStuff.DefaultStuffFor(good.Def));
        thing.stackCount = good.Count;
        return thing;
    }

    private TradeShip AddTradeShip(TraderKindDef kind, Faction? faction, Thing[] goods)
    {
        var ship = new TradeShip(kind, faction);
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
    /// Puts an arrived trader of the given kind on the map, stocking <paramref name="goods"/>.
    /// </summary>
    public Pawn AddCaravanTraderOfKind(
        string traderKind,
        params (ThingDef Def, int Count)[] goods
    ) => AddCaravanTrader(travelling: false, atTravelDestination: false, goods, traderKind);

    /// <summary>
    /// Puts an arrived Empire trader on the map, which only trades with holders of
    /// <see cref="CaravanPermit"/>. Requires Royalty.
    /// </summary>
    public Pawn AddEmpireCaravanTrader(params (ThingDef Def, int Count)[] goods) =>
        AddCaravanTrader(
            travelling: false,
            atTravelDestination: false,
            goods,
            "Empire_Caravan_TraderGeneral",
            Empire
        );

    /// <summary>
    /// Puts an arrived Empire tribute collector on the map, which buys gold and slaves for royal
    /// favor and needs no permit. Requires Royalty.
    /// </summary>
    public Pawn AddTributeCollector(params (ThingDef Def, int Count)[] goods) =>
        AddCaravanTrader(
            travelling: false,
            atTravelDestination: false,
            goods,
            "Empire_Caravan_TributeCollector",
            Empire
        );

    /// <summary>The Empire's permit for trading with its orbital traders. Requires Royalty.</summary>
    public static RoyalTitlePermitDef OrbitalPermit =>
        DefDatabase<RoyalTitlePermitDef>.GetNamed("TradeOrbital");

    /// <summary>The Empire's permit for trading with its caravans. Requires Royalty.</summary>
    public static RoyalTitlePermitDef CaravanPermit =>
        DefDatabase<RoyalTitlePermitDef>.GetNamed("TradeCaravan");

    /// <summary>Gives <paramref name="pawn"/> a trading permit from the Empire. Requires Royalty.</summary>
    public static void GivePermit(Pawn pawn, RoyalTitlePermitDef permit)
    {
        pawn.royalty.AddPermit(permit, Empire);
        Expect.IsTrue(pawn.royalty.HasPermit(permit, Empire), "The pawn did not get the permit.");
    }

    private static Faction Empire
    {
        get
        {
            var empire = Faction.OfEmpire;
            Expect.IsNotNull(empire, "The test world has no Empire.");
            Expect.IsFalse(empire.HostileTo(Faction.OfPlayer), "The Empire is hostile.");
            return empire;
        }
    }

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
        (ThingDef Def, int Count)[] goods,
        string traderKind = "Caravan_Outlander_BulkGoods",
        Faction? faction = null
    )
    {
        var pawn = Scene.SpawnAnimal(
            PawnKindDefOf.Villager,
            Scene.Cells(1, 1, 24, 4 + (_lords.Count * 2)).First(),
            faction
        );
        pawn.trader ??= new Pawn_TraderTracker(pawn);
        pawn.trader.traderKind = DefDatabase<TraderKindDef>.GetNamed(traderKind);
        pawn.mindState.wantsToTradeWithColony = true;
        foreach (var good in goods)
        {
            _ = pawn.inventory.innerContainer.TryAdd(
                MakeStack(good),
                canMergeWithExistingStacks: false
            );
        }
        var spot = atTravelDestination ? pawn.Position : Scene.Cells(1, 1, 24, 40).First();
#pragma warning disable CA2000 // The lord owns its job.
        LordJob lordJob = travelling ? new LordJob_Travel(spot) : new LordJob_DefendPoint(spot);
#pragma warning restore CA2000
        _lords.Add(LordMaker.MakeNewLord(faction, lordJob, Map, [pawn]));
        return pawn;
    }

    /// <summary>Makes <paramref name="animal"/> part of a caravan being formed on the map.</summary>
    public void FormCaravan(Pawn animal)
    {
#pragma warning disable CA2000 // The lord owns its job.
        var lordJob = new LordJob_FormAndSendCaravan(
            [],
            [],
            animal.Position,
            animal.Position,
            Map.Tile,
            Map.Tile
        );
#pragma warning restore CA2000
        _lords.Add(LordMaker.MakeNewLord(Faction.OfPlayer, lordJob, Map, [animal]));
        Expect.IsTrue(animal.IsFormingCaravan(), "The animal is not forming a caravan.");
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
        // The dose is set before the hediff is added: added at its initial severity, the
        // anesthetic downs the pawn first.
        var hediff = HediffMaker.MakeHediff(HediffDefOf.Anesthetic, pawn);
        hediff.Severity = WoozyAnesthetic;
        pawn.health.AddHediff(hediff);

        var consciousness = pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness);
        if (!ManagerJob_Trading.IsBelowImpairedThreshold(consciousness) || pawn.Downed)
        {
            var moving = pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving);
            var pain = pawn.health.hediffSet.PainTotal;
            Test.Fail(
                FormattableString.Invariant(
                    $"The anesthetic did not impair {pawn} without downing them: consciousness {consciousness:0.000}, moving {moving:0.000}, pain {pain:0.000}, downed {pawn.Downed}."
                )
            );
        }
    }

    // In the anesthetic's 'woozy' stage (0.6 to 0.8), which caps consciousness at 0.7.
    private const float WoozyAnesthetic = 0.7f;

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
