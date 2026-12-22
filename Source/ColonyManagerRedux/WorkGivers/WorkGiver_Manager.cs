// WorkGiver_Manager.cs
// Copyright Karel Kroeze, 2017-2020
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

using Verse.AI;

namespace ColonyManagerRedux;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Microsoft.Performance",
    "CA1812:AvoidUninstantiatedInternalClasses",
    Justification = "Class is instantiated via reflection"
)]
internal sealed class WorkGiver_Manage : WorkGiver_Scanner
{
    public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

    public override ThingRequest PotentialWorkThingRequest =>
        ThingRequest.ForGroup(ThingRequestGroup.PotentialBillGiver);

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced)
    {
        var reason = Evaluate(
            t is Building_ManagerStation,
            () => t.TryGetComp<CompManagerStation>() != null,
            () =>
                pawn
                    .Map.listerBuildings.AllBuildingsColonistOfClass<Building_AIManager>()
                    .Any(b => b.Powered),
            () => AnyOtherManagerRunning(pawn.Map, pawn, null),
            pawn.Dead || pawn.Downed || pawn.IsBurning() || t.IsBurning(),
            () =>
                pawn.CanReserveAndReach(
                    t,
                    PathEndMode,
                    Danger.Some,
                    ignoreOtherReservations: forced
                ),
            t.TryGetComp<CompPowerTrader>() is { } power ? power.PowerOn : null,
            () => Manager.For(pawn.Map).JobTracker.JobList.Count,
            () => Manager.For(pawn.Map).JobTracker.HasWork
        );

        ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
            $"WorkGiver_Manage: {pawn.LabelShort} at {t.ThingID} -> {reason}"
        );

        var failKey = reason switch
        {
            ManageBlockReason.AIManagerPowered => LanguageData.Keys.CannotManage.AIManager,
            ManageBlockReason.AlreadyBeingManaged => LanguageData
                .Keys
                .CannotManage
                .AlreadyBeingManaged,
            ManageBlockReason.NoPower => LanguageData.Keys.CannotManage.NoPower,
            ManageBlockReason.NoJobs => LanguageData.Keys.CannotManage.NoJobs,
            ManageBlockReason.NoActiveJobs => LanguageData.Keys.CannotManage.NoActiveJobs,
            ManageBlockReason.None
            or ManageBlockReason.NotAStation
            or ManageBlockReason.NoStationComp
            or ManageBlockReason.PawnIncapable
            or ManageBlockReason.CannotReserveOrReach => null,
            _ => null,
        };
        if (failKey != null)
        {
            JobFailReason.Is(failKey.Translate());
        }

        return reason == ManageBlockReason.None;
    }

    /// <summary>Why a pawn cannot manage at a station; <see cref="None"/> means it can.</summary>
    internal enum ManageBlockReason
    {
        None,
        NotAStation,
        NoStationComp,
        AIManagerPowered,
        AlreadyBeingManaged,
        PawnIncapable,
        CannotReserveOrReach,
        NoPower,
        NoJobs,
        NoActiveJobs,
    }

    /// <summary>
    /// The first reason, in check order, that blocks managing. The delegate checks are only
    /// evaluated when every earlier check passed.
    /// </summary>
    internal static ManageBlockReason Evaluate(
        bool isStation,
        Func<bool> hasStationComp,
        Func<bool> aiManagerPowered,
        Func<bool> otherManagerRunning,
        bool pawnOrStationIncapable,
        Func<bool> canReserveAndReach,
        bool? powerOn,
        Func<int> jobCount,
        Func<bool> hasNextJob
    ) =>
        !isStation ? ManageBlockReason.NotAStation
        : !hasStationComp() ? ManageBlockReason.NoStationComp
        : aiManagerPowered() ? ManageBlockReason.AIManagerPowered
        : otherManagerRunning() ? ManageBlockReason.AlreadyBeingManaged
        : pawnOrStationIncapable ? ManageBlockReason.PawnIncapable
        : !canReserveAndReach() ? ManageBlockReason.CannotReserveOrReach
        : powerOn == false ? ManageBlockReason.NoPower
        : jobCount() == 0 ? ManageBlockReason.NoJobs
        : !hasNextJob() ? ManageBlockReason.NoActiveJobs
        : ManageBlockReason.None;

    /// <summary>
    /// Whether a pawn other than <paramref name="exceptPawn"/> is doing the managing job on
    /// <paramref name="map"/>, or an AI manager other than <paramref name="exceptAIManager"/> has
    /// a run in progress there. Only one of them may run a map's manager jobs at a time. A paused
    /// run doesn't count, since anyone may continue it.
    /// </summary>
    internal static bool AnyOtherManagerRunning(
        Map map,
        Pawn? exceptPawn,
        Building_AIManager? exceptAIManager
    ) =>
        map.mapPawns.AllPawnsSpawned.Any(p =>
            p != exceptPawn && p.CurJobDef == ManagerJobDefOf.ManagingAtManagingStation
        )
        || map.listerBuildings.AllBuildingsColonistOfClass<Building_AIManager>()
            .Any(b => b != exceptAIManager && b.IsRunningWork);

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced) =>
        new(ManagerJobDefOf.ManagingAtManagingStation, t);

    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn) =>
        pawn.Map.listerBuildings.AllBuildingsColonistOfClass<Building_ManagerStation>();
}
