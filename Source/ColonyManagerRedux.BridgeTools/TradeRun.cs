// TradeRun.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;
using ColonyManagerRedux.Managers;
using RimBridgeServer.Sdk;
using Verse.AI;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>A trader on the map: a trade ship or a trader pawn.</summary>
internal sealed record TraderRef(string Id, ITrader Trader, TradeShip? Ship, Pawn? Pawn)
{
    public bool IsCandidate(ManagerJob_Trading job) =>
        Ship != null
            ? job.CandidateTradeShips().Contains(Ship)
            : job.CandidateCaravanTraders().Contains(Pawn);

    public bool IsSuppressed(ManagerJob_Trading job) =>
        Ship != null ? job.IsSuppressed(Ship) : job.IsSuppressed(Pawn!);
}

/// <summary>The <c>trade</c> part of <c>cmr/describe_trading</c>.</summary>
internal static class TradeRun
{
    private const int TicksPerFrame = 250;
    private static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(45);

    /// <summary>
    /// Orders <paramref name="pawn"/> to trade with <paramref name="trader"/> and ticks the game
    /// until the job ends, then reports what the trade changed.
    /// </summary>
    public static async Task<(object? Result, string? Error)> RunAsync(
        IRimBridgeContext ctx,
        ManagerJob_Trading job,
        TraderRef trader,
        Pawn pawn,
        int timeoutTicks,
        CancellationToken cancellationToken
    )
    {
        var target = ResolveTarget(job, trader, pawn, out var note, out var error);
        if (target == null)
        {
            return (null, error);
        }

        var before = Snapshot.Take(job, trader, pawn);
        var gameJob = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, target);
        if (!pawn.jobs.TryTakeOrderedJob(gameJob, JobTag.Misc))
        {
            return (null, $"{pawn.LabelShort} didn't take the ordered trading job.");
        }
        var (started, jobEnded, condition, ticks) = await TickUntilEndedAsync(
            ctx,
            pawn,
            gameJob,
            timeoutTicks,
            cancellationToken
        );

        var result = new
        {
            trader = trader.Id,
            traderName = trader.Trader.TraderName,
            negotiator = pawn.LabelShort,
            target = target.ThingID,
            note,
            started,
            jobEnded,
            condition,
            ticks,
            messages = Messages
                .liveMessages.Where(m => !before.Messages.Contains(m))
                .Select(m => m.text)
                .ToList(),
            letters = Find
                .LetterStack.LettersListForReading.Where(l => !before.Letters.Contains(l))
                .Select(l => new { label = l.Label.ToString(), text = LetterText(l) })
                .ToList(),
            logs = AllLogs(job.Manager)
                .Where(l => !before.Logs.Contains(l))
                .Select(LogSummary)
                .ToList(),
            stockDelta = before
                .Stock.Select(s => new
                {
                    def = s.Key.defName,
                    before = s.Value,
                    after = job.ComputeColonyStock(s.Key),
                })
                .ToList(),
            tradeDialogOpen = Find.WindowStack.IsOpen<Dialog_Trade>(),
            suppressedAfter = trader.IsSuppressed(job),
            refusingCommsAfter = trader.Ship != null
                ? job.IsRefusingComms(trader.Ship)
                : (bool?)null,
        };
        error =
            !started ? $"{pawn.LabelShort} never started the trading job."
            : !jobEnded
                ? $"The trading job didn't end within {ticks} ticks; {pawn.LabelShort} is still on it."
            : null;
        return (result, error);
    }

    /// <summary>
    /// What <paramref name="pawn"/> goes to: the trader pawn, or a usable comms console for a
    /// trade ship.
    /// </summary>
    private static Thing? ResolveTarget(
        ManagerJob_Trading job,
        TraderRef trader,
        Pawn pawn,
        out string? note,
        out string? error
    )
    {
        note = null;
        error = null;
        if (trader.Pawn != null)
        {
            return trader.Pawn;
        }

        var console = job
            .Manager.map.listerBuildings.AllBuildingsColonistOfClass<Building_CommsConsole>()
            .FirstOrDefault(c =>
                c.CanUseCommsNow && pawn.CanReach(c, PathEndMode.InteractionCell, Danger.Deadly)
            );
        if (console == null)
        {
            error = $"No usable comms console {pawn.LabelShort} can reach.";
            return null;
        }
        var picked = job.CandidateTradeShips().FirstOrDefault(ts => job.ShouldApproach(pawn, ts));
        if (picked != trader.Ship)
        {
            note =
                "At the console the driver trades with the first candidate ship it would approach, "
                + $"{picked?.TraderName ?? "none"}, not necessarily {trader.Trader.TraderName}.";
        }
        return console;
    }

    private static async Task<(
        bool started,
        bool jobEnded,
        string? condition,
        int ticks
    )> TickUntilEndedAsync(
        IRimBridgeContext ctx,
        Pawn pawn,
        Job gameJob,
        int timeoutTicks,
        CancellationToken cancellationToken
    )
    {
        // One tick per frame (ctx.Game.StepTicksAsync) can't reach thousands of ticks within the
        // tool's time limit, so this ticks in batches and yields a frame between them.
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        JobCondition? condition = null;
        JobDriver? driver = null;
        var ticks = 0;
        void CaptureDriver()
        {
            if (driver == null && pawn.CurJob == gameJob)
            {
                driver = pawn.jobs.curDriver;
                driver.AddFinishAction(c => condition = c);
            }
        }

        CaptureDriver();
        var stopwatch = Stopwatch.StartNew();
        while (
            condition == null
            && ticks < timeoutTicks
            && stopwatch.Elapsed < MaxDuration
            && (driver != null || IsPending(pawn, gameJob))
            && driver?.ended != true
        )
        {
            Find.TickManager.DoSingleTick();
            ticks++;
            CaptureDriver();
            if (ticks % TicksPerFrame == 0)
            {
                await ctx.Game.NextFrameAsync(cancellationToken);
            }
        }
        await ctx.Game.NextFrameAsync(cancellationToken);

        var started = driver != null;
        var jobEnded = started ? driver!.ended || condition != null : pawn.CurJob != gameJob;
        return (started, jobEnded, condition?.ToString(), ticks);
    }

    /// <summary>Whether <paramref name="gameJob"/> is <paramref name="pawn"/>'s current or queued job.</summary>
    private static bool IsPending(Pawn pawn, Job gameJob) =>
        pawn.CurJob == gameJob || pawn.jobs.jobQueue.Any(q => q.job == gameJob);

    private static string? LetterText(Letter letter) =>
        letter is ChoiceLetter choice ? choice.Text.ToString() : null;

    /// <summary>The state a trade run is compared against afterwards.</summary>
    private sealed record Snapshot(
        HashSet<Letter> Letters,
        HashSet<Message> Messages,
        HashSet<ManagerLog> Logs,
        Dictionary<ThingDef, int> Stock
    )
    {
        public static Snapshot Take(ManagerJob_Trading job, TraderRef trader, Pawn pawn) =>
            new(
                [.. Find.LetterStack.LettersListForReading],
                [.. Verse.Messages.liveMessages],
                [.. AllLogs(job.Manager)],
                job.ComputeDesiredTrade(trader.Trader, pawn)
                    .Select(d => d.Good.Def)
                    .Append(ThingDefOf.Silver)
                    .Distinct()
                    .ToDictionary(d => d, d => job.ComputeColonyStock(d))
            );
    }
}
