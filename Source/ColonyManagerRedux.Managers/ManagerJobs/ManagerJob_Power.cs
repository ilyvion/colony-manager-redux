// ManagerJob_Power.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
[CoroutineSettingsType]
internal sealed class ManagerJob_Power
    : ManagerJob<ManagerSettings_Power, ManagerJob_Power.PowerWorkData>
{
    // What GatherJobDataCoroutine decided about this run. RefreshLists is the only outcome that
    // leads to any work being reported as done.
    internal enum PowerJobOutcome
    {
        NoPoweredStationOnline,
        HistoricalDataRecordingDisabled,
        RefreshLists,
    }

    /// <summary>
    /// Carries the decision made by <see cref="GatherJobDataCoroutine"/> (which doesn't touch
    /// the game) to <see cref="ExecuteJobDataCoroutine"/> (which only needs to report that work
    /// was done - refreshing the trader/battery bookkeeping lists doesn't mutate the game, so
    /// it's done entirely during gather).
    /// </summary>
    internal sealed class PowerWorkData;

    [HotSwappable]
    [CoroutineSettingsType]
    public sealed class HistoryWorker : HistoryWorker<ManagerJob_Power>
    {
        public override bool UpdatesMax => true;

#pragma warning disable IDE0028 // Simplify collection initialization
        private readonly ConditionalWeakTable<
            ManagerJob_Power,
            CachedValue<(int current, int target)[]>
        > cachedTrades = new();
#pragma warning restore IDE0028 // Simplify collection initialization

        private CachedValue<(int current, int target)[]> GetCachedTradeForJob(
            ManagerJob_Power managerJob
        ) =>
            cachedTrades.GetValue(
                managerJob,
                job => new CachedValue<(int current, int target)[]>(job.GetCurrentTrade)
            );

        public override Coroutine GetCountForHistoryChapterCoroutine(
            ManagerJob_Power managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> count
        )
        {
            var cachedTrade = GetCachedTradeForJob(managerJob);
            var trade = cachedTrade.Value;

            count.Value =
                chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryProduction
                    ? Utilities.SaturatingIntSum(
                        trade.Where(i => i.current > 0).Select(i => i.current)
                    )
                : chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryConsumption
                    ? Utilities.SaturatingIntSum(
                        trade.Where(i => i.current < 0).Select(i => Utilities.SafeAbs(i.current))
                    )
                : chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryBatteries
                    ? Utilities.SaturatingIntSum(
                        managerJob.GetCurrentBatteries().Select(b => b.current)
                    )
                : throw new ArgumentException($"Unexpected chapterDef value {chapterDef.defName}");

            yield break;
        }

        public override Coroutine GetTargetForHistoryChapterCoroutine(
            ManagerJob_Power managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> target
        )
        {
            target.Value = 0;
            yield break;
        }

        public override Coroutine GetMaxForHistoryChapterCoroutine(
            ManagerJob_Power managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> max
        )
        {
            max.Value =
                chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryBatteries
                    ? Utilities.SaturatingToInt(
                        SumNested(managerJob._batteries, battery => battery.Props.storedEnergyMax)
                    )
                    : 0;
            yield break;
        }

        [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
        public override Coroutine HistoryUpdateCoroutine(ManagerJob_Power managerJob, int tick)
        {
            var ticksBetweenOperations =
                ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                    (Func<ManagerJob_Power, int, Coroutine>)HistoryUpdateCoroutine
                );

            yield return managerJob.RefreshBuildingLists().ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);
            yield return managerJob.RefreshCompLists().ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);

            var trade = GetCachedTradeForJob(managerJob).Value;
            managerJob.tradingHistory.UpdateThingCountAndMax(
                TraderDefs.Select((def, i) => (def, managerJob._traders[i].Count, 0))
            );

            managerJob.tradingHistory.Update(
                tick,
                [.. TraderDefs.Select((def, i) => (def, trade[i].current, trade[i].target))]
            );
        }
    }

    public static List<ThingDef> BatteryDefs => field ??= [.. GetBatteryDefs()];

    public static List<ThingDef> TraderDefs => field ??= [.. GetTraderDefs()];

    // Each refresh fills the matching scratch list and swaps it in once complete, so a save or
    // the UI never reads a list that a suspended refresh has only partly filled.
    private List<Building> _batteryBuildings = [];
    private List<Building> _traderBuildings = [];
    private List<List<CompPowerBattery>> _batteries = [];
    private List<List<CompPowerTrader>> _traders = [];
    private List<Building> _refreshBatteryBuildings = [];
    private List<Building> _refreshTraderBuildings = [];
    private List<List<CompPowerBattery>> _refreshBatteries = [];
    private List<List<CompPowerTrader>> _refreshTraders = [];

    private readonly CachedValue<int[]> cachedTradeCounts;
    private int[] CachedTradeCounts => cachedTradeCounts.Value;

    private int[] ComputeTradeCounts()
    {
        var (producerCount, consumerCount) = CountByOutputSign(_traders, i => i.PowerOutput);
        return [producerCount, consumerCount];
    }

    /// <summary>
    /// Counts how many items across <paramref name="groups"/> have a positive
    /// (<paramref name="outputSelector"/> &gt; 0, "producer") or negative ("consumer") output.
    /// Items with exactly zero output are counted as neither.
    /// </summary>
    internal static (int producers, int consumers) CountByOutputSign<T>(
        IEnumerable<IEnumerable<T>> groups,
        Func<T, float> outputSelector
    )
    {
        var flattened = groups.SelectMany(g => g).ToList();
        var producers = flattened.Count(i => outputSelector(i) > 0);
        var consumers = flattened.Count(i => outputSelector(i) < 0);
        return (producers, consumers);
    }

    /// <summary>
    /// Sums <paramref name="selector"/> across every item in every group of
    /// <paramref name="groups"/>, e.g. the battery-storage-max history chapter's sum across all
    /// battery-type groups' individual batteries.
    /// </summary>
    internal static float SumNested<T>(
        IEnumerable<IEnumerable<T>> groups,
        Func<T, float> selector
    ) => groups.Sum(group => group.Sum(selector));

    internal int ProducerCount => CachedTradeCounts[0];
    internal int ConsumerCount => CachedTradeCounts[1];

    private readonly CachedValue<int> cachedBatteryCount;
    private int CachedBatteryCount => cachedBatteryCount.Value;
    internal int BatteryCount => CachedBatteryCount;

    internal History tradingHistory;

    private readonly CachedValue<bool> _cachedAnyPoweredStationOnline = new(false, updated: false);
    public bool AnyPoweredStationOnline
    {
        get
        {
            if (_cachedAnyPoweredStationOnline.TryGetValue(out var value))
            {
                return value;
            }

            value = Manager
                .map.listerBuildings.AllBuildingsColonistOfClass<Building_ManagerStation>()
                .Select(t => t.TryGetComp<CompPowerTrader>())
                .Concat(
                    Manager
                        .map.listerBuildings.AllBuildingsColonistOfClass<Building_AIManager>()
                        .Select(t => t.TryGetComp<CompPowerTrader>())
                )
                .Any(c => c != null && c.PowerOn);
            _ = _cachedAnyPoweredStationOnline.Update(value);
            return value;
        }
    }

    public override bool IsTransferable => Manager.ScribeSameGameData;

    private bool _autoCreated;

    /// <summary>
    /// Gets or sets a value indicating whether this job was created automatically by
    /// <see cref="ManagerTab_Power.AddAutoCreatedJob"/>.
    /// </summary>
    internal bool AutoCreated
    {
        get => _autoCreated;
        set => _autoCreated = value;
    }

    public override bool IsUnusedAutoCreatedJob => _autoCreated && !HasBeenUpdated;

    public ManagerJob_Power(Manager manager)
        : base(manager)
    {
        cachedTradeCounts = new(ComputeTradeCounts);
        cachedBatteryCount = new(() => _batteries.SelectMany(b => b).Count());
        tradingHistory =
            Scribe.mode == LoadSaveMode.Inactive
                ? NewTradingHistory([
                    .. TraderDefs.Select(def => new ThingDefCount(
                        def,
                        manager.map.listerBuildings.AllBuildingsColonistOfDef(def).Count
                    )),
                ])
                : null!;
    }

    private static History NewTradingHistory(ThingDefCount[] thingCounts) =>
        new(thingCounts)
        {
            DrawOptions = false,
            DrawInlineLegend = false,
            YAxisSuffix = "W",
            DrawTargetLine = false,
        };

    public override string IsCompletedTooltip =>
        LanguageData.Energy.RecordHistoricalDataDisabled.CapitalizeFirst();

    public override IEnumerable<string> Targets => [];

    public override WorkTypeDef? WorkTypeDef => ManagerWorkTypeDefOf.Managing;

    public override void CleanUp(ManagerLog? jobLog)
    {
        // The power job is a map-wide singleton with nothing to clean up.
    }

    /// <summary>
    /// Decides what a run of the job should do based on whether any powered manager station is
    /// online and whether historical data recording is enabled.
    /// </summary>
    internal static PowerJobOutcome DeterminePowerJobOutcome(
        bool anyPoweredStationOnline,
        bool recordHistoricalData
    ) =>
        !anyPoweredStationOnline ? PowerJobOutcome.NoPoweredStationOnline
        : !recordHistoricalData ? PowerJobOutcome.HistoricalDataRecordingDisabled
        : PowerJobOutcome.RefreshLists;

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<PowerWorkData?> data
    )
    {
        var outcome = DeterminePowerJobOutcome(
            AnyPoweredStationOnline,
            ColonyManagerReduxMod.Settings.RecordHistoricalData
        );

        if (outcome == PowerJobOutcome.NoPoweredStationOnline)
        {
            yield break;
        }

        if (outcome == PowerJobOutcome.HistoricalDataRecordingDisabled)
        {
            if (JobState != ManagerJobState.Completed)
            {
                JobState = ManagerJobState.Completed;
            }
            yield break;
        }

        JobState = ManagerJobState.Active;

        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, AnyBoxed<PowerWorkData?>, Coroutine>)GatherJobDataCoroutine
            );

        // Refreshing these lists only updates the job's own bookkeeping fields (_traderBuildings,
        // _batteryBuildings, _traders, _batteries) from a read-only query of the map's buildings;
        // it doesn't change anything in the game itself, so it's safe to do while gathering.
        yield return RefreshBuildingLists(jobLog).ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);
        yield return RefreshCompLists(jobLog).ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        data.Value = new PowerWorkData();
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        PowerWorkData data,
        Boxed<bool> workDone
    )
    {
        // All the actual work happened during gather; there's nothing left to apply.
        workDone.Value = true;
        yield break;
    }

    private static IEnumerable<ThingDef> GetTraderDefs() =>
        from td in DefDatabase<ThingDef>.AllDefsListForReading
        where td.HasCompOrChildCompOf(typeof(CompPowerTrader))
        select td;

    private static IEnumerable<ThingDef> GetBatteryDefs() =>
        from td in DefDatabase<ThingDef>.AllDefsListForReading
        where td.HasCompOrChildCompOf(typeof(CompPowerBattery))
        select td;

    private bool _isRefreshingBuildingLists;

    [CoroutineSettingsMethod]
    private Coroutine RefreshBuildingLists(ManagerLog? jobLog = null)
    {
        if (_isRefreshingBuildingLists)
        {
            yield return new ResumeWhenTrue(() => !_isRefreshingBuildingLists);
            yield break;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            RefreshBuildingLists
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                RefreshBuildingLists
            );

        _isRefreshingBuildingLists = true;
        using var _ = new DoOnDispose(() => _isRefreshingBuildingLists = false);

        var buildingsBefore = _traderBuildings.Count;
        var batteriesBefore = _batteryBuildings.Count;

        _refreshTraderBuildings.Clear();
        _refreshBatteryBuildings.Clear();

        foreach (var (def, i) in TraderDefs.Select((d, i) => (d, i)))
        {
            _refreshTraderBuildings.AddRange(
                Manager.map.listerBuildings.AllBuildingsColonistOfDef(def)
            );
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        foreach (var (def, i) in BatteryDefs.Select((d, i) => (d, i)))
        {
            _refreshBatteryBuildings.AddRange(
                Manager.map.listerBuildings.AllBuildingsColonistOfDef(def)
            );
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        (_traderBuildings, _refreshTraderBuildings) = (_refreshTraderBuildings, _traderBuildings);
        (_batteryBuildings, _refreshBatteryBuildings) = (
            _refreshBatteryBuildings,
            _batteryBuildings
        );
        _refreshTraderBuildings.Clear();
        _refreshBatteryBuildings.Clear();

        var buildingsAfter = _traderBuildings.Count;
        var batteriesAfter = _batteryBuildings.Count;

        if (buildingsBefore != buildingsAfter || batteriesBefore != batteriesAfter)
        {
            jobLog?.AddDetail(
                LanguageData.Energy.Logs.InventoriedBuildings(
                    buildingsBefore,
                    batteriesBefore,
                    buildingsAfter,
                    batteriesAfter
                )
            );
        }
    }

    private bool _isRefreshingCompLists;
    private readonly List<(IEnumerable<CompPowerTrader> traders, int i)> _refreshCompListTraders =
    [];
    private readonly List<Building> _refreshCompListBatteryBuildings = [];
    private readonly List<Building> _refreshCompListTraderBuildings = [];

    [CoroutineSettingsMethod]
    private Coroutine RefreshCompLists(ManagerLog? jobLog = null)
    {
        if (_isRefreshingCompLists)
        {
            yield return new ResumeWhenTrue(() => !_isRefreshingCompLists);
            yield break;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            RefreshCompLists
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(RefreshCompLists);

        _isRefreshingCompLists = true;
        using var _ = new DoOnDispose(() => _isRefreshingCompLists = false);
        using var _2 = new DoOnDispose(_refreshCompListTraders.Clear);
        using var _3 = new DoOnDispose(_refreshCompListBatteryBuildings.Clear);
        using var _4 = new DoOnDispose(_refreshCompListTraderBuildings.Clear);

        foreach (var traders in _refreshTraders)
        {
            traders.Clear();
        }
        foreach (var batteries in _refreshBatteries)
        {
            batteries.Clear();
        }

        // get list of power trader comps per def for consumers and producers.
        var compCounter = -1;

        TrimListTo(_refreshTraders, TraderDefs.Count);

        _refreshCompListTraderBuildings.Clear();
        _refreshCompListTraderBuildings.AddRange(_traderBuildings);

        var traderBuildingsByDef = _refreshCompListTraderBuildings.ToLookup(b => b.def);
        _refreshCompListTraders.Clear();
        _refreshCompListTraders.AddRange(
            TraderDefs.Select(
                (def, i) => (traderBuildingsByDef[def].Select(b => b.GetComp<CompPowerTrader>()), i)
            )
        );
        foreach (var (traders, i) in _refreshCompListTraders)
        {
            if (i == _refreshTraders.Count)
            {
                _refreshTraders.Add([]);
            }
            foreach (var comp in traders)
            {
                _refreshTraders[i].Add(comp);
                if (++compCounter > 0 && compCounter % operationsPerTick == 0)
                {
                    yield return new ResumeAfterTicks(ticksBetweenOperations);
                }
            }
        }

        TrimListTo(_refreshBatteries, BatteryDefs.Count);

        _refreshCompListBatteryBuildings.Clear();
        _refreshCompListBatteryBuildings.AddRange(_batteryBuildings);

        var batteryBuildingsByDef = _refreshCompListBatteryBuildings.ToLookup(b => b.def);
        foreach (
            var (batteries, i) in BatteryDefs.Select(
                (def, i) =>
                    (batteryBuildingsByDef[def].Select(b => b.GetComp<CompPowerBattery>()), i)
            )
        )
        {
            if (i == _refreshBatteries.Count)
            {
                _refreshBatteries.Add([]);
            }
            foreach (var comp in batteries)
            {
                _refreshBatteries[i].Add(comp);
                if (++compCounter > 0 && compCounter % operationsPerTick == 0)
                {
                    yield return new ResumeAfterTicks(ticksBetweenOperations);
                }
            }
        }

        (_traders, _refreshTraders) = (_refreshTraders, _traders);
        (_batteries, _refreshBatteries) = (_refreshBatteries, _batteries);
        foreach (var traders in _refreshTraders)
        {
            traders.Clear();
        }
        foreach (var batteries in _refreshBatteries)
        {
            batteries.Clear();
        }

        if (jobLog != null)
        {
            var tradersPerType = _traders
                .Where(cl => cl.Count > 0)
                .Select(cl => $" - {cl[0].parent.def.LabelCap}: {cl.Count}");
            var batteriesPerType = _batteries
                .Where(cl => cl.Count > 0)
                .Select(cl => $" - {cl[0].parent.def.LabelCap}: {cl.Count}");
            jobLog?.AddDetail(
                LanguageData.Energy.Logs.InventoriedBuildingPerType(
                    string.Join("\n", tradersPerType),
                    string.Join("\n", batteriesPerType)
                )
            );
        }
    }

    private (int current, int max)[] GetCurrentBatteries() =>
        [
            .. _batteries.Select(list =>
                (
                    Utilities.SaturatingToInt(list.Sum(battery => battery.StoredEnergy)),
                    Utilities.SaturatingToInt(list.Sum(battery => battery.Props.storedEnergyMax))
                )
            ),
        ];

    private (int current, int target)[] GetCurrentTrade() =>
        [
            .. _traders.Select(list =>
                (
                    Utilities.SaturatingToInt(
                        list.Sum(trader => trader.PowerOn ? trader.PowerOutput : 0f)
                    ),
                    0
                )
            ),
        ];

    public override void ExposeData()
    {
        base.ExposeData();

        if (Manager.ScribeSameMapData)
        {
            Scribe_Collections.Look(ref _traderBuildings, "traders", LookMode.Reference);
            Scribe_Collections.Look(ref _batteryBuildings, "batteries", LookMode.Reference);
        }
        if (Manager.ScribeSameGameData)
        {
            Scribe_Values.Look(ref _autoCreated, "autoCreated");
            Scribe_Deep.Look(ref tradingHistory, "tradingHistory");
        }
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            // Null if it wasn't saved or can't be read. PostLoadInit adds the chapters.
            tradingHistory ??= NewTradingHistory([]);
        }

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            tradingHistory.UpdateThingDefs(TraderDefs);
            _traderBuildings.RemoveWhere(b => b == null);
            _batteryBuildings.RemoveWhere(b => b == null);
            RefreshListsOrLogError(RefreshCompLists(), "comp lists", "loading");
        }
    }

    // The map's buildings are only spawned after PostLoadInit, so this is the first point where
    // the lists can be rebuilt from the map instead of trusting the saved ones.
    protected override void FinalizeInit()
    {
        base.FinalizeInit();

        RefreshListsOrLogError(RefreshBuildingLists(), "building lists", "loading");
        RefreshListsOrLogError(RefreshCompLists(), "comp lists", "loading");
    }

    public override void PostImport()
    {
        base.PostImport();

        var otherJobs = Manager
            .JobTracker.JobsOfType<ManagerJob_Power>()
            .Where(j => j != this)
            .ToList();
        var remainingJob = PickSurvivor(this, otherJobs, j => j.AnyPoweredStationOnline);

        if (remainingJob != this)
        {
            // We got imported to a map that already has a valid power job, so we need to delete our job
            // (and any other duplicates that may have accumulated).
            ColonyManagerReduxMod.Instance.LogDebug(
                $"ManagerJob_Power.PostImport: Deleting {this} because another power job is already present."
            );
            Manager.JobTracker.Delete(this, false);
        }
        foreach (var extraJob in otherJobs.Where(j => j != remainingJob))
        {
            if (remainingJob == this)
            {
                // We got imported to a map that has power job(s), but none have powered stations online,
                // so we replace them all with our job.
                ColonyManagerReduxMod.Instance.LogDebug(
                    $"ManagerJob_Power.PostImport: Replacing {extraJob} with {this} because it has no powered stations online."
                );
            }
            Manager.JobTracker.Delete(extraJob, false);
        }

        _cachedAnyPoweredStationOnline.Invalidate();
        RefreshListsOrLogError(RefreshBuildingLists(), "building lists", "importing");
        RefreshListsOrLogError(RefreshCompLists(), "comp lists", "importing");
    }

    // A failed refresh leaves the lists partly refreshed until the next refresh of a job run or
    // history update; throwing here would break loading or importing.
    internal void RefreshListsOrLogError(Coroutine refresh, string lists, string after) =>
        _ = refresh.RunImmediatelyToCompletionOrLogError(
            $"Refreshing the {lists} of power job {GetUniqueLoadID()} on map {Manager.map} "
                + $"after {after} it"
        );

    /// <summary>
    /// Picks which of <paramref name="current"/> or <paramref name="others"/> should survive a
    /// post-import deduplication: the first online job among <paramref name="others"/>, or
    /// <paramref name="current"/> if none of them are online.
    /// </summary>
    internal static T PickSurvivor<T>(T current, IReadOnlyList<T> others, Func<T, bool> isOnline)
        where T : class => others.FirstOrDefault(isOnline) ?? current;

    /// <summary>
    /// Removes trailing entries from <paramref name="list"/> so its length matches
    /// <paramref name="newCount"/>. No-op if <paramref name="list"/> is already that length or
    /// shorter.
    /// </summary>
    internal static void TrimListTo<T>(List<T> list, int newCount)
    {
        if (newCount < list.Count)
        {
            list.RemoveRange(newCount, list.Count - newCount);
        }
    }
}
