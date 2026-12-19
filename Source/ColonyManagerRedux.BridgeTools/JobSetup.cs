// JobSetup.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>Creates and configures manager jobs for <c>cmr/add_job</c>.</summary>
internal static class JobSetup
{
    private const string BuildingPrefix = "building:";
    private const string CategoryPrefix = "category:";

    /// <summary>What <c>cmr/add_job</c> was asked to set.</summary>
    // Classes, not records: on 1.5/1.6 both mod assemblies define IsExternalInit, which records need.
    public sealed class Request(
        List<string> targets,
        int targetCount,
        string op,
        string mode,
        string resource,
        string[] sell,
        string[] buy,
        int reserveSilver,
        int updateIntervalTicks,
        bool managed
    )
    {
        public List<string> Targets { get; } = targets;
        public int TargetCount { get; } = targetCount;
        public string Op { get; } = op;
        public string Mode { get; } = mode;
        public string Resource { get; } = resource;
        public string[] Sell { get; } = sell;
        public string[] Buy { get; } = buy;
        public int ReserveSilver { get; } = reserveSilver;
        public int UpdateIntervalTicks { get; } = updateIntervalTicks;
        public bool Managed { get; } = managed;
    }

    /// <summary>
    /// The job made or reused, whether it is new, the inputs it didn't use, or the error that
    /// stopped it.
    /// </summary>
    public sealed class Result(ManagerJob? job, bool created, List<object> skipped, string? error)
    {
        public ManagerJob? Job { get; } = job;
        public bool Created { get; } = created;
        public List<object> Skipped { get; } = skipped;
        public string? Error { get; } = error;
    }

    private sealed class Skips
    {
        public List<object> List { get; } = [];

        public void Add(string name, string reason) => List.Add(new { name, reason });
    }

