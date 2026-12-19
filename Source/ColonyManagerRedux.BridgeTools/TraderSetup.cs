// TraderSetup.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>The work of <c>cmr/add_trader</c>.</summary>
internal static class TraderSetup
{
    public sealed record Request(
        bool Orbital,
        string TraderKind,
        string[] Goods,
        int Silver,
        string Faction,
        bool Arrived,
        bool SpawnConsole,
        int DepartureTicks
    );

    /// <summary>A trader put on the map.</summary>
    internal sealed record Added(
        string Id,
        string Name,
        Func<object> State,
        IEnumerable<Thing> Goods,
        Func<ManagerJob_Trading, bool> IsCandidate
    );

    public static async Task<object> RunAsync(
        IRimBridgeContext ctx,
        Map map,
        Request request,
        CancellationToken cancellationToken
    )
    {
        var kind = ResolveTraderKind(request, out var error);
        var faction =
            error != null ? null
            : request.Orbital ? ResolveOrbitalFaction(kind!, out error)
            : ResolveCaravanFaction(request.Faction, kind!, out error);
        if (error != null)
        {
            return ColonyManagerReduxBridgeTools.Failure(error);
        }

        var skipped = new List<object>();
        var stock = request.Goods.Length > 0 ? MakeGoods(request.Goods, skipped) : null;
        var added = request.Orbital
            ? AddTradeShip(map, kind!, faction, stock, request)
            : CaravanTraderSetup.AddCaravanTrader(map, kind!, faction!, stock, request, out error);
        if (added == null)
        {
            return ColonyManagerReduxBridgeTools.Failure(error!);
        }

        object? console = null;
        var powered = true;
        RimBridgeTickResult? tick = null;
        if (request.SpawnConsole)
        {
            (console, powered, tick, error) = await TradeConsoleSetup.SpawnConsoleAsync(
                ctx,
                map,
                cancellationToken
            );
            if (error != null)
            {
                return ColonyManagerReduxBridgeTools.Failure(
                    $"Added trader {added.Id}, but {error}"
                );
            }
        }

        var tradingJob = Manager
            .For(map)
            .JobTracker.JobsOfType<ManagerJob_Trading>()
            .SingleOrDefault();
        tradingJob?.InvalidateTradeOpportunity();
        var ticked = tick == null || tick.Success;
        return new
        {
            success = ticked && powered,
            message = !ticked
                ? $"Added trader {added.Name}, but the tick after spawning the console failed: {tick!.Status} {tick.Message}"
            : !powered
                ? $"Added trader {added.Name}, but the comms console or beacon isn't powered."
            : $"Added {(request.Orbital ? "orbital" : "caravan")} trader {added.Name} ({kind!.defName}) to {map}.",
            map = MapSummary(map),
            trader = new
            {
                id = added.Id,
                name = added.Name,
                kind = kind!.defName,
                faction = faction?.Name,
                orbital = request.Orbital,
                state = added.State(),
                silver = added.Goods.Where(t => t.def == ThingDefOf.Silver).Sum(t => t.stackCount),
                goods = added
                    .Goods.GroupBy(t => t.def)
                    .Select(g => new { def = g.Key.defName, count = g.Sum(t => t.stackCount) })
                    .ToList(),
            },
            skipped,
            console,
            commsUsable = map
                .listerBuildings.AllBuildingsColonistOfClass<Building_CommsConsole>()
                .Any(b => b.CanUseCommsNow),
            candidate = tradingJob == null ? (bool?)null : added.IsCandidate(tradingJob),
        };
    }

    private static TraderKindDef? ResolveTraderKind(Request request, out string? error)
    {
        var name =
            request.TraderKind.Length > 0 ? request.TraderKind
            : request.Orbital ? "Orbital_BulkGoods"
            : "Caravan_Outlander_BulkGoods";
        var kind = DefDatabase<TraderKindDef>.GetNamedSilentFail(name);
        error =
            kind == null ? $"No TraderKindDef is named '{name}'."
            : kind.orbital != request.Orbital
                ? $"{kind.defName} is {(kind.orbital ? "an orbital" : "a caravan")} trader kind."
            : null;
        return kind;
    }

    /// <summary>The faction <paramref name="kind"/> belongs to, or none.</summary>
    private static Faction? ResolveOrbitalFaction(TraderKindDef kind, out string? error)
    {
        error = null;
        if (kind.faction == null)
        {
            return null;
        }
        var faction = Find.FactionManager.FirstFactionOfDef(kind.faction);
        error =
            faction == null
                ? $"{kind.defName} belongs to {kind.faction.defName}, which isn't in this world."
            : faction.HostileTo(Faction.OfPlayer)
                ? $"{kind.defName} belongs to {faction.Name}, which is hostile."
            : null;
        return faction;
    }

