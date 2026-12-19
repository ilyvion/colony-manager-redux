// CaravanTraderSetup.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using Verse.AI.Group;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>The visiting caravan trader <c>cmr/add_trader</c> puts on a map.</summary>
internal static class CaravanTraderSetup
{
    /// <summary>
    /// Generates a trader pawn of <paramref name="faction"/> as a vanilla caravan's trader is,
    /// and a pack animal carrying <paramref name="stock"/> (or generated stock), the only goods a
    /// <see cref="LordJob_TradeWithColony"/> trader sells, and spawns both with such a lord: at
    /// the lord's chill spot when it has arrived, otherwise at a map edge entry cell.
    /// </summary>
    public static TraderSetup.Added? AddCaravanTrader(
        Map map,
        TraderKindDef kind,
        Faction faction,
        List<Thing>? stock,
        TraderSetup.Request request,
        out string? error
    )
    {
        error = null;
        if (
            !RCellFinder.TryFindRandomPawnEntryCell(
                out var entry,
                map,
                CellFinder.EdgeRoadChance_Friendly
            )
        )
        {
            error = $"No map edge cell on {map} for a caravan to enter by.";
            return null;
        }
        var pawn = GenerateTraderPawn(map, kind, faction, out error);
        if (pawn == null)
        {
            return null;
        }
        var carrier = GenerateCarrier(map, faction);
        FillInventory(carrier, kind, faction, map, stock, request.Silver);

        _ = GenSpawn.Spawn(pawn, entry, map);
        if (!RCellFinder.TryFindRandomSpotJustOutsideColony(pawn, out var chillSpot))
        {
            pawn.Destroy();
            carrier.Discard();
            error = $"No chill spot outside the colony on {map} that the trader can reach.";
            return null;
        }
        if (request.Arrived)
        {
            pawn.DeSpawn();
            _ = GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(chillSpot, map, 2), map);
        }
        _ = GenSpawn.Spawn(carrier, CellFinder.RandomClosewalkCellNear(pawn.Position, map, 2), map);

#pragma warning disable CA2000 // The lord owns its job.
        var lord = LordMaker.MakeNewLord(
            faction,
            new LordJob_TradeWithColony(faction, chillSpot),
            map,
            [pawn, carrier]
        );
#pragma warning restore CA2000
        SetCaravanStay(lord, request.DepartureTicks);
        return new TraderSetup.Added(
            pawn.ThingID,
            pawn.trader.TraderName,
            () => CaravanState(pawn, carrier, chillSpot),
            pawn.trader.Goods,
            job => job.CandidateCaravanTraders().Contains(pawn)
        );
    }

    /// <summary>
    /// Where a caravan trader is and whether it can trade: its lord's toil, and whether it has
    /// arrived as the Trading job judges it.
    /// </summary>
    private static object CaravanState(Pawn pawn, Pawn carrier, IntVec3 chillSpot)
    {
        var lord = pawn.GetLord();
        return new
        {
            cell = new { pawn.Position.x, pawn.Position.z },
            carrierThingId = carrier.ThingID,
            chillSpot = new { chillSpot.x, chillSpot.z },
            lordToil = lord?.CurLordToil?.GetType().Name,
            arrived = lord != null && ManagerJob_Trading.IsAvailableToTrade(pawn, lord),
            canTradeNow = pawn.CanTradeNow,
        };
    }

    /// <summary>
    /// A pack animal of <paramref name="faction"/>'s caravan carrier kind that can live on
    /// <paramref name="map"/>, else a muffalo.
    /// </summary>
    private static Pawn GenerateCarrier(Map map, Faction faction)
    {
        var carrierKind =
            faction
                .def.pawnGroupMakers?.Where(g => g.kindDef == PawnGroupKindDefOf.Trader)
                .SelectMany(g => g.carriers)
                .Select(o => o.kind)
                .FirstOrDefault(k => map.Biome.IsPackAnimalAllowed(k.race))
            ?? DefDatabase<PawnKindDef>.GetNamed("Muffalo");
        return PawnGenerator.GeneratePawn(
            new PawnGenerationRequest(
                carrierKind,
                faction,
                PawnGenerationContext.NonPlayer,
                tile: map.Tile,
                forceGenerateNewPawn: true
            )
        );
    }

    /// <summary>
    /// A pawn of <paramref name="faction"/>'s caravan trader kind (else its basic member kind)
    /// trading as <paramref name="kind"/>, as <c>PawnGroupKindWorker_Trader</c> makes one.
    /// </summary>
    private static Pawn? GenerateTraderPawn(
        Map map,
        TraderKindDef kind,
        Faction faction,
        out string? error
    )
    {
        error = null;
        var pawnKind =
            faction
                .def.pawnGroupMakers?.Where(g => g.kindDef == PawnGroupKindDefOf.Trader)
                .SelectMany(g => g.traders)
                .Select(o => o.kind)
                .FirstOrDefault()
            ?? faction.def.basicMemberKind;
        if (pawnKind == null)
        {
            error = $"{faction.Name} has no trader or basic member pawn kind.";
            return null;
        }
        var pawn = PawnGenerator.GeneratePawn(
            new PawnGenerationRequest(
                pawnKind,
                faction,
                PawnGenerationContext.NonPlayer,
                tile: map.Tile,
                forceGenerateNewPawn: true,
                mustBeCapableOfViolence: false,
                allowFood: false
            )
        );
        pawn.mindState.wantsToTradeWithColony = true;
        PawnComponentsUtility.AddAndRemoveDynamicComponents(pawn, actAsIfSpawned: true);
        pawn.trader ??= new Pawn_TraderTracker(pawn);
        pawn.trader.traderKind = kind;
        if (pawn.needs?.food != null)
        {
            pawn.needs.food.CurLevel = pawn.needs.food.MaxLevel;
        }
        return pawn;
    }

    /// <summary>
    /// Replaces <paramref name="carrier"/>'s inventory with <paramref name="stock"/>, or with
    /// generated <paramref name="kind"/> stock, without the animals and slaves a vanilla caravan
    /// brings as lord members, then sets its silver.
    /// </summary>
    private static void FillInventory(
        Pawn carrier,
        TraderKindDef kind,
        Faction faction,
        Map map,
        List<Thing>? stock,
        int silver
    )
    {
        var inventory = carrier.inventory.innerContainer;
        inventory.ClearAndDestroyContents();
        IEnumerable<Thing> wares =
            stock
            ?? ThingSetMakerDefOf.TraderStock.root.Generate(
                new ThingSetMakerParams
                {
                    traderDef = kind,
                    tile = map.Tile,
                    makingFaction = faction,
                }
            );
        foreach (var thing in wares)
        {
            if (thing is Pawn ware)
            {
                ware.Discard();
                continue;
            }
            _ = inventory.TryAdd(thing, canMergeWithExistingStacks: false);
        }
        TraderSetup.SetSilver(inventory, silver);
    }

    /// <summary>
    /// Sets how long <paramref name="lord"/>'s caravan stays at its chill spot before it leaves:
    /// the only <see cref="Trigger_TicksPassed"/> leading into its escorted exit.
    /// </summary>
    private static void SetCaravanStay(Lord lord, int ticks)
    {
        foreach (
            var trigger in lord
                .Graph.transitions.Where(t => t.target is LordToil_ExitMapAndEscortCarriers)
                .SelectMany(t => t.triggers.OfType<Trigger_TicksPassed>())
        )
        {
            trigger.duration = ticks;
        }
    }
}