    /// <summary>The <see cref="ManagerDef"/> named <paramref name="name"/> or <c>CM_{name}Manager</c>.</summary>
    public static ManagerDef? ResolveManagerDef(string name) =>
        string.IsNullOrWhiteSpace(name)
            ? null
            : DefDatabase<ManagerDef>.AllDefs.FirstOrDefault(d =>
                string.Equals(d.defName, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(d.defName, $"CM_{name}Manager", StringComparison.OrdinalIgnoreCase)
            );

    /// <summary>
    /// Makes a <paramref name="def"/> job (or takes the map's Power/Trading job), configures it
    /// from <paramref name="request"/>, and adds it to <paramref name="manager"/> when managed.
    /// A new job that fails configuration is never added.
    /// </summary>
    public static Result Run(Manager manager, ManagerDef def, Request request)
    {
        var skips = new Skips();
        Trigger_Threshold.Ops? op = null;
        if (request.Op.Length > 0)
        {
            if (!Enum.TryParse<Trigger_Threshold.Ops>(request.Op, true, out var parsed))
            {
                return Fail(
                    $"Unknown op '{request.Op}'. Use {string.Join(", ", Trigger_Threshold.AllOps)}."
                );
            }
            op = parsed;
        }

        var (job, created, error) = MakeOrReuse(manager, def, request.Targets);
        if (error != null)
        {
            return Fail(error);
        }
        var singleton = job is ManagerJob_Power or ManagerJob_Trading;
        if (singleton && !request.Managed)
        {
            skips.Add("managed", $"{def.defName} has one always-managed job per map.");
        }

        error = Configure(job!, def, request, skips) ?? ApplyTrigger(job!, def, request, op, skips);
        if (error != null)
        {
            return Fail(error);
        }

        if (request.UpdateIntervalTicks > 0)
        {
            job!.UpdateInterval = Utilities.UpdateIntervalFromTicks(request.UpdateIntervalTicks)!;
        }
        if (request.Managed && !singleton)
        {
            job!.IsManaged = true;
            manager.JobTracker.Add(job);
        }
        return new Result(job, created, skips.List, null);
    }

    private static Result Fail(string error) => new(null, false, [], error);

    private static (ManagerJob? Job, bool Created, string? Error) MakeOrReuse(
        Manager manager,
        ManagerDef def,
        List<string> targets
    )
    {
        var jobClass = def.managerJobClass;
        if (jobClass == typeof(ManagerJob_Livestock))
        {
            return MakeLivestock(manager, def, targets);
        }
        if (jobClass == typeof(ManagerJob_Power))
        {
            if (!ManagerTab_Power.ResearchedFinished)
            {
                return (
                    null,
                    false,
                    "Power Management isn't researched; run cmr/setup_manager_colony."
                );
            }
            var existing = manager.JobTracker.JobsOfType<ManagerJob_Power>().SingleOrDefault();
            // The tab's selected job creates the map's Power job, as opening the tab does.
            return (
                existing ?? manager.Tabs.OfType<ManagerTab_Power>().First().SelectedJob,
                existing == null,
                null
            );
        }
        if (jobClass == typeof(ManagerJob_Trading))
        {
            var existing = manager.JobTracker.JobsOfType<ManagerJob_Trading>().SingleOrDefault();
            if (existing != null)
            {
                return (existing, false, null);
            }
            // As ManagerTab_Trading.SelectedJob creates it.
            var job = manager.NewJob<ManagerJob_Trading>(def);
            manager.JobTracker.Add(job);
            job.IsManaged = true;
            return (job, true, null);
        }

        var made = ManagerDefMaker.MakeManagerJob(def, manager);
        return made == null
            ? (
                null,
                false,
                $"{def.defName} couldn't make a job (no job class, or its constructor threw; see Player.log)."
            )
            : (made, true, null);
    }

    private static (ManagerJob? Job, bool Created, string? Error) MakeLivestock(
        Manager manager,
        ManagerDef def,
        List<string> targets
    )
    {
        if (targets.Count != 1)
        {
            return (null, false, "Livestock needs exactly one PawnKindDef in targets.");
        }
        var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(targets[0]);
        if (kind?.RaceProps?.Animal != true)
        {
            return (null, false, $"'{targets[0]}' isn't an animal PawnKindDef.");
        }
        var existing = manager
            .JobTracker.JobsOfType<ManagerJob_Livestock>()
            .FirstOrDefault(j => j.TriggerPawnKind.pawnKind == kind);
        return existing != null
            ? (
                null,
                false,
                $"{existing.GetUniqueLoadID()} already manages {kind.defName}; one job per animal kind."
            )
            : (manager.NewJob<ManagerJob_Livestock>(def, kind), true, null);
    }

    private static string? Configure(ManagerJob job, ManagerDef def, Request request, Skips skips)
    {
        var error = job switch
        {
            ManagerJob_Hunting hunting => ConfigureHunting(hunting, request, skips),
            ManagerJob_Foraging foraging => ReplaceAllowed(
                request.Targets,
                foraging.AllPlants,
                foraging.AllowedPlants,
                (p, allow) => foraging.SetPlantAllowed(p, allow),
                skips.Add
            ),
            ManagerJob_Forestry forestry => ReplaceAllowed(
                request.Targets,
                forestry.AllPlants,
                forestry.AllowedTrees,
                (p, allow) => forestry.SetTreeAllowed(p, allow),
                skips.Add
            ),
            ManagerJob_Mining mining => ConfigureMining(mining, request.Targets, skips),
            ManagerJob_Production production => ConfigureProduction(production, request, skips),
            ManagerJob_Trading trading => ConfigureTrading(trading, request, skips),
            ManagerJob_Livestock => null,
            _ => SkipAll(request.Targets, $"{def.defName} takes no targets.", skips),
        };
        SkipUnused(job, def, request, skips);
        return error;
    }

    /// <summary>Lists the options <paramref name="job"/>'s type doesn't have.</summary>
    private static void SkipUnused(ManagerJob job, ManagerDef def, Request request, Skips skips)
    {
        if (job is not (ManagerJob_Production or ManagerJob_Trading) && request.Mode.Length > 0)
        {
            skips.Add("mode", $"{def.defName} has no mode.");
        }
        if (job is not ManagerJob_Hunting && request.Resource.Length > 0)
        {
            skips.Add("resource", $"{def.defName} has no target resource.");
        }
        if (job is ManagerJob_Trading)
        {
            return;
        }
        foreach (var entry in request.Sell.Concat(request.Buy))
        {
            skips.Add(entry, $"{def.defName} has no trade entries.");
        }
        if (request.ReserveSilver >= 0)
        {
            skips.Add("reserveSilver", $"{def.defName} has no reserved silver.");
        }
    }

    private static string? ApplyTrigger(
        ManagerJob job,
        ManagerDef def,
        Request request,
        Trigger_Threshold.Ops? op,
        Skips skips
    )
    {
        if (job.Trigger is not Trigger_Threshold threshold)
        {
            if (request.TargetCount >= 0)
            {
                skips.Add("targetCount", $"{def.defName} has no threshold trigger.");
            }
            if (op != null)
            {
                skips.Add("op", $"{def.defName} has no threshold trigger.");
            }
            return null;
        }

        if (op is { } newOp)
        {
            if (!threshold.SupportsOp(newOp))
            {
                return $"{def.defName}'s trigger doesn't support {newOp} here; it supports "
                    + string.Join(", ", threshold.SupportedOps)
                    + ".";
            }
            threshold.Op = newOp;
        }
        if (request.TargetCount >= 0)
        {
            threshold.TargetCount = request.TargetCount;
        }
        return null;
    }

    private static string? SkipAll(List<string> targets, string reason, Skips skips)
    {
        foreach (var target in targets)
        {
            skips.Add(target, reason);
        }
        return null;
    }

    /// <summary>
    /// Replaces the allowed targets with the <paramref name="names"/> found in
    /// <paramref name="options"/>, through <paramref name="setAllowed"/>, which keeps the
    /// threshold filter in sync. Changes nothing when no name is an option.
    /// </summary>
    private static string? ReplaceAllowed<TDef>(
        List<string> names,
        IEnumerable<TDef> options,
        IEnumerable<TDef> currentlyAllowed,
        Action<TDef, bool> setAllowed,
        Action<string, string> skip
    )
        where TDef : Def
    {
        var wanted = FindOptions(names, options, skip);
        if (wanted.Count == 0)
        {
            return null;
        }
        foreach (var allowed in currentlyAllowed.ToList())
        {
            setAllowed(allowed, false);
        }
        foreach (var target in wanted)
        {
            setAllowed(target, true);
        }
        return null;
    }

    private static List<TDef> FindOptions<TDef>(
        IEnumerable<string> names,
        IEnumerable<TDef> options,
        Action<string, string> skip
    )
        where TDef : Def
    {
        var optionList = options.ToList();
        var found = new List<TDef>();
        foreach (var name in names)
        {
            var match = optionList.FirstOrDefault(d =>
                string.Equals(d.defName, name, StringComparison.OrdinalIgnoreCase)
            );
            if (match != null)
            {
                found.Add(match);
            }
            else
            {
                skip(
                    name,
                    DefDatabase<TDef>.GetNamedSilentFail(name) == null
                        ? $"No {typeof(TDef).Name} is named '{name}'."
                        : "Not one of this job's options."
                );
            }
        }
        return found;
    }

    private static string? ConfigureHunting(ManagerJob_Hunting job, Request request, Skips skips)
    {
        if (request.Resource.Length > 0)
        {
            if (
                !Enum.TryParse<ManagerJob_Hunting.HuntingTargetResource>(
                    request.Resource,
                    true,
                    out var resource
                )
            )
            {
                return $"Unknown resource '{request.Resource}'. Use Meat or Leather.";
            }
            // Set first: each resource has its own allowed animals.
            job.TargetResource = resource;
        }
        return ReplaceAllowed(
            request.Targets,
            job.AllAnimals,
            job.AllowedAnimals,
            (a, allow) => job.SetAnimalAllowed(a, allow),
            skips.Add
        );
    }

    private static string? ConfigureMining(ManagerJob_Mining job, List<string> targets, Skips skips)
    {
        var minerals = FindOptions(
            targets.Where(t => !t.StartsWith(BuildingPrefix, StringComparison.OrdinalIgnoreCase)),
            job.AllMinerals,
            skips.Add
        );
        var buildings = FindOptions(
            targets
                .Where(t => t.StartsWith(BuildingPrefix, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.Split([':'], 2)[1]),
            job.AllDeconstructibleBuildings,
            (name, reason) => skips.Add(BuildingPrefix + name, reason)
        );
        if (minerals.Count + buildings.Count == 0)
        {
            return null;
        }
        // Minerals and buildings together are the job's targets, so naming either replaces both.
        foreach (var building in job.AllowedBuildings.ToList())
        {
            job.SetBuildingAllowed(building, false);
        }
        foreach (var mineral in job.AllowedMinerals.ToList())
        {
            job.SetAllowMineral(mineral, false);
        }
        foreach (var mineral in minerals)
        {
            job.SetAllowMineral(mineral, true);
        }
        foreach (var building in buildings)
        {
            job.SetBuildingAllowed(building, true);
        }
        return null;
    }

    private static string? ConfigureProduction(
        ManagerJob_Production job,
        Request request,
        Skips skips
    )
    {
        if (request.Targets.Count != 1)
        {
            return "Production needs exactly one RecipeDef in targets.";
        }
        var recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(request.Targets[0]);
        if (recipe == null)
        {
            return $"No RecipeDef is named '{request.Targets[0]}'.";
        }
        if (RecipeProductResolvers.ResolverFor(recipe) == null)
        {
            return $"{recipe.defName} has no product the Production manager can count.";
        }
        var builtTables = job
            .Manager.map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>()
            .Select(wt => wt.def)
            .ToHashSet();
        if (!recipe.AllRecipeUsers.Any(builtTables.Contains))
        {
            skips.Add(
                recipe.defName,
                "Used anyway, but the tab wouldn't offer it: no work table on the map can make it."
            );
        }
        else if (!recipe.AvailableNow)
        {
            skips.Add(
                recipe.defName,
                "Used anyway, but the tab wouldn't offer it: it isn't available yet (research)."
            );
        }
        job.Recipe = recipe;

        if (request.Mode.Length > 0)
        {
            if (
                !Enum.TryParse<ManagerJob_Production.ProductionMode>(
                    request.Mode,
                    true,
                    out var mode
                )
            )
            {
                return $"Unknown Production mode '{request.Mode}'. Use MaintainStock or ConsumeSurplus.";
            }
            // Resets the operator, which the trigger step sets afterwards.
            job.Mode = mode;
        }
        return null;
    }

    private static string? ConfigureTrading(ManagerJob_Trading job, Request request, Skips skips)
    {
        _ = SkipAll(request.Targets, "Trading takes sell and buy entries, not targets.", skips);
        if (request.Mode.Length > 0)
        {
            if (!Enum.TryParse<TradeMode>(request.Mode, true, out var mode))
            {
                return $"Unknown Trading mode '{request.Mode}'. Use AutoTrade or PreTrade.";
            }
            job.Mode = mode;
        }
        if (request.ReserveSilver >= 0)
        {
            job.ReserveSilver = request.ReserveSilver;
        }

        AddTradeEntries(job, request.Sell, TradeDirection.Sell, job.SellEntries, skips);
        AddTradeEntries(job, request.Buy, TradeDirection.Buy, job.BuyEntries, skips);
        job.InvalidateTradeOpportunity();
        return null;
    }

    /// <summary>
    /// Adds an entry for each spec to <paramref name="entries"/>, or sets the count of the entry
    /// already there for the same thing or category.
    /// </summary>
    private static void AddTradeEntries(
        ManagerJob_Trading job,
        string[] specs,
        TradeDirection direction,
        List<TradeEntry> entries,
        Skips skips
    )
    {
        foreach (var spec in specs)
        {
            if (
                !TryParseTradeSpec(
                    spec,
                    out var thing,
                    out var category,
                    out var count,
                    out var error
                )
            )
            {
                skips.Add(spec, error!);
                continue;
            }
            var entry = entries.FirstOrDefault(e =>
                thing != null ? e.Thing == thing : e.Thing == null && e.Category == category
            );
            if (entry == null)
            {
                entry = job.NewEntry(thing, category, direction);
                entries.Add(entry);
            }
            entry.Count = count;
        }
    }

    /// <summary>Parses <c>Thing:count</c> or <c>category:Category:count</c>.</summary>
    private static bool TryParseTradeSpec(
        string spec,
        out ThingDef? thing,
        out ThingCategoryDef? category,
        out int count,
        out string? error
    )
    {
        thing = null;
        category = null;
        count = 0;
        var isCategory = spec.StartsWith(CategoryPrefix, StringComparison.OrdinalIgnoreCase);
        var parts = spec.Split(':');
        var nameIndex = isCategory ? 1 : 0;
        if (
            parts.Length != nameIndex + 2
            || parts[nameIndex].Length == 0
            || !int.TryParse(parts[nameIndex + 1], out count)
            || count < 0
        )
        {
            error = "Not 'Def:count' or 'category:Def:count' with a count of 0 or more.";
            return false;
        }
        var name = parts[nameIndex];
        if (isCategory)
        {
            category = DefDatabase<ThingCategoryDef>.GetNamedSilentFail(name);
            error = category == null ? $"No ThingCategoryDef is named '{name}'." : null;
        }
        else
        {
            thing = DefDatabase<ThingDef>.GetNamedSilentFail(name);
            error = thing == null ? $"No ThingDef is named '{name}'." : null;
        }
        return error == null;
    }
}