    /// <summary>
    /// The faction named <paramref name="name"/> (def name or faction name), or a random
    /// non-hostile faction that sends caravans, preferring one that sends <paramref name="kind"/>.
    /// </summary>
    private static Faction? ResolveCaravanFaction(
        string name,
        TraderKindDef kind,
        out string? error
    )
    {
        var candidates = Find
            .FactionManager.AllFactionsListForReading.Where(f =>
                !f.IsPlayer && !f.Hidden && !f.defeated && !f.temporary
            )
            .ToList();
        if (name.Length > 0)
        {
            var named = candidates.FirstOrDefault(f =>
                string.Equals(f.def.defName, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)
            );
            error =
                named == null ? $"No faction in this world has the def name or name '{name}'."
                : named.HostileTo(Faction.OfPlayer) ? $"{named.Name} is hostile."
                : kind.faction != null && named.def != kind.faction
                    ? $"{kind.defName} trades only for {kind.faction.defName}, not {named.def.defName}."
                : null;
            return named;
        }

        var friendly = candidates
            .Where(f =>
                !f.HostileTo(Faction.OfPlayer)
                && f.def.caravanTraderKinds.Count > 0
                && (kind.faction == null || f.def == kind.faction)
            )
            .ToList();
        var sendsKind = friendly.Where(f => f.def.caravanTraderKinds.Contains(kind)).ToList();
        error = null;
        if ((sendsKind.Count > 0 ? sendsKind : friendly).TryRandomElement(out var picked))
        {
            return picked;
        }
        error = $"No non-hostile faction in this world can send {kind.defName}.";
        return null;
    }

    /// <summary>Makes the stacks <paramref name="specs"/> (<c>Def:count</c>) describe.</summary>
    private static List<Thing> MakeGoods(string[] specs, List<object> skipped)
    {
        var things = new List<Thing>();
        foreach (var spec in specs)
        {
            var parts = spec.Split(':');
            var def = parts.Length == 2 ? DefDatabase<ThingDef>.GetNamedSilentFail(parts[0]) : null;
            var count = 0;
            var reason =
                parts.Length != 2 || !int.TryParse(parts[1], out count) || count <= 0
                    ? "Not 'Def:count' with a count above 0."
                : def == null ? $"No ThingDef is named '{parts[0]}'."
                : def.category == ThingCategory.Item || def.Minifiable ? null
                : $"{def.defName} isn't an item or a building that can be packed.";
            if (reason != null)
            {
                skipped.Add(new { name = spec, reason });
                continue;
            }
            things.AddRange(MakeStacks(def!, count));
        }
        return things;
    }

    /// <summary>
    /// <paramref name="count"/> of <paramref name="def"/> in stacks of at most its stack limit,
    /// buildings packed.
    /// </summary>
    internal static IEnumerable<Thing> MakeStacks(ThingDef def, int count)
    {
        for (var left = count; left > 0; left -= def.stackLimit)
        {
            var thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
            thing.stackCount = Math.Min(left, def.stackLimit);
            yield return def.Minifiable ? thing.MakeMinified() : thing;
        }
    }

    /// <summary>Replaces the silver in <paramref name="held"/> with <paramref name="silver"/>; -1 keeps it.</summary>
    internal static void SetSilver(ThingOwner held, int silver)
    {
        if (silver < 0)
        {
            return;
        }
        foreach (var thing in held.Where(t => t.def == ThingDefOf.Silver).ToList())
        {
            _ = held.Remove(thing);
            thing.Destroy();
        }
        foreach (var stack in MakeStacks(ThingDefOf.Silver, silver))
        {
            _ = held.TryAdd(stack, canMergeWithExistingStacks: false);
        }
    }

    private static Added AddTradeShip(
        Map map,
        TraderKindDef kind,
        Faction? faction,
        List<Thing>? stock,
        Request request
    )
    {
        var ship = new TradeShip(kind, faction) { ticksUntilDeparture = request.DepartureTicks };
        map.passingShipManager.AddShip(ship);
        var held = ship.GetDirectlyHeldThings();
        if (stock == null)
        {
            ship.GenerateThings();
        }
        else
        {
            foreach (var thing in stock)
            {
                _ = held.TryAdd(thing, canMergeWithExistingStacks: false);
            }
        }
        SetSilver(held, request.Silver);
        return new Added(
            ship.GetUniqueLoadID(),
            ship.TraderName,
            () => new { ship.ticksUntilDeparture, canTradeNow = ship.CanTradeNow },
            held,
            job => job.CandidateTradeShips().Contains(ship)
        );
    }
}
