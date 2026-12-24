// ManagerJob_Trading.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimWorld.Planet;
using Verse.AI.Group;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// The mode <see cref="ManagerJob_Trading"/> uses when it engages a trader.
/// </summary>
public enum TradeMode
{
    /// <summary>Trades are executed silently, without ever showing the trade dialog.</summary>
    AutoTrade,

    /// <summary>The trade dialog is opened, pre-filled with the desired trade, for the player to review.</summary>
    PreTrade,
}

[HotSwappable]
[CoroutineSettingsType]
internal sealed class ManagerJob_Trading
    : ManagerJob<
        ManagerSettings_Trading,
        ManagerDefaultSettings_Trading,
        ManagerJob_Trading.TradingWorkData
    >
{
    /// <summary>
    /// Carries the decision made by <see cref="GatherJobDataCoroutine"/> (which doesn't touch
    /// the game) to <see cref="ExecuteJobDataCoroutine"/> (which only needs to report that work
    /// was done - the bookkeeping this job does during its Managing-station visits is entirely
    /// read-only, see the class remarks below).
    /// </summary>
    internal sealed class TradingWorkData;

    /// <summary>
    /// Records historical data for this job: a single "current colony silver" chapter (via the
    /// normal <see cref="ManagerJobHistoryChapterDef"/>/<see cref="CompManagerJobHistory"/>
    /// mechanism, mirroring <see cref="ManagerJob_Power"/>'s Production/Consumption/Batteries
    /// chapters) plus a dynamically-grown per-<see cref="ThingDef"/> "current stock of traded
    /// items" chapter set (via the custom <see cref="tradeVolumeHistory"/> field, mirroring
    /// <see cref="ManagerJob_Power"/>'s own custom <c>tradingHistory</c> field).
    /// </summary>
    [HotSwappable]
    [CoroutineSettingsType]
    public sealed class HistoryWorker : HistoryWorker<ManagerJob_Trading>
    {
        public override Coroutine GetCountForHistoryChapterCoroutine(
            ManagerJob_Trading managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> count
        )
        {
            count.Value =
                chapterDef == ManagerJobHistoryChapterDefOf.CM_HistorySilverBalance
                    ? managerJob.ColonySilver
                    : throw new ArgumentException(
                        $"Unexpected chapterDef value {chapterDef.defName}"
                    );

            yield break;
        }

        public override Coroutine GetTargetForHistoryChapterCoroutine(
            ManagerJob_Trading managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> target
        )
        {
            target.Value = 0;
            yield break;
        }

        [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
        public override Coroutine HistoryUpdateCoroutine(ManagerJob_Trading managerJob, int tick)
        {
            var resolvedDefs = managerJob.AllResolvedThingDefs;
            managerJob.tradeVolumeHistory.UpdateThingDefs(resolvedDefs, removalsExpected: true);
            managerJob.tradeVolumeHistory.UpdateThingCountAndMax(
                resolvedDefs.Select(def => (def, managerJob.ComputeColonyStock(def), 0))
            );
            managerJob.tradeVolumeHistory.Update(
                tick,
                [.. resolvedDefs.Select(def => (def, managerJob.ComputeColonyStock(def), 0))]
            );
            yield break;
        }
    }

    private List<TradeEntry> _sellEntries = [];
    private List<TradeEntry> _buyEntries = [];

    /// <summary>
    /// This job's sell entries, in priority order - list order is selling priority when a trade
    /// can't fully satisfy every entry (see <see cref="ComputeDesiredTrade"/>).
    /// </summary>
    public List<TradeEntry> SellEntries => _sellEntries;

    /// <summary>
    /// This job's buy entries, in priority order - list order is spending priority when a trade
    /// can't fully satisfy every entry (see <see cref="ComputeDesiredTrade"/>).
    /// </summary>
    public List<TradeEntry> BuyEntries => _buyEntries;

    /// <summary>Gets the entry list for <paramref name="direction"/>.</summary>
    public List<TradeEntry> EntriesFor(TradeDirection direction) =>
        direction == TradeDirection.Sell ? _sellEntries : _buyEntries;

    /// <summary>Gets every sell entry, then every buy entry.</summary>
    public IEnumerable<TradeEntry> AllEntries => _sellEntries.Concat(_buyEntries);

    /// <summary>
    /// Restricts stock counting (for every entry) to this area, or the whole map if
    /// <see langword="null"/>. A plain field (matching <c>ManagerJob_Mining.MiningArea</c>'s
    /// convention) rather than a property, so the tab can pass it by <see langword="ref"/> to
    /// <c>AreaAllowedGUI.DoAllowedAreaSelectors</c>.
    /// </summary>
    public Area? StockArea;

    /// <summary>The mode this job uses when it engages a trader.</summary>
    public TradeMode Mode = TradeMode.PreTrade;

    /// <summary>
    /// Auto-buying will never cause a trade that would leave the colony with less silver than
    /// this.
    /// </summary>
    public int ReserveSilver;

    /// <summary>
    /// Whether pawns with a temporarily diminished trading ability (e.g. drunk/high/anesthetized)
    /// are excluded from being assigned to trade with visitors.
    /// </summary>
    public bool ExcludeImpairedPawns = true;

    /// <summary>
    /// Whether each completed Auto-trade also sends a letter itemizing everything bought and sold.
    /// </summary>
    public bool SendAutoTradeLetter;

    /// <summary>
    /// Below this <see cref="PawnCapacityDefOf.Consciousness"/> level, a pawn is considered to
    /// have a temporarily diminished trading ability (drunk/high/anesthetized-type hediffs) and
    /// is excluded from <c>ManagedTrading</c> work when <see cref="ExcludeImpairedPawns"/> is on.
    /// </summary>
    internal const float ImpairedConsciousnessThreshold = 0.8f;

    /// <summary>
    /// Whether <paramref name="pawn"/>'s trading ability is temporarily diminished (e.g.
    /// drunk/high/recently anesthetized) beyond what the <c>ManagedTrading</c> WorkTypeDef's own
    /// Social-capability gate would already catch.
    /// </summary>
    internal static bool IsTradingAbilityImpaired(Pawn pawn) =>
        IsBelowImpairedThreshold(pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness));

    internal static bool IsBelowImpairedThreshold(float consciousness) =>
        consciousness < ImpairedConsciousnessThreshold;

    /// <summary>
    /// How close to its travel destination a trader must be to count as arrived. Matches the
    /// radius vanilla requires of every pawn in a lord before it leaves its travel toil.
    /// </summary>
    internal const float TravelArrivedRadius = 10f;

    /// <summary>
    /// Whether <paramref name="position"/> is close enough to <paramref name="destination"/> to
    /// count as arrived.
    /// </summary>
    internal static bool HasArrived(IntVec3 position, IntVec3 destination) =>
        destination.IsValid && position.InHorDistOf(destination, TravelArrivedRadius);

    /// <summary>
    /// Whether <paramref name="trader"/> in <paramref name="lord"/> is currently available to be
    /// traded with - true whenever the lord isn't in one of vanilla's own travelling-in or leaving
    /// toils, rather than requiring one specific "arrived" toil type, so a mod that swaps in a
    /// different toil for either state doesn't silently disable trading. A lord still in its
    /// travel toil (it waits for every member to arrive) makes <paramref name="trader"/>
    /// available once the trader itself has arrived.
    /// </summary>
    internal static bool IsAvailableToTrade(Pawn trader, Lord lord) =>
        lord.CurLordToil is LordToil_Travel travel
            ? HasArrived(trader.Position, travel.FlagLoc)
            : IsAvailableToTrade(lord.CurLordToil);

    internal static bool IsAvailableToTrade(LordToil? toil) =>
        toil
            is not (
                LordToil_Travel
                or LordToil_ExitMap
                or LordToil_ExitMapAndEscortCarriers
                or LordToil_ExitMapTraderFighting
            );

    private HashSet<Pawn> _suppressedTraders = [];
    private HashSet<TradeShip> _suppressedTradeShips = [];

    // Orbital traders that refused to open comms, with the tick from which they may be called again.
    private Dictionary<TradeShip, int> _refusedCommsTradeShips = [];
    private List<TradeShip>? _tmpRefusedCommsShips;
    private List<int>? _tmpRefusedCommsUntil;

    /// <summary>
    /// Gets every <see cref="ThingDef"/> currently resolved to by this job's <see cref="AllEntries"/>
    /// (Thing-entries directly, Category-entries expanded to their descendant defs), de-duplicated.
    /// </summary>
    internal List<ThingDef> AllResolvedThingDefs =>
        [.. AllEntries.SelectMany(e => e.ResolvedThingDefs).Distinct()];

    /// <summary>
    /// Gets whether this trader is suppressed ("don't retry") for this visit. Tracked per trader
    /// pawn, since a single visiting lord can have several pawns that each offer trades.
    /// </summary>
    internal bool IsSuppressed(Pawn trader) => _suppressedTraders.Contains(trader);

    /// <inheritdoc cref="IsSuppressed(Pawn)"/>
    internal bool IsSuppressed(TradeShip tradeShip) => _suppressedTradeShips.Contains(tradeShip);

    /// <summary>
    /// Marks <paramref name="trader"/> as suppressed for this visit - called unconditionally once
    /// a <c>JobDriver_Trading</c> run has engaged this trader (opened the dialog for Pre-trade,
    /// attempted to commit the trade for Auto-trade, or found nothing to trade).
    /// </summary>
    internal void MarkSuppressed(Pawn trader)
    {
        _ = _suppressedTraders.Add(trader);
        InvalidateTradeOpportunity();
    }

    /// <inheritdoc cref="MarkSuppressed(Pawn)"/>
    internal void MarkSuppressed(TradeShip tradeShip)
    {
        _ = _suppressedTradeShips.Add(tradeShip);
        InvalidateTradeOpportunity();
    }

    /// <summary>
    /// Gets whether <paramref name="tradeShip"/> refused to open comms too recently to be called
    /// again (see <see cref="MarkRefusedComms"/>).
    /// </summary>
    internal bool IsRefusingComms(TradeShip tradeShip) =>
        _refusedCommsTradeShips.TryGetValue(tradeShip, out var retryTick)
        && Find.TickManager.TicksGame < retryTick;

    /// <summary>
    /// Passes over <paramref name="tradeShip"/> for
    /// <see cref="ManagerSettings_Trading.RefusedCommsRetryHours"/>, after it refused to open
    /// comms.
    /// </summary>
    internal void MarkRefusedComms(TradeShip tradeShip)
    {
        _refusedCommsTradeShips[tradeShip] =
            Find.TickManager.TicksGame
            + (
                Mathf.Clamp(
                    ManagerSettings.RefusedCommsRetryHours,
                    ManagerSettings_Trading.MinRefusedCommsRetryHours,
                    ManagerSettings_Trading.MaxRefusedCommsRetryHours
                ) * GenDate.TicksPerHour
            );
        InvalidateTradeOpportunity();
    }

    /// <summary>
    /// Removes every entry from <paramref name="suppressed"/> for which
    /// <paramref name="stillPresent"/> returns <see langword="false"/> - used to drop suppression
    /// entries for traders no longer on the map, which doubles as clearing the "don't retry this
    /// trader" flag once a trader's visit ends, without a separate event hook.
    /// </summary>
    internal static void PruneSuppressed<T>(HashSet<T> suppressed, Func<T, bool> stillPresent)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(suppressed);
        ArgumentNullException.ThrowIfNull(stillPresent);

        _ = suppressed.RemoveWhere(t => !stillPresent(t));
    }

    private void PruneSuppression()
    {
        PruneSuppressed(
            _suppressedTraders,
            p => p != null && p.Map == Manager.map && p.GetLord() != null
        );
        PruneSuppressed(
            _suppressedTradeShips,
            Manager.map.passingShipManager.passingShips.Contains
        );
        _ = _refusedCommsTradeShips.RemoveAll(kv =>
            !Manager.map.passingShipManager.passingShips.Contains(kv.Key)
            || Find.TickManager.TicksGame >= kv.Value
        );
    }

    /// <summary>
    /// Historical data for the current colony stock of every <see cref="ThingDef"/> this job's
    /// entries resolve to, one series per def - grows dynamically as entries are added, mirroring
    /// <see cref="ManagerJob_Power"/>'s own custom <c>tradingHistory</c> field.
    /// </summary>
    internal History tradeVolumeHistory;

    private static History NewTradeVolumeHistory() =>
        new(Array.Empty<ThingDefCount>())
        {
            DrawOptions = true,
            DrawInlineLegend = false,
            AllowTogglingLegend = false,
            DrawTargetLine = false,
        };

    /// <summary>
    /// Whether this job has nothing to trade: it has no entries, and none of its map's Livestock
    /// jobs mark animals for it to sell. Opening the Trading tab creates the job.
    /// </summary>
    public override bool IsUnusedAutoCreatedJob =>
        !AllEntries.Any()
        && !Manager
            .JobTracker.JobsOfType<ManagerJob_Livestock>()
            .Any(j => j.CullingStrategy == ManagerJob_Livestock.LivestockCullingStrategy.Trade);

    /// <summary>The trading job of <paramref name="manager"/>'s map, if it has one.</summary>
    internal static ManagerJob_Trading? For(Manager manager) =>
        manager.JobTracker.JobsOfType<ManagerJob_Trading>().FirstOrDefault();

    /// <summary>
    /// The trading job of <paramref name="manager"/>'s map, created with the default settings if
    /// it has none.
    /// </summary>
    internal static ManagerJob_Trading GetOrCreateFor(Manager manager)
    {
        if (For(manager) is { } existing)
        {
            return existing;
        }

        var job = manager.NewJob<ManagerJob_Trading>(ManagerDefOf.CM_TradingManager);
        manager.JobTracker.Add(job);
        job.IsManaged = true;
        return job;
    }

    public ManagerJob_Trading(Manager manager)
        : base(manager)
    {
        _cachedTradeOpportunity = new(HasAnyCurrentTradeOpportunity, TradeOpportunityCacheTicks);
        tradeVolumeHistory = NewTradeVolumeHistory();
    }

    internal static readonly DefaultSeeds<
        ManagerDefaultSettings_Trading,
        ManagerJob_Trading
    > DefaultSeeds = new DefaultSeeds<ManagerDefaultSettings_Trading, ManagerJob_Trading>()
        .Seed(s => s.DefaultMode, (j, v) => j.Mode = v)
        .Seed(s => s.DefaultReserveSilver, (j, v) => j.ReserveSilver = v)
        .Seed(s => s.DefaultExcludeImpairedPawns, (j, v) => j.ExcludeImpairedPawns = v)
        .Seed(s => s.DefaultSendAutoTradeLetter, (j, v) => j.SendAutoTradeLetter = v);

    public override void PostMake() => DefaultSeeds.Apply(this, ManagerDefaultSettings);

    public override IEnumerable<string> Targets => [];

    public override WorkTypeDef? WorkTypeDef => ManagerWorkTypeDefOf.Managing;

    public override void CleanUp(ManagerLog? jobLog)
    {
        // The trading job is a map-wide singleton with nothing to clean up.
    }

    protected override void Notify_AreaRemoved(Area area)
    {
        if (StockArea == area)
        {
            StockArea = null;
        }
    }

    /// <summary>
    /// Computes the colony's current stock of <paramref name="def"/>, restricted to
    /// <see cref="StockArea"/> if set, and to the items <paramref name="filter"/> allows if given.
    /// Deliberately its own scan (rather than <see cref="Utilities"/>'s product counting) since that
    /// helper only supports restricting to a single <see cref="Zone_Stockpile"/>, not an arbitrary
    /// <see cref="Area"/>, and doesn't count things stored inside buildings. Only packed buildings count as stock of a building def, since an
    /// installed one can't be sold, and only the colony's own pawns count as stock of a pawn def.
    /// </summary>
    internal int ComputeColonyStock(ThingDef def, TradeItemFilter? filter = null) =>
        StockCandidates(def)
            .Where(t => IsAvailableStock(t) && (filter?.Allows(t) ?? true))
            .Sum(t => t.stackCount);

    /// <summary>
    /// Whether this job may count and sell <paramref name="thing"/>, going by where it is and
    /// whether it's forbidden. Counting and selling must agree on this, or selling uncounted
    /// things leaves the surplus in place to be sold again to the next trader.
    /// </summary>
    internal bool IsAvailableStock(Thing thing) =>
        !thing.IsForbidden(Faction.OfPlayer)
        && !thing.PositionHeld.Fogged(Manager.map)
        && Utilities.IsInAllowedArea(StockArea, thing.PositionHeld, invert: false);

    private IEnumerable<Thing> StockCandidates(ThingDef def)
    {
        var lister = Manager.map.listerThings;
        return def.category == ThingCategory.Pawn
                ? lister.ThingsOfDef(def).OfType<Pawn>().Where(IsColonyStock)
            : def.category != ThingCategory.Building
                ? lister.ThingsOfDef(def).Concat(StoredThings(def))
            : def.Minifiable
                ? lister
                    .ThingsInGroup(ThingRequestGroup.MinifiedThing)
                    .Where(t => TradedDefOf(t) == def)
                    .Concat(StoredThings(def))
            : [];
    }

    /// <summary>
    /// The things traded as <paramref name="def"/> that are stored inside the colony's bookcases,
    /// outfit stands, gene banks and other storage buildings. The map's thing lister doesn't
    /// have these, since they aren't spawned.
    /// </summary>
    private IEnumerable<Thing> StoredThings(ThingDef def)
    {
        var buildings = Manager.map.listerBuildings;
        var stored = buildings
            .AllColonistBuildingsOfType<IHaulSource>()
            .SelectMany<IHaulSource, Thing>(s => s.GetDirectlyHeldThings());
        if (typeof(Genepack).IsAssignableFrom(def.thingClass))
        {
            stored = stored.Concat(
                buildings
                    .allBuildingsColonist.Select(b => b.TryGetComp<CompGenepackContainer>())
                    .Where(c => c != null)
                    .SelectMany(c => c.ContainedGenepacks)
            );
        }
        return stored.Where(t => TradedDefOf(t) == def);
    }

    /// <summary>
    /// Whether the game lets <paramref name="thing"/> be sold from where it's kept: it must be
    /// spawned, or stored in one of the kinds of building a trade can take things out of.
    /// </summary>
    internal static bool CanBeSoldFromHolder(Thing thing) =>
        thing.Spawned
        || (thing is Genepack && thing.ParentHolder is CompGenepackContainer)
        || (thing is Book && thing.ParentHolder is Building_Bookcase)
