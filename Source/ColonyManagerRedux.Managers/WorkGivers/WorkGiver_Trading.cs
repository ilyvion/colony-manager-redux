// WorkGiver_Trading.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using Verse.AI;
using Verse.AI.Group;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Sends a colonist to trade with a visiting caravan or orbital trader on the colony's behalf,
/// per the <see cref="ManagerJob_Trading"/> job's entries. Unlike <c>WorkGiver_Manage</c> (which
/// only ever walks a pawn to a manager station and lets the job's own coroutine machinery decide
/// what to do there), this WorkGiver decides "is there a trade opportunity worth sending a pawn
/// for" directly at scan time - see <see cref="ManagerJob_Trading.ComputeDesiredTrade"/>, which
/// is synchronous and cheap enough to call per candidate here.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Microsoft.Performance",
    "CA1812:AvoidUninstantiatedInternalClasses",
    Justification = "Class is instantiated via reflection"
)]
internal sealed class WorkGiver_Trading : WorkGiver_Scanner
{
    public override PathEndMode PathEndMode => PathEndMode.Touch;

    private static ManagerJob_Trading? GetJob(Pawn pawn) =>
        Manager.For(pawn.Map).JobTracker.JobsOfType<ManagerJob_Trading>().FirstOrDefault();

    private static bool PawnIsEligible(Pawn pawn, ManagerJob_Trading job) =>
        !job.ExcludeImpairedPawns || !ManagerJob_Trading.IsTradingAbilityImpaired(pawn);

    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
    {
        if (GetJob(pawn) is not { } job || !PawnIsEligible(pawn, job))
        {
            yield break;
        }

        foreach (
            var commsConsole in pawn.Map.listerBuildings.AllBuildingsColonistOfClass<Building_CommsConsole>()
        )
        {
            if (
                commsConsole.CanUseCommsNow
                && job.CandidateTradeShips().Any(ts => job.ComputeDesiredTrade(ts, pawn).Count > 0)
            )
            {
                yield return commsConsole;
            }
        }

        foreach (var traderPawn in job.CandidateCaravanTraders())
        {
            if (job.ComputeDesiredTrade(traderPawn, pawn).Count > 0)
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
                && job.CandidateTradeShips().Any(ts => job.ComputeDesiredTrade(ts, pawn).Count > 0),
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
                && job.ComputeDesiredTrade(traderPawn, pawn).Count > 0,
            _ => false,
        };

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false) =>
        new(TradingJobDefOf.CMR_TradeWithVisitor, t);
}
