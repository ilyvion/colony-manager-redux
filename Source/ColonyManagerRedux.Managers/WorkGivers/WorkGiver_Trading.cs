// WorkGiver_Trading.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using Verse.AI;
using Verse.AI.Group;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Sends a colonist to trade with a visiting caravan or orbital trader on the colony's behalf,
/// per the <see cref="ManagerJob_Trading"/> job's entries. Unlike <c>WorkGiver_Manage</c> (which
/// only ever walks a pawn to a manager station and lets the job's own coroutine machinery decide
/// what to do there), this WorkGiver decides "is there a trader to approach" directly at scan
/// time, per <see cref="ManagerJob_Trading.ShouldApproach"/>. Whether there's anything to trade is
/// only found out by <see cref="JobDriver_Trading"/>, once the pawn has talked to the trader.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Microsoft.Performance",
    "CA1812:AvoidUninstantiatedInternalClasses",
    Justification = "Class is instantiated via reflection"
)]
internal sealed class WorkGiver_Trading : WorkGiver_Scanner
{
    public override PathEndMode PathEndMode => PathEndMode.Touch;

    /// <summary>The map's trading job, or <see langword="null"/> if it has none that isn't suspended.</summary>
    internal static ManagerJob_Trading? ActiveJob(Map map) =>
        Manager
            .For(map)
            .JobTracker.JobsOfType<ManagerJob_Trading>()
            .FirstOrDefault(j => !j.IsSuspended);

    private static ManagerJob_Trading? GetJob(Pawn pawn) => ActiveJob(pawn.Map);

    private static bool PawnIsEligible(Pawn pawn, ManagerJob_Trading job) =>
        !job.ExcludeImpairedPawns || !ManagerJob_Trading.IsTradingAbilityImpaired(pawn);

    private static bool ShouldCallAnyShip(Pawn pawn, ManagerJob_Trading job) =>
        job.CandidateTradeShips().Any(ts => job.ShouldApproach(pawn, ts));

    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
    {
        if (GetJob(pawn) is not { } job || !PawnIsEligible(pawn, job))
        {
            yield break;
        }

        var usableConsoles = pawn
            .Map.listerBuildings.AllBuildingsColonistOfClass<Building_CommsConsole>()
            .Where(c => c.CanUseCommsNow)
            .ToList();
        if (usableConsoles.Count > 0 && ShouldCallAnyShip(pawn, job))
        {
            foreach (var commsConsole in usableConsoles)
            {
                yield return commsConsole;
            }
        }

        foreach (var traderPawn in job.CandidateCaravanTraders())
        {
            if (job.ShouldApproach(pawn, traderPawn))
            {
                yield return traderPawn;
            }
        }
    }

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false) =>
        GetJob(pawn) is { } job
        && PawnIsEligible(pawn, job)
        && t switch
        {
            Building_CommsConsole commsConsole => commsConsole.CanUseCommsNow
                && !pawn.Dead
                && !pawn.Downed
                && !pawn.IsBurning()
                && !commsConsole.IsBurning()
                && pawn.CanReserveAndReach(
                    commsConsole,
                    PathEndMode.InteractionCell,
                    Danger.Some,
                    ignoreOtherReservations: forced
                )
                && ShouldCallAnyShip(pawn, job),
            Pawn traderPawn => traderPawn.CanTradeNow
                && !traderPawn.mindState.traderDismissed
                && traderPawn.GetLord() is { } lord
                && ManagerJob_Trading.IsAvailableToTrade(traderPawn, lord)
                && !job.IsSuppressed(traderPawn)
                && !pawn.Dead
                && !pawn.Downed
                && !pawn.IsBurning()
                && pawn.CanReserveAndReach(
                    traderPawn,
                    PathEndMode.Touch,
                    Danger.Some,
                    ignoreOtherReservations: forced
                )
                && job.ShouldApproach(pawn, traderPawn),
            _ => false,
        };

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false) =>
        new(TradingJobDefOf.CMR_TradeWithVisitor, t);
}
