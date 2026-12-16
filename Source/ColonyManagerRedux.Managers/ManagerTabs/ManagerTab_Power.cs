// ManagerTab_Power.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerTab_Power(Manager manager)
    : ManagerTab<ManagerJob_Power, ManagerSettings_Power>(manager)
{
    private readonly ScrollViewStatus _consumptionScrollViewStatus = new();

    private readonly ScrollViewStatus _overallScrollViewStatus = new();

    private readonly ScrollViewStatus _productionScrollViewStatus = new();

    private readonly DetailedLegendRenderer _detailedLegendRendererTrading = new()
    {
        DrawInfoInBar = true,
        DrawMaxMarkers = true,
    };
    private readonly DetailedLegendRenderer _detailedLegendRendererOverall = new()
    {
        DrawIcons = false,
        DrawInfoInBar = true,
        DrawMaxMarkers = true,
        MaxPerChapter = true,
    };

    public override string DisabledReason =>
        !ResearchedFinished ? (string)"ColonyManagerRedux.Energy.NotResearched".Translate()
        : !SelectedJob.AnyPoweredStationOnline
            ? (string)"ColonyManagerRedux.Energy.NoPoweredStation".Translate()
        : !ColonyManagerReduxMod.Settings.RecordHistoricalData
            ? (string)"ColonyManagerRedux.Energy.RecordHistoricalDataDisabled".Translate()
        : "Not sure. It should be enabled? Send a bug report.";

    internal new ManagerJob_Power SelectedJob
    {
        get
        {
            // A gravship landing can replace the selected job.
            if (
                (base.SelectedJob is not { } selected || !Manager.JobTracker.HasJob(selected))
                && ResearchedFinished
            )
            {
                var job = Manager.JobTracker.JobsOfType<ManagerJob_Power>().SingleOrDefault();
                if (job == null)
                {
                    ColonyManagerReduxMod.Instance.LogVerboseMessage(
                        "No power job found, creating a new one. This is expected if you just researched Power Management."
                    );
                    job = AddAutoCreatedJob(Manager, Def, ManagerSettings.AutoSuspendOnNonHomeMaps);
                    Selected = job;
                }
                else
                {
                    Selected = job;
                }
            }
            // We've ensured that SelectedJob is never null by setting Selected above.
            return base.SelectedJob!;
        }
    }

    public override bool Enabled =>
        ResearchedFinished
        && SelectedJob.AnyPoweredStationOnline
        && ColonyManagerReduxMod.Settings.RecordHistoricalData;

    protected override bool CreateNewSelectedJobOnMake => false;

    public static bool ResearchedFinished => ManagerResearchProjectDefOf.PowerManagement.IsFinished;

    /// <summary>
    /// Creates the map's Power job, adds it to <paramref name="manager"/>'s tracker and marks it
    /// as auto-created.
    /// </summary>
    internal static ManagerJob_Power AddAutoCreatedJob(
        Manager manager,
        ManagerDef def,
        bool autoSuspendOnNonHomeMaps
    )
    {
        var job = manager.NewJob<ManagerJob_Power>(def);
        manager.JobTracker.Add(job);
        job.IsManaged = true;
        job.IsSuspended = ShouldStartSuspended(
            autoSuspendOnNonHomeMaps,
            MapIsActuallyPlayerHome(manager.map)
        );
        job.AutoCreated = true;
        return job;
    }

    /// <summary>
    /// Pure decision behind whether a newly auto-created Power job should start out suspended:
    /// only suspend it when the setting is enabled and the map isn't one of the player's home
    /// colony maps - see GitHub issue #18 (players getting nagged by the Power job's alerts on
    /// maps they're only visiting, e.g. quest sites).
    /// </summary>
    internal static bool ShouldStartSuspended(
        bool autoSuspendOnNonHomeMaps,
        bool mapIsPlayerHome
    ) => autoSuspendOnNonHomeMaps && !mapIsPlayerHome;

    /// <summary>
    /// Pure decision behind <see cref="MapIsActuallyPlayerHome(Map)"/>: a map counts as a real player
    /// home if the player owns a settleable world object there, or - as a fallback for a map
    /// whose world object doesn't reflect that yet - the player's grav engine is physically on
    /// it. Kept separate so it's unit-testable without live <see cref="Map"/>/GravshipUtility types.
    /// </summary>
    internal static bool MapIsActuallyPlayerHome(
        bool hasPlayerOwnedHomeMapParent,
        bool playerHasGravEngineOnMap
    ) => hasPlayerOwnedHomeMapParent || playerHasGravEngineOnMap;

    /// <summary>
    /// Whether <paramref name="map"/> is a real player home, as opposed to
    /// <see cref="Map.IsPlayerHome"/>, which unconditionally reports <c>true</c> for any map
    /// that was ever generated as part of a gravship landing (<c>Map.wasSpawnedViaGravShipLanding</c>)
    /// - including a hostile event/quest site the gravship merely landed on or was diverted to,
    /// not just maps the player actually settled.
    /// </summary>
    internal static bool MapIsActuallyPlayerHome(Map map) =>
#if !v1_5
        MapIsActuallyPlayerHome(
            map.Parent != null
                && map.Parent.Faction == Faction.OfPlayer
                && map.Parent.def.canBePlayerHome,
            GravshipUtility.PlayerHasGravEngine(map)
        );
#else
        map.IsPlayerHome;
#endif

    public static void OnPowerResearchedFinished()
    {
        foreach (var map in Find.Maps)
        {
            var tab = Manager.For(map).Tabs.OfType<ManagerTab_Power>().First();
            _ = tab.SelectedJob; // Ensure the job is created if it doesn't already exist.
        }
    }

    protected override void DoTabContents(Rect canvas)
    {
        if (!Enabled)
        {
            MainTabWindow_Manager.GoTo(MainTabWindow_Manager.DefaultTab);
        }

        // set up rects
        var overviewRect = new Rect(0f, 0f, canvas.width, 150f);
        var consumtionRect = new Rect(
            0f,
            overviewRect.height + Margin,
            (canvas.width - Margin) / 2f,
            canvas.height - overviewRect.height - Margin
        );
        var productionRect = new Rect(
            consumtionRect.xMax + Margin,
            overviewRect.height + Margin,
            (canvas.width - Margin) / 2f,
            canvas.height - overviewRect.height - Margin
        );

        // draw area BG's
        Widgets.DrawMenuSection(overviewRect);
        Widgets.DrawMenuSection(consumtionRect);
        Widgets.DrawMenuSection(productionRect);

        // draw contents
        DrawOverview(overviewRect);
        DrawConsumption(consumtionRect);
        DrawProduction(productionRect);
    }

    public override void PreOpen()
    {
        base.PreOpen();

        // close this tab if it was selected but no longer available
        if (!SelectedJob.AnyPoweredStationOnline && MainTabWindow_Manager.CurrentTab == this)
        {
            MainTabWindow_Manager.GoTo(MainTabWindow_Manager.DefaultTab);
            return;
        }
    }

    public override void Tick() => base.Tick();

    private void DrawConsumption(Rect canvas)
    {
        // setup rects
        var plotRect = new Rect(
            canvas.xMin,
            canvas.yMin,
            canvas.width,
            (canvas.height - Margin) / 2f
        );
        var legendRect = new Rect(
            canvas.xMin,
            plotRect.yMax + Margin,
            canvas.width,
            (canvas.height - Margin) / 2f
        );

        var tradingHistory = SelectedJob.tradingHistory;

        // draw the plot
        tradingHistory.DrawPlot(plotRect, negativeOnly: true);

        // draw the detailed legend
        _detailedLegendRendererTrading.DrawDetailedLegend(
            tradingHistory,
            legendRect,
            _consumptionScrollViewStatus,
            null,
            false,
            true
        );
    }

    private void DrawOverview(Rect canvas)
    {
        // setup rects
        var legendRect = new Rect(
            canvas.xMin,
            canvas.yMin,
            (canvas.width - Margin) / 2f,
            canvas.height - ButtonSize.y - Margin
        );
        var plotRect = new Rect(
            legendRect.xMax + Margin,
            canvas.yMin,
            (canvas.width - Margin) / 2f,
            canvas.height
        );
        var buttonsRect = new Rect(
            canvas.xMin,
            legendRect.yMax + Margin,
            (canvas.width - Margin) / 2f,
            ButtonSize.y
        );

        var overallHistory = SelectedJob.CompOfType<CompManagerJobHistory>()!.History;
        var tradingHistory = SelectedJob.tradingHistory;

        // draw the plot
        overallHistory.DrawOptions = false;
        overallHistory.DrawInlineLegend = false;
        overallHistory.DrawPlot(plotRect);
        overallHistory.DrawOptions = true;
        overallHistory.DrawInlineLegend = true;

        // draw the detailed legend
        _detailedLegendRendererOverall.DrawDetailedLegend(
            overallHistory,
            legendRect,
            _overallScrollViewStatus,
            null
        );

        var periodRect = buttonsRect;
        periodRect.xMin += Margin;

        // label
        Text.Anchor = TextAnchor.MiddleLeft;
        var labelTextSize = Text.CalcSize(
            "ColonyManagerRedux.Energy.PeriodShown".Translate() + ":"
        );
        Widgets.Label(periodRect, "ColonyManagerRedux.Energy.PeriodShown".Translate() + ":");

        var buttonTextSize = Text.CalcSize(
            $"ColonyManagerRedux.History.PeriodShown.{overallHistory.PeriodShown}"
                .Translate()
                .CapitalizeFirst()
        );
        periodRect.xMin += Margin + labelTextSize.x;
        periodRect.yMin += (periodRect.height - 30f) / 2;
        periodRect.width = buttonTextSize.x + LargeIconSize;
        periodRect.height = 30f;

        var tooltip = "ColonyManagerRedux.Energy.PeriodShownTooltip".Translate(
            $"ColonyManagerRedux.History.PeriodShown.{overallHistory.PeriodShown}".Translate()
        );
        TooltipHandler.TipRegion(periodRect, tooltip);
        if (
            Widgets.ButtonText(
                periodRect,
                $"ColonyManagerRedux.History.PeriodShown.{overallHistory.PeriodShown}"
                    .Translate()
                    .CapitalizeFirst()
            )
        )
        {
            var periodOptions = new List<FloatMenuOption>();
            for (var i = 0; i < History.Periods.Length; i++)
            {
                var period = History.Periods[i];
                periodOptions.Add(
                    new FloatMenuOption(
                        $"ColonyManagerRedux.History.PeriodShown.{period}"
                            .Translate()
                            .CapitalizeFirst(),
                        delegate
                        {
                            overallHistory.PeriodShown = period;
                            tradingHistory.PeriodShown = period;
                        }
                    )
                );
            }

            Find.WindowStack.Add(new FloatMenu(periodOptions));
        }
    }

    private void DrawProduction(Rect canvas)
    {
        // setup rects
        var plotRect = new Rect(
            canvas.xMin,
            canvas.yMin,
            canvas.width,
            (canvas.height - Margin) / 2f
        );
        var legendRect = new Rect(
            canvas.xMin,
            plotRect.yMax + Margin,
            canvas.width,
            (canvas.height - Margin) / 2f
        );

        var tradingHistory = SelectedJob.tradingHistory;

        // draw the plot
        tradingHistory.DrawPlot(plotRect, positiveOnly: true);

        // draw the detailed legend
        _detailedLegendRendererTrading.MaxPerChapter = false;
        _detailedLegendRendererTrading.DrawDetailedLegend(
            tradingHistory,
            legendRect,
            _productionScrollViewStatus,
            null,
            true
        );
    }

    public override string GetSubLabel(ManagerJob job)
    {
        var powerJob = (ManagerJob_Power)job;
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0} producers, {1} consumers, {2} batteries",
            powerJob.ProducerCount,
            powerJob.ConsumerCount,
            powerJob.BatteryCount
        );
    }
}