#if !v1_5
        || thing.ParentHolder is Building_OutfitStand
#endif
    ;

    /// <summary>
    /// Whether <paramref name="pawn"/> is the colony's to trade: an animal the livestock manager
    /// counts as tame, or a prisoner or slave secure enough for the game to let it be sold.
    /// </summary>
    private bool IsColonyStock(Pawn pawn) =>
        pawn.RaceProps.Animal
            ? pawn.IsVisibleAnimal(Manager.map) && pawn.IsTame(includeGuests: false)
            : (pawn.IsPrisonerOfColony && pawn.guest.PrisonerIsSecure)
                || (pawn.IsSlaveOfColony && pawn.guest.SlaveIsSecure);

    /// <summary>
    /// Whether <paramref name="thing"/> is a colony animal that a Livestock job marked for trade
    /// and that can leave the map. <see cref="StockArea"/> doesn't apply to these.
    /// </summary>
    internal bool IsMarkedForTrade(Thing thing) =>
        thing is Pawn { Spawned: true, RaceProps.Animal: true } pawn
        && Manager.map.designationManager.DesignationOn(
            pawn,
            ManagerDesignationDefOf.CMR_TradeAnimal
        ) != null
        && IsColonyStock(pawn)
        && !pawn.IsFormingCaravan();

    private IEnumerable<ThingDef> MarkedForTradeDefs =>
        Manager
            .map.designationManager.SpawnedDesignationsOfDef(
                ManagerDesignationDefOf.CMR_TradeAnimal
            )
            .Select(d => d.target.Thing)
            .Where(IsMarkedForTrade)
            .Select(t => t.def)
            .Distinct();

    /// <summary>
    /// Whether <paramref name="thing"/>, which the colony holds, may be sold as
    /// <paramref name="good"/>.
    /// </summary>
    internal bool MaySellAs(TradeGood good, Thing thing) =>
        good.MarkedForTrade
            ? IsMarkedForTrade(thing)
            : good.Filter.Allows(thing) && IsAvailableStock(thing);

    /// <summary>
    /// The def <paramref name="thing"/> is traded as: the building's own for a packed building,
    /// whose <see cref="Verse.Thing.def"/> is a wrapper shared by all packed buildings.
    /// </summary>
    internal static ThingDef TradedDefOf(Thing thing) => thing.GetInnerIfMinified().def;

    /// <summary>The def <paramref name="tradeable"/>'s things are traded as, if it has any.</summary>
    internal static ThingDef? TradedDefOf(Tradeable tradeable) =>
        tradeable.AnyThing is { } thing ? TradedDefOf(thing) : tradeable.ThingDef;

    /// <summary>
    /// What orbital trades already agreed on this job's map have yet to move, with the colony's
    /// goods in drop pods falling to or waiting to open on the map counted as on their way.
    /// </summary>
    internal PendingOrbitalDeals PendingDeals =>
        OrbitalTradeIntegration
            .Current.PendingDeals(Manager.map)
            .WithIncoming(DropPodContentsForColony());

    /// <summary>
    /// The things in drop pods falling to or landed unopened on this job's map that become the
    /// colony's when they open: every item, and the pawns the colony owns.
    /// </summary>
    private IEnumerable<Thing> DropPodContentsForColony()
    {
        var lister = Manager.map.listerThings;
        return lister
            .ThingsOfDef(ThingDefOf.DropPodIncoming)
            .Concat(lister.ThingsOfDef(ThingDefOf.ActiveDropPod))
#if v1_5
            .OfType<IActiveDropPod>()
#else
            .OfType<IActiveTransporter>()
#endif
            .SelectMany(p => (IEnumerable<Thing>?)p.Contents?.innerContainer ?? [])
            .Where(t =>
                t is not Pawn pawn
                || (
                    pawn.RaceProps.Animal
                        ? pawn.Faction == Faction.OfPlayer
                        : pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony
                )
            );
    }

    /// <summary>
    /// Computes the stock of <paramref name="def"/> that <paramref name="entry"/>'s threshold is
    /// compared against: the colony's stock that passes its filter (see
    /// <see cref="CountsToward"/>), less what <paramref name="pending"/> deals promise to traders.
    /// Goods on their way to the colony count when buying, but not when selling, since the deal
    /// bringing them can still fall through.
    /// </summary>
    internal int ComputeStockFor(TradeEntry entry, ThingDef def, PendingOrbitalDeals pending) =>
        StockCandidates(def)
            .Where(t => IsAvailableStock(t) && entry.Filter.Allows(t) && CountsToward(entry, t))
            .Sum(t => t.stackCount - pending.OwedOf(t))
        + (entry.Direction == TradeDirection.Buy ? pending.IncomingOf(def, entry.Filter) : 0);

    /// <summary>
    /// Whether <paramref name="entry"/> counts <paramref name="thing"/> given whether the game
    /// lets it be sold. A sell entry only counts what can be sold, or the unsellable things would
    /// add to the surplus and the sellable ones be sold past the threshold.
    /// </summary>
    private static bool CountsToward(TradeEntry entry, Thing thing) =>
        entry.Direction == TradeDirection.Sell
            ? !TradeEntry.IsUnsellableItem(thing)
                && CanBeSoldFromHolder(thing)
                && !(thing is Pawn { RaceProps.Animal: true } pawn && pawn.IsFormingCaravan())
            : entry.CountUnsellable || !TradeEntry.IsUnsellableItem(thing);

    /// <summary>
    /// Creates an entry for <paramref name="thing"/> or, if that's <see langword="null"/>,
    /// <paramref name="category"/>, whose count starts at the stock it is compared against, so it
    /// trades nothing until that stock changes.
    /// </summary>
    internal TradeEntry NewEntry(
        ThingDef? thing,
        ThingCategoryDef? category,
        TradeDirection direction
    )
    {
        var entry =
            thing != null ? new TradeEntry(thing, direction) : new TradeEntry(category!, direction);
        var pending = PendingDeals;
        entry.Count = entry.ResolvedThingDefs.Sum(d => ComputeStockFor(entry, d, pending));
        return entry;
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<TradingWorkData?> data
    )
    {
        // Pruning stale suppression entries is read-only bookkeeping, so it's safe to do while
        // gathering (see ManagerJob_Power.GatherJobDataCoroutine for the template this
        // mirrors). No trade decisions happen here - that's WorkGiver_Trading/JobDriver_Trading's
        // job, entirely independently (see ComputeDesiredTrade below).
        PruneSuppression();

        if (!ColonyManagerReduxMod.Settings.RecordHistoricalData)
        {
            if (JobState != ManagerJobState.Completed)
            {
                JobState = ManagerJobState.Completed;
            }
            yield break;
        }

        JobState = ManagerJobState.Active;

        data.Value = new TradingWorkData();
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        TradingWorkData data,
        Boxed<bool> workDone
    )
    {
        // All the actual work happened during gather; there's nothing left to apply.
        workDone.Value = true;
        yield break;
    }

    // ---- Pure trade-quantity math, unit-tested directly (see TradeMathTests) ----

    /// <summary>
    /// Computes the signed quantity this job wants to trade for a single target given its
    /// current colony stock and thresholds: positive means "sell this much surplus", negative
    /// means "buy this much shortfall", 0 means "do nothing".
    /// </summary>
    /// <remarks>
    /// "Sell over X" means sell the surplus down to X; "buy under X" means buy so the stock goes
    /// up to X. When both thresholds are set they're assumed valid (sell-over &gt;= buy-under, enforced by the tab UI via
    /// <see cref="TradeEntry.IsValidThreshold"/>), so a given stock level triggers at most one of
    /// the two branches.
    /// </remarks>
    internal static int ComputeDesiredSignedCount(
        int currentStock,
        int? sellOverCount,
        int? buyUnderCount
    ) =>
        sellOverCount is int sellOver && currentStock > sellOver ? currentStock - sellOver
        : buyUnderCount is int buyUnder && currentStock < buyUnder ? -(buyUnder - currentStock)
        : 0;

    /// <summary>
    /// Distributes <paramref name="totalDesired"/> units across <paramref name="members"/> in
    /// priority order (highest <c>UnitValue</c> first when <paramref name="highestValueFirst"/>
    /// is <see langword="true"/> - used for selling a category's surplus; lowest first when
    /// <see langword="false"/> - used for buying a category's shortfall), taking as much as each
    /// member's <c>Available</c> allows before moving on to the next.
    /// </summary>
    internal static List<(ThingDef Def, int Count)> DistributeAcrossCategoryMembers(
        IReadOnlyList<(ThingDef Def, int Available, float UnitValue)> members,
        int totalDesired,
        bool highestValueFirst
    )
    {
        ArgumentNullException.ThrowIfNull(members);

        var ordered = highestValueFirst
            ? members.OrderByDescending(m => m.UnitValue)
            : members.OrderBy(m => m.UnitValue);

        var result = new List<(ThingDef, int)>();
        var remaining = totalDesired;
        foreach (var member in ordered)
        {
            if (remaining <= 0)
            {
                break;
            }

            var take = Math.Min(remaining, Math.Max(0, member.Available));
            if (take > 0)
            {
                result.Add((member.Def, take));
                remaining -= take;
            }
        }
        return result;
    }

    /// <summary>
    /// Claims up to <paramref name="count"/> units of <paramref name="things"/> not yet in
    /// <paramref name="claims"/>, adding them to it. Claims in order of
    /// <see cref="Verse.Thing.thingIDNumber"/>, so planning a trade and applying it to the deal
    /// pick the same things. Units <paramref name="pending"/> deals promise to traders are never
    /// claimed.
    /// </summary>
    internal static void ClaimUnits(
        IEnumerable<Thing> things,
        Dictionary<Thing, int> claims,
        int count,
        PendingOrbitalDeals pending
    )
    {
        ArgumentNullException.ThrowIfNull(things);
        ArgumentNullException.ThrowIfNull(claims);
        ArgumentNullException.ThrowIfNull(pending);

        var remaining = count;
        foreach (var thing in things.OrderBy(t => t.thingIDNumber))
        {
            if (remaining <= 0)
            {
                break;
            }

            var claimed = claims.GetValueOrDefault(thing);
            var take = Math.Min(remaining, thing.stackCount - pending.OwedOf(thing) - claimed);
            if (take > 0)
            {
                claims[thing] = claimed + take;
                remaining -= take;
            }
        }
    }

    /// <summary>
    /// Caps a set of desired buy quantities (each paired with its estimated per-unit silver
    /// cost) against <paramref name="availableSilver"/>, spending greedily in
    /// <paramref name="buyRequestsInPriorityOrder"/>'s given order (i.e. entry priority) so that
    /// earlier requests aren't starved by later ones. Returns the capped count for each request,
    /// in the same order.
    /// </summary>
    internal static int[] CapBuyQuantitiesBySilver(
        IReadOnlyList<(int DesiredCount, float UnitValue)> buyRequestsInPriorityOrder,
        float availableSilver
    )
    {
        ArgumentNullException.ThrowIfNull(buyRequestsInPriorityOrder);

        var result = new int[buyRequestsInPriorityOrder.Count];
        var remainingSilver = availableSilver;
        for (var i = 0; i < buyRequestsInPriorityOrder.Count; i++)
        {
            var (desired, unitValue) = buyRequestsInPriorityOrder[i];
            if (desired <= 0 || unitValue <= 0f || remainingSilver <= 0f)
            {
                continue;
            }

            var affordable = (int)(remainingSilver / unitValue);
            var take = Math.Min(desired, affordable);
            if (take <= 0)
            {
                continue;
            }

            result[i] = take;
            remainingSilver -= take * unitValue;
        }
        return result;
    }

    /// <summary>
    /// Caps the buys and sells of a single trade together, so each side can pay for the other:
    /// buys cost no more than <paramref name="colonySilver"/> plus what the sells earn, and sells
    /// earn no more than <paramref name="traderSilver"/> plus what the buys cost. Each side spends
    /// greedily in its given (priority) order, as <see cref="CapBuyQuantitiesBySilver"/> and
    /// <see cref="CapSellQuantitiesByTraderFunds"/> do. Returns the capped counts, in the same
    /// orders.
    /// </summary>
    internal static (int[] Buys, int[] Sells) CapTradeByFunds(
        IReadOnlyList<(int DesiredCount, float UnitValue)> buysInPriorityOrder,
        IReadOnlyList<(int DesiredCount, float UnitValue)> sellsInPriorityOrder,
        float colonySilver,
        float traderSilver
    )
    {
        ArgumentNullException.ThrowIfNull(buysInPriorityOrder);
        ArgumentNullException.ThrowIfNull(sellsInPriorityOrder);

        var buys = buysInPriorityOrder.Select(b => Math.Max(0, b.DesiredCount)).ToArray();
        var sells = sellsInPriorityOrder.Select(s => Math.Max(0, s.DesiredCount)).ToArray();

        // Each pass only ever lowers counts, so this settles once neither side changes.
        while (true)
        {
            var sellValue = Value(sells, sellsInPriorityOrder);
            var nextBuys = CapBuyQuantitiesBySilver(
                [.. buys.Select((count, i) => (count, buysInPriorityOrder[i].UnitValue))],
                Math.Max(0f, colonySilver) + sellValue
            );
            var nextSells = CapSellQuantitiesByTraderFunds(
                [.. sells.Select((count, i) => (count, sellsInPriorityOrder[i].UnitValue))],
                traderSilver,
                Value(nextBuys, buysInPriorityOrder)
            );
            if (nextBuys.SequenceEqual(buys) && nextSells.SequenceEqual(sells))
            {
                return (buys, sells);
            }
            buys = nextBuys;
            sells = nextSells;
        }

        static float Value(int[] counts, IReadOnlyList<(int DesiredCount, float UnitValue)> items)
        {
            var value = 0f;
            for (var i = 0; i < counts.Length; i++)
            {
                value += counts[i] * Math.Max(0f, items[i].UnitValue);
            }
            return value;
        }
    }

    /// <summary>
    /// Caps desired sell quantities (each paired with its per-unit silver value) so the trader
    /// can pay for them: its own <paramref name="traderSilver"/> plus <paramref name="buyCost"/>,
    /// the silver we hand back for goods we buy from it. Spends greedily in the given (priority)
    /// order. Takes the deal's real per-unit sale prices.
    /// </summary>
    internal static int[] CapSellQuantitiesByTraderFunds(
        IReadOnlyList<(int DesiredCount, float UnitValue)> sellsInPriorityOrder,
        float traderSilver,
        float buyCost
    )
    {
        ArgumentNullException.ThrowIfNull(sellsInPriorityOrder);

        var result = new int[sellsInPriorityOrder.Count];
        var remaining = Math.Max(0f, traderSilver) + Math.Max(0f, buyCost);
        for (var i = 0; i < sellsInPriorityOrder.Count; i++)
        {
            var (desired, unitValue) = sellsInPriorityOrder[i];
            if (desired <= 0)
            {
                continue;
            }
            if (unitValue <= 0f)
            {
                result[i] = desired;
                continue;
            }

            var take = Math.Min(desired, (int)(remaining / unitValue));
            if (take <= 0)
            {
                continue;
            }

            result[i] = take;
            remaining -= take * unitValue;
        }
        return result;
    }

    // ---- Orchestration: combines the pure math above with live game/trader state ----

    /// <summary>
    /// The colony's silver, counted the same way as its stock of traded goods (see
    /// <see cref="IsAvailableStock"/>), so forbidden silver is left out.
    /// </summary>
    internal int ColonySilver => ComputeColonyStock(ThingDefOf.Silver);

    /// <summary>
    /// The colony silver this job may spend on purchases beyond what its sales earn:
    /// <see cref="ColonySilver"/> above <see cref="ReserveSilver"/>, less what pending deals
    /// promise to traders.
    /// </summary>
    internal int AvailableSilverForBuying =>
        Math.Max(
            0,
            ColonySilver - PendingDeals.OwedSilver(IsAvailableStock) - Math.Max(0, ReserveSilver)
        );

    /// <summary>
    /// Whether a trader of <paramref name="kind"/> buys <paramref name="def"/> from the colony.
    /// The game lets any sellable item be put on a deal, but traders only buy what they stock.
    /// </summary>
    internal static bool TraderBuysKind(TraderKindDef? kind, ThingDef def) =>
        kind?.WillTrade(def) == true;

    /// <summary>
    /// Whether traders of <paramref name="kind"/> can have <paramref name="def"/> for sale. Some
    /// of what <see cref="TraderKindDef.WillTrade"/> accepts is only ever bought by them.
    /// </summary>
    internal static bool TraderSellsKind(TraderKindDef kind, ThingDef def) =>
        kind.stockGenerators.Any(g => g.TradeabilityFor(def).TraderCanSell());

    /// <summary>What an entry covers, regardless of how many of it are wanted.</summary>
    private readonly record struct EntryTarget(
        bool Sells,
        ThingDef? Thing,
        ThingCategoryDef? Category,
        TradeEntry.ItemTraits Traits
    );

    private List<EntryTarget> _dealsInWantedGoodsTargets = [];
    private readonly Dictionary<TraderKindDef, bool> _dealsInWantedGoods = [];

    /// <summary>
    /// Whether traders of <paramref name="kind"/> deal in anything this job wants to trade: they
    /// buy something a sell entry covers or an animal marked for trade, or can sell something a
    /// buy entry covers. Says nothing about what a particular trader has in stock. Cached per
    /// kind until what the entries cover or which kinds of animals are marked changes.
    /// </summary>
    internal bool DealsInWantedGoods(TraderKindDef kind)
    {
        var markedDefs = MarkedForTradeDefs.OrderBy(d => d.shortHash).ToList();
        List<EntryTarget> targets =
        [
            .. markedDefs.Select(d => new EntryTarget(true, d, null, TradeEntry.AllTraits)),
            .. SellEntries.Select(e => new EntryTarget(true, e.Thing, e.Category, e.AllowedTraits)),
            .. BuyEntries.Select(e => new EntryTarget(false, e.Thing, e.Category, e.AllowedTraits)),
        ];
        if (!targets.SequenceEqual(_dealsInWantedGoodsTargets))
        {
            _dealsInWantedGoodsTargets = targets;
            _dealsInWantedGoods.Clear();
        }

        if (!_dealsInWantedGoods.TryGetValue(kind, out var result))
        {
            result =
                SellEntries
                    .Where(e => e.HasTarget)
                    .SelectMany(e => e.ResolvedThingDefs)
                    .Concat(markedDefs)
                    .Any(d => d.tradeability.PlayerCanSell() && TraderBuysKind(kind, d))
                || BuyEntries
                    .Where(e => e.HasTarget)
                    .SelectMany(e => e.ResolvedThingDefs)
                    .Any(d => TraderSellsKind(kind, d));
            _dealsInWantedGoods[kind] = result;
        }
        return result;
    }

    /// <summary>
    /// The items of a <see cref="ThingDef"/> that pass an entry's sell or buy
    /// <see cref="TradeItemFilter"/>, or only the animals marked for trade if
    /// <see cref="MarkedForTrade"/>.
    /// </summary>
    internal readonly record struct TradeGood(
        ThingDef Def,
        TradeItemFilter Filter,
        bool MarkedForTrade = false
    );

    /// <summary>
    /// Computes what this job wants to buy/sell against <paramref name="trader"/> right now:
    /// one entry per <see cref="ThingDef"/> and filter, positive count meaning "sell this many",
    /// negative meaning "buy this many". Animals marked for trade come first, whatever the
    /// entries say. Each entry counts only the items that pass its own
    /// filter (see <see cref="ComputeStockFor"/>), less those already being sold, or plus
    /// those earlier buy entries buy.
    /// Synchronous, and scans the colony's stock of everything the entries resolve to, so anything
    /// that asks often must use <see cref="CachedHasAnyCurrentTradeOpportunity"/>.
    /// </summary>
    internal List<(TradeGood Good, int SignedCount)> ComputeDesiredTrade(
        ITrader trader,
        Pawn negotiator
    )
    {
        ArgumentNullException.ThrowIfNull(trader);
        ArgumentNullException.ThrowIfNull(negotiator);

        var pending = PendingDeals;
        var traderGoods = trader
            .Goods.GroupBy(TradedDefOf)
            .ToDictionary(g => g.Key, g => g.ToList());
        var sellable = trader
            .ColonyThingsWillingToBuy(negotiator)
            .Where(t =>
                pending.OwedOf(t) < t.stackCount
                && TraderBuysKind(trader.TraderKind, TradedDefOf(t))
            )
            .ToList();
        var colonyGoods = sellable
            .Where(IsAvailableStock)
            .GroupBy(TradedDefOf)
            .ToDictionary(g => g.Key, g => g.ToList());

        var sellClaims = new Dictionary<Thing, int>();
        var buyClaims = new Dictionary<Thing, int>();

        static int Claimed(Dictionary<Thing, int> claims, ThingDef def, TradeItemFilter filter)
        {
            return claims
                .Where(c => TradedDefOf(c.Key) == def && filter.Allows(c.Key))
                .Sum(c => c.Value);
        }

        int StockAfterSells(TradeEntry entry, ThingDef def)
        {
            // Animals marked for trade can be claimed outside the stock area, where they don't
            // count as the entry's stock.
            return ComputeStockFor(entry, def, pending)
                - sellClaims
                    .Where(c =>
                        TradedDefOf(c.Key) == def
                        && entry.Filter.Allows(c.Key)
                        && IsAvailableStock(c.Key)
                    )
                    .Sum(c => c.Value);
        }

        int StockAfterBuys(TradeEntry entry, ThingDef def)
        {
            return ComputeStockFor(entry, def, pending) + Claimed(buyClaims, def, entry.Filter);
        }

        int TraderStock(ThingDef def, TradeItemFilter filter)
        {
            return traderGoods.TryGetValue(def, out var goods)
                ? goods.Where(filter.Allows).Sum(t => t.stackCount)
                : 0;
        }

        var sellPlan = new List<(TradeGood Good, int Count)>();
        var buyRequests = new List<(TradeGood Good, int Desired, float UnitValue)>();

        foreach (
            var marked in sellable
                .Where(t => IsMarkedForTrade(t) && TradeUtility.PlayerSellableNow(t, trader))
                .GroupBy(t => t.def)
        )
        {
            var count = marked.Count();
            sellPlan.Add(
                (new TradeGood(marked.Key, TradeItemFilter.All, MarkedForTrade: true), count)
            );
            ClaimUnits(marked, sellClaims, count, pending);
        }

        foreach (var entry in SellEntries)
        {
            var resolvedDefs = entry.HasTarget ? entry.ResolvedThingDefs.ToList() : [];
            if (resolvedDefs.Count == 0)
            {
                continue;
            }

            var filter = entry.Filter;
            var surplus = ComputeDesiredSignedCount(
                resolvedDefs.Sum(d => StockAfterSells(entry, d)),
                entry.Count,
                null
            );
            if (surplus > 0)
            {
                var members = resolvedDefs
                    .Where(colonyGoods.ContainsKey)
                    .Select(d =>
                        (Def: d, Available: StockAfterSells(entry, d), UnitValue: d.BaseMarketValue)
                    )
                    .Where(m => m.Available > 0)
                    .ToList();
                foreach (
                    var (def, count) in DistributeAcrossCategoryMembers(
                        members,
                        surplus,
                        highestValueFirst: true
                    )
                )
                {
                    sellPlan.Add((new TradeGood(def, filter), count));
                    ClaimUnits(
                        colonyGoods[def]
                            .Where(t =>
                                filter.Allows(t) && TradeUtility.PlayerSellableNow(t, trader)
                            ),
                        sellClaims,
                        count,
                        pending
                    );
                }
            }
        }

        foreach (var entry in BuyEntries)
        {
            var resolvedDefs = entry.HasTarget ? entry.ResolvedThingDefs.ToList() : [];
            if (resolvedDefs.Count == 0)
            {
                continue;
            }

            var filter = entry.Filter;
            var shortfall = -ComputeDesiredSignedCount(
                resolvedDefs.Sum(d => StockAfterBuys(entry, d)),
                null,
                entry.Count
            );
            if (shortfall > 0)
            {
                var members = resolvedDefs
                    .Select(d =>
                        (
                            Def: d,
                            Available: TraderStock(d, filter) - Claimed(buyClaims, d, filter),
                            UnitValue: d.BaseMarketValue
                        )
                    )
                    .Where(m => m.Available > 0 && m.UnitValue > 0f)
                    .ToList();
                foreach (
                    var (def, count) in DistributeAcrossCategoryMembers(
                        members,
                        shortfall,
                        highestValueFirst: false
                    )
                )
                {
                    buyRequests.Add((new TradeGood(def, filter), count, def.BaseMarketValue));
                    ClaimUnits(traderGoods[def].Where(filter.Allows), buyClaims, count, pending);
                }
            }
        }

        // Actual buy/sell prices depend on the live trade session (negotiator, trader, the items
        // themselves), so how much can be afforded is settled against the real deal in
        // JobDriver_Trading. Here we only skip trades that can't possibly be paid for at all.
        return AssembleTrade(
            sellPlan,
            buyRequests,
            AvailableSilverForBuying,
            TraderStock(ThingDefOf.Silver, TradeItemFilter.All)
        );
    }

    /// <summary>
    /// Combines the planned sells and buys into the signed list <see cref="ComputeDesiredTrade"/>
    /// returns (sells first, then buys negated). Buys are dropped when there's neither silver nor
    /// a sell to pay with. Sells are dropped when the trader has no silver and there's no buy to
    /// fund them with.
    /// </summary>
    internal static List<(TDef Def, int SignedCount)> AssembleTrade<TDef>(
        List<(TDef Def, int Count)> sellPlan,
        List<(TDef Def, int Desired, float UnitValue)> buyRequests,
        int availableSilver,
        int traderSilver
    )
    {
        var traderCanPay = sellPlan.Count > 0 && (traderSilver > 0 || buyRequests.Count > 0);
        var canBuy = buyRequests.Count > 0 && (availableSilver > 0 || traderCanPay);

        var result = new List<(TDef Def, int SignedCount)>();
        if (traderCanPay)
        {
            result.AddRange(sellPlan.Select(s => (s.Def, s.Count)));
        }
        if (canBuy)
        {
            result.AddRange(buyRequests.Select(r => (r.Def, -r.Desired)));
        }
        return result;
    }

    /// <summary>
    /// Orbital traders currently orbiting and willing to trade, excluding any already suppressed
    /// for this visit or recently refusing comms.
    /// </summary>
    internal IEnumerable<TradeShip> CandidateTradeShips() =>
        Manager
            .map.passingShipManager.passingShips.OfType<TradeShip>()
            .Where(ts =>
                ts.CanTradeNow
                && !IsSuppressed(ts)
                && !IsRefusingComms(ts)
                && OrbitalTradeIntegration.Current.WillTrade(ts)
            );

    /// <summary>
    /// Visiting trader pawns (caravans and other visitors, possibly several per lord) that have
    /// arrived (see <see cref="IsAvailableToTrade(Pawn, Lord)"/>), haven't been dismissed by the
    /// player, and aren't already suppressed for this visit.
    /// </summary>
    internal IEnumerable<Pawn> CandidateCaravanTraders() =>
        Manager.map.mapPawns.AllPawnsSpawned.Where(p =>
            p.CanTradeNow
            && !p.mindState.traderDismissed
            && p.GetLord() is { } lord
            && IsAvailableToTrade(p, lord)
            && !IsSuppressed(p)
        );

    /// <summary>
    /// Whether <paramref name="trader"/> trades in silver and the game lets
    /// <paramref name="negotiator"/> trade with it. Some traders, such as the Empire's, only deal
    /// with holders of a royal trading permit, and its tribute collectors pay in royal favor.
    /// </summary>
    internal static bool MayTradeWith(Pawn negotiator, ITrader trader) =>
        trader.TradeCurrency == TradeCurrency.Silver
        && negotiator.CanTradeWith(trader.Faction, trader.TraderKind).Accepted;

    /// <summary>
    /// Whether <paramref name="negotiator"/> should go and talk to <paramref name="trader"/>: the
    /// game lets them trade, and the trader's kind deals in something the entries cover. Colonists
    /// can tell what kind of trader it is, but only learn what it has by talking to it, so this
    /// doesn't depend on there being a trade to make.
    /// </summary>
    internal bool ShouldApproach(Pawn negotiator, ITrader trader) =>
        MayTradeWith(negotiator, trader) && DealsInWantedGoods(trader.TraderKind);

    /// <summary>
    /// Whether there's currently any trader on the map this job has a trade to make with, and
    /// a colonist who may trade with them. This plans a trade per trader, so anything that asks
    /// every frame must use <see cref="CachedHasAnyCurrentTradeOpportunity"/>.
    /// </summary>
    internal bool HasAnyCurrentTradeOpportunity() =>
        CandidateTradeShips()
            .Concat<ITrader>(CandidateCaravanTraders())
            .Any(trader =>
                Manager.map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p =>
                    MayTradeWith(p, trader)
                )
                    is { } negotiator
                && ComputeDesiredTrade(trader, negotiator).Count > 0
            );

    /// <summary>
    /// How many ticks <see cref="CachedHasAnyCurrentTradeOpportunity"/> stays fresh.
    /// </summary>
    internal const int TradeOpportunityCacheTicks = 250;

    private readonly CachedValue<bool> _cachedTradeOpportunity;

    /// <summary>
    /// <see cref="HasAnyCurrentTradeOpportunity"/>, recomputed at most once every
    /// <see cref="TradeOpportunityCacheTicks"/> ticks unless invalidated, used for the Overview
    /// tab's at-a-glance status (see <see cref="ManagerTab_Trading.GetSubLabel"/>).
    /// </summary>
    internal bool CachedHasAnyCurrentTradeOpportunity => _cachedTradeOpportunity.Value;

    /// <summary>
    /// Makes <see cref="CachedHasAnyCurrentTradeOpportunity"/> recompute on its next use. Needed
    /// after changes the player can make while the game is paused, since the cache ages in ticks.
    /// </summary>
    internal void InvalidateTradeOpportunity() => _cachedTradeOpportunity.Invalidate();

    public override void PostImport()
    {
        base.PostImport();

        // Entries whose target isn't loaded are kept as long as it's known what they're for.
        _ = _sellEntries.RemoveAll(e => !e.HasTarget && e.MissingTargetName == null);
        _ = _buyEntries.RemoveAll(e => !e.HasTarget && e.MissingTargetName == null);

        // A map has only one trading job. One that's already there and has entries stays, and
        // takes over this job's entries for targets it doesn't cover.
        var otherJobs = Manager
            .JobTracker.JobsOfType<ManagerJob_Trading>()
            .Where(j => j != this)
            .ToList();
        var remainingJob =
            otherJobs.FirstOrDefault(j => j.AllEntries.Any())
            ?? (AllEntries.Any() ? this : otherJobs.FirstOrDefault(j => !j.IsUnusedAutoCreatedJob))
            ?? this;
        foreach (var extraJob in otherJobs.Append(this).Where(j => j != remainingJob))
        {
            remainingJob.AddEntriesForNewTargets(extraJob);
            Manager.JobTracker.Delete(extraJob, false);
        }
    }

    /// <summary>
    /// Adds the entries of <paramref name="other"/> whose thing or category none of this job's
    /// entries target, whether they sell or buy it.
    /// </summary>
    internal void AddEntriesForNewTargets(ManagerJob_Trading other)
    {
        var ownEntries = AllEntries.ToList();
        bool IsNewTarget(TradeEntry entry)
        {
            return (entry.HasTarget || entry.MissingTargetName != null)
                && !ownEntries.Any(entry.SharesTargetWith);
        }

        _sellEntries.AddRange(other._sellEntries.Where(IsNewTarget));
        _buyEntries.AddRange(other._buyEntries.Where(IsNewTarget));
    }

    private string? _tmpStockAreaLabel;

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Collections.Look(ref _sellEntries, "sellEntries", LookMode.Deep);
        _sellEntries ??= [];
        Scribe_Collections.Look(ref _buyEntries, "buyEntries", LookMode.Deep);
        _buyEntries ??= [];

        Scribe_Values.Look(ref Mode, "mode", TradeMode.PreTrade);
        Scribe_Values.Look(ref ReserveSilver, "reserveSilver");
        Scribe_Values.Look(ref ExcludeImpairedPawns, "excludeImpairedPawns", true);
        Scribe_Values.Look(ref SendAutoTradeLetter, "sendAutoTradeLetter");

        if (Manager.ScribeSameMapData)
        {
            Scribe_References.Look(ref StockArea, "stockArea");

            Scribe_Collections.Look(
                ref _suppressedTraders,
                "suppressedTraders",
                LookMode.Reference
            );
            _suppressedTraders ??= [];
            Scribe_Collections.Look(
                ref _suppressedTradeShips,
                "suppressedTradeShips",
                LookMode.Reference
            );
            _suppressedTradeShips ??= [];
            // Ships that left before the save resolve to null and are dropped.
            Scribe_Collections.Look(
                ref _refusedCommsTradeShips,
                "refusedCommsTradeShips",
                LookMode.Reference,
                LookMode.Value,
                ref _tmpRefusedCommsShips,
                ref _tmpRefusedCommsUntil,
                logNullErrors: false
            );
            _refusedCommsTradeShips ??= [];
        }
        else
        {
            Utilities.Scribe_AreaByLabel(
                ref StockArea,
                ref _tmpStockAreaLabel,
                "stockArea",
                Manager.map.areaManager
            );
        }

        if (Manager.ScribeSameGameData)
        {
            Scribe_Deep.Look(ref tradeVolumeHistory, "tradeVolumeHistory");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                // Null if it wasn't saved or can't be read. PostLoadInit adds the chapters.
                tradeVolumeHistory ??= NewTradeVolumeHistory();
            }
        }

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            _ = _suppressedTraders.RemoveWhere(p => p == null);
            _ = _suppressedTradeShips.RemoveWhere(s => s == null);
            tradeVolumeHistory.UpdateThingDefs(AllResolvedThingDefs, removalsExpected: true);

            var missing = AllEntries
                .Select(e => e.MissingTargetName)
                .OfType<string>()
                .Distinct()
                .ToList();
            if (missing.Count > 0)
            {
                ColonyManagerReduxMod.Instance.LogWarning(
                    $"Job {GetUniqueLoadID()} can't trade {string.Join(", ", missing)}, "
                        + "no longer loaded. Its entries for them are kept."
                );
            }
        }
    }
}
