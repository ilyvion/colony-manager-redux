// Utilities_Livestock.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

// NOTE: These enum names are used to name save game labels, do not change them without the proper
// care, as it'll cause save/load issues for players.
internal enum AgeAndSex
{
    AdultFemale = 0,
    AdultMale = 1,
    JuvenileFemale = 2,
    JuvenileMale = 3,
}

internal static class AgeAndSexExtensions
{
    public static string GetLabel(this AgeAndSex ageAndSex, bool plural = false) =>
        $"ColonyManagerRedux.AgeAndSex.Order".Translate(
            GetAgeLabel(ageAndSex),
            GetSexLabel(ageAndSex, plural)
        );

    public static string GetAgeLabel(this AgeAndSex ageAndSex) =>
        ageAndSex.IsAdult()
            ? "ColonyManagerRedux.AgeAndSex.Adult".Translate()
            : "ColonyManagerRedux.AgeAndSex.Juvenile".Translate();

    public static string GetSexLabel(this AgeAndSex ageAndSex, bool plural = false) =>
        ageAndSex.IsMale()
            ? $"ColonyManagerRedux.AgeAndSex.Male{(plural ? ".Plural" : "")}".Translate()
            : $"ColonyManagerRedux.AgeAndSex.Female{(plural ? ".Plural" : "")}".Translate();

    public static bool IsAdult(this AgeAndSex ageAndSex) =>
        ageAndSex is AgeAndSex.AdultFemale or AgeAndSex.AdultMale;

    public static bool IsMale(this AgeAndSex ageAndSex) =>
        ageAndSex is AgeAndSex.JuvenileMale or AgeAndSex.AdultMale;
}

[Flags]
internal enum MasterMode
{
    Manual = 0,
    Hunters = 1,
    Trainers = 2,
    Melee = 4,
    Ranged = 8,
    Violent = 16,
    NonViolent = 32,
    All = Hunters | Trainers | Melee | Ranged | Violent | NonViolent,
    Specific = 64,
}

[HotSwappable]
internal static class Utilities_Livestock
{
    public static AgeAndSex[] AgeSexArray = Enum.GetValues<AgeAndSex>();
    public static MasterMode[] MasterModeArray => Enum.GetValues<MasterMode>();

    private static readonly Dictionary<PawnKindDef, CachedValue<bool>> MilkablePawnKindCache = [];

    private static readonly Dictionary<PawnKindDef, CachedValue<bool>> ShearablePawnKindCache = [];

    public static bool BondedWithColonist(this Pawn pawn) =>
        pawn?.relations?.GetFirstDirectRelationPawn(PawnRelationDefOf.Bond, p => p.IsColonist)
        != null;

    public static float GetMilkFullness(this Pawn pawn) =>
        pawn.TryGetComp<CompMilkable>() is { } comp ? comp.Fullness : 0f;

    public static float GetWoolFullness(this Pawn pawn) =>
        pawn.TryGetComp<CompShearable>() is { } comp ? comp.Fullness : 0f;

    public static bool IsGuest(this Pawn pawn) =>
        pawn?.Faction == Faction.OfPlayer && pawn.HasExtraHomeFaction();

    /// <summary>
    /// Whether <paramref name="pawn"/> is a living animal on <paramref name="map"/> that the
    /// player can see.
    /// </summary>
    public static bool IsVisibleAnimal(this Pawn pawn, Map map) =>
        pawn.RaceProps.Animal
        && !pawn.Dead
        && !pawn.IsHiddenFromPlayer()
        && !pawn.Position.Fogged(map);

    /// <summary>
    /// Whether <paramref name="pawn"/> belongs to the colony. Guests, which the colony only
    /// looks after, count only if <paramref name="includeGuests"/>.
    /// </summary>
    public static bool IsTame(this Pawn pawn, bool includeGuests) =>
        pawn.Faction == Faction.OfPlayer && (includeGuests || !pawn.IsGuest());

    public static IEnumerable<Pawn> GetAll(this PawnKindDef pawnKind, Map map)
    {
        // check if we have a cached version
        var allCache = Manager.For(map).LivestockCaches().AllCache;
        var key = (pawnKind, map.uniqueID);
        if (allCache.TryGetValue(key, out var pawns))
        {
            _ = pawns.RemoveAll(p => p.DestroyedOrNull() || p.Dead);
            return pawns;
        }

        // if not, set up a cache
        List<Pawn> getter()
        {
            return
            [
                .. map.mapPawns.AllPawnsSpawned.Where(p =>
                    p.kindDef == pawnKind && p.IsVisibleAnimal(map)
                ),
            ];
        }

        allCache.Add(key, getter);
        return getter();
    }

    public static IEnumerable<Pawn> GetAll(this PawnKindDef pawnKind, Map map, AgeAndSex ageSex)
    {
        var allSexedCache = Manager.For(map).LivestockCaches().AllSexedCache;
        var key = (pawnKind, map.uniqueID, ageSex);
        if (allSexedCache.TryGetValue(key, out var pawns))
        {
            _ = pawns.RemoveAll(p => p.DestroyedOrNull() || p.Dead);
            return pawns;
        }

        // is of age and sex we want
        List<Pawn> getter()
        {
            return [.. pawnKind.GetAll(map).Where(p => PawnIsOfAgeSex(p, ageSex))];
        }

        allSexedCache.Add(key, getter);
        return getter();
    }

    public static List<Pawn> GetFollowers(this Pawn pawn, bool forceRefresh = true)
    {
        // check if we have a cached version
        var followerCache = Manager.For(pawn.Map).LivestockCaches().FollowerCache;

        // does it exist at all?
        var cacheExists = followerCache.ContainsKey(pawn);

        // is it up to date?
        if (
            !forceRefresh
            && cacheExists
            && followerCache[pawn].TryGetValue(out var cached)
            && cached != null
        )
        {
            _ = cached.RemoveAll(p => p.DestroyedOrNull() || p.Dead);
            return cached;
        }

        // if not, get a new list.
        cached =
        [
            .. pawn
                .MapHeld.mapPawns.PawnsInFaction(pawn.Faction)
                .Where(p => !p.Dead && p.RaceProps.Animal && p.playerSettings.Master == pawn),
        ];

        // update if key exists
        if (cacheExists)
        {
            _ = followerCache[pawn].Update(cached);
        }
        // else add it
        else
        {
            // severely limit cache to only apply for one cycle (one job)
#pragma warning disable CS0618 // TODO: Use CachedValue's 'updated' constructor once Laboratory v0.25 has been out for a while.
            followerCache.Add(pawn, new(cached, 2));
#pragma warning restore CS0618
        }

        return cached;
    }

    public static IEnumerable<Pawn> GetFollowers(this Pawn pawn, PawnKindDef pawnKind) =>
        GetFollowers(pawn).Where(f => f.kindDef == pawnKind);

    public static MasterMode GetMasterMode(this Pawn pawn)
    {
        var primary = pawn.equipment.Primary;
        return ComposeMasterMode(
            pawn.workSettings.WorkIsActive(WorkTypeDefOf.Hunting),
            pawn.workSettings.WorkIsActive(WorkTypeDefOf.Handling),
            primary != null,
            primary?.def.IsMeleeWeapon ?? false,
            primary?.def.IsRangedWeapon ?? false,
            pawn.WorkTagIsDisabled(WorkTags.Violent)
        );
    }

    internal static MasterMode ComposeMasterMode(
        bool hunting,
        bool handling,
        bool hasPrimary,
        bool primaryIsMelee,
        bool primaryIsRanged,
        bool violentDisabled
    )
    {
        var mode = MasterMode.Manual;

        if (hunting)
        {
            mode |= MasterMode.Hunters;
        }

        if (handling)
        {
            mode |= MasterMode.Trainers;
        }

        // no weapon = melee
        if (!hasPrimary || primaryIsMelee)
        {
            mode |= MasterMode.Melee;
        }

        if (primaryIsRanged)
        {
            mode |= MasterMode.Ranged;
        }

        mode |= violentDisabled ? MasterMode.NonViolent : MasterMode.Violent;

        return mode;
    }

    public static List<Pawn> GetMasterOptions(this PawnKindDef pawnkind, Map map, MasterMode mode)
    {
        // check if we have a cached version
        var masterCache = Manager.For(map).LivestockCaches().MasterCache;

        // does it exist at all?
        var key = (pawnkind, map, mode);
        var cacheExists = masterCache.ContainsKey(key);

        // is it up to date?
        if (cacheExists && masterCache[key].TryGetValue(out var cached) && cached != null)
        {
            _ = cached.RemoveAll(p => p.DestroyedOrNull() || p.Dead);
            cached.Shuffle();
            return cached;
        }

        // if not, get a new list.
        cached =
        [
            .. map.mapPawns.FreeColonistsSpawned.Where(p =>
                !p.Dead
                &&
                // matches mode
                (p.GetMasterMode() & mode) != MasterMode.Manual
            ),
        ];

        // update if key exists
        if (cacheExists)
        {
            _ = masterCache[key].Update(cached);
        }
        // else add it
        else
        {
            // severely limit cache to only apply for one cycle (one job)
#pragma warning disable CS0618 // TODO: Use CachedValue's 'updated' constructor once Laboratory v0.25 has been out for a while.
            masterCache.Add(key, new(cached, 2));
#pragma warning restore CS0618
        }

        cached.Shuffle();
        return cached;
    }

    public static IEnumerable<Pawn> GetTame(
        this PawnKindDef pawnKind,
        Map map,
        bool includeGuests = true
    )
    {
        var tameCache = Manager.For(map).LivestockCaches().TameCache;

        var key = (pawnKind, map.uniqueID, includeGuests);
        if (tameCache.TryGetValue(key, out var pawns))
        {
            _ = pawns.RemoveAll(p => p.DestroyedOrNull() || p.Dead);
            return pawns;
        }

        List<Pawn> getter()
        {
            return [.. pawnKind.GetAll(map).Where(p => p.IsTame(includeGuests))];
        }

        tameCache.Add(key, getter);
        return getter();
    }

    public static IEnumerable<Pawn> GetTame(
        this PawnKindDef pawnKind,
        Map map,
        AgeAndSex ageSex,
        bool cached = true,
        bool includeGuests = true
    )
    {
        var tameSexedCache = Manager.For(map).LivestockCaches().TameSexedCache;

        var key = (pawnKind, map.uniqueID, ageSex, includeGuests);
        if (!cached)
        {
            tameSexedCache.Invalidate(key);
        }
        if (tameSexedCache.TryGetValue(key, out var pawns) && pawns != null)
        {
            _ = pawns.RemoveAll(p => p.DestroyedOrNull() || p.Dead);
            return pawns;
        }

        List<Pawn> getter()
        {
            return [.. pawnKind.GetAll(map, ageSex).Where(p => p.IsTame(includeGuests))];
        }

        tameSexedCache.Add(key, getter);
        return getter();
    }

    public static IEnumerable<Pawn> GetTrainers(this PawnKindDef pawnkind, Map map, MasterMode mode)
    {
#if v1_5
        var wildness = pawnkind.RaceProps.wildness;
#else
        var wildness = pawnkind.race.statBases.GetStatValueFromList(StatDefOf.Wildness, 0f);
#endif
        var minimumSkill = MinimumHandlingSkill(wildness);

        // skill high enough to handle (copied from StatWorker_MinimumHandlingSkill)
        // NOTE: This does NOT apply postprocessing, so scenario and other offsets DO NOT apply.
        // we can't actually use StatRequests because they're hardcoded for either Things or BuildableDefs.
        return pawnkind
            .GetMasterOptions(map, mode)
            .Where(p => p.skills.GetSkill(SkillDefOf.Animals).Level >= minimumSkill);
    }

    internal static float MinimumHandlingSkill(float wildness) =>
        Mathf.Clamp(GenMath.LerpDouble(0.3f, 1f, 0f, 9f, wildness), 0f, 20f);

    public static IEnumerable<Pawn> GetWild(this PawnKindDef pawnKind, Map map)
    {
        var wildCache = Manager.For(map).LivestockCaches().WildCache;

        var key = (pawnKind, map.uniqueID);
        if (wildCache.TryGetValue(key, out var pawns))
        {
            _ = pawns.RemoveAll(p => p.DestroyedOrNull() || p.Dead);
            return pawns;
        }

        List<Pawn> getter()
        {
            return [.. pawnKind.GetAll(map).Where(p => p.Faction == null)];
        }

        wildCache.Add(key, getter);
        return getter();
    }

    public static IEnumerable<Pawn> GetWild(this PawnKindDef pawnKind, Map map, AgeAndSex ageSex)
    {
        var wildSexedCache = Manager.For(map).LivestockCaches().WildSexedCache;

        var key = (pawnKind, map.uniqueID, ageSex);
        if (wildSexedCache.TryGetValue(key, out var pawns))
        {
            _ = pawns.RemoveAll(p => p.DestroyedOrNull() || p.Dead);
            return pawns;
        }

        List<Pawn> getter()
        {
            return [.. pawnKind.GetAll(map, ageSex).Where(p => p.Faction == null)];
        }

        wildSexedCache.Add(key, getter);
        return getter();
    }

    public static bool Juvenile(this AgeAndSex ageSex) =>
        ageSex is AgeAndSex.JuvenileFemale or AgeAndSex.JuvenileMale;

    public static bool Milkable(this PawnKindDef pawnKind)
    {
        if (pawnKind == null)
        {
            return false;
        }

        var ret = false;
        if (MilkablePawnKindCache.TryGetValue(pawnKind, out var cachedValue))
        {
            if (cachedValue.TryGetValue(out ret))
            {
                return ret;
            }

            ret = pawnKind
                .race.comps.OfType<CompProperties_Milkable>()
                .Any(cp => cp.milkDef != null);
            _ = cachedValue.Update(ret);
            return ret;
        }

        ret = pawnKind.race.comps.OfType<CompProperties_Milkable>().Any(cp => cp.milkDef != null);
#pragma warning disable CS0618 // TODO: Use CachedValue's 'updated' constructor once Laboratory v0.25 has been out for a while.
        MilkablePawnKindCache.Add(pawnKind, new CachedValue<bool>(ret, int.MaxValue));
#pragma warning restore CS0618
        return ret;
    }

    public static bool Milkable(this Pawn pawn)
    {
        var milkablePawnCache = Manager.For(pawn.Map).LivestockCaches().MilkablePawnCache;

        if (milkablePawnCache.TryGetValue(pawn, out var cachedValue))
        {
            if (cachedValue.TryGetValue(out var value))
            {
                return value;
            }

            value = pawn.IsPawnMilkable();
            _ = milkablePawnCache[pawn].Update(value);
            return value;
        }

        var ret = pawn.IsPawnMilkable();
#pragma warning disable CS0618 // TODO: Use CachedValue's 'updated' constructor once Laboratory v0.25 has been out for a while.
        milkablePawnCache.Add(pawn, new CachedValue<bool>(ret, 5000));
#pragma warning restore CS0618
        return ret;
    }

    public static bool PawnIsOfAgeSex(this Pawn p, AgeAndSex ageSex) =>
        IsOfAgeSex(p.gender, p.ageTracker.CurLifeStageIndex, ageSex);

    /// <summary>
    /// Core classification logic behind <see cref="PawnIsOfAgeSex"/>, extracted so it's
    /// unit-testable against plain <see cref="Gender"/>/<c>int</c> values without a live
    /// <see cref="Pawn"/>.
    /// </summary>
    /// <remarks>
    /// Deliberate simplifications: anything with a lifestage index
    /// of 2 or greater counts as adult, and anything non-male counts as female.
    /// </remarks>
    internal static bool IsOfAgeSex(Gender gender, int lifeStageIndex, AgeAndSex ageSex) =>
        ageSex switch
        {
            AgeAndSex.AdultFemale => gender != Gender.Male && lifeStageIndex >= 2,
            AgeAndSex.AdultMale => gender == Gender.Male && lifeStageIndex >= 2,
            AgeAndSex.JuvenileFemale => gender != Gender.Male && lifeStageIndex < 2,
            AgeAndSex.JuvenileMale => gender == Gender.Male && lifeStageIndex < 2,
            _ => throw new ArgumentOutOfRangeException(nameof(ageSex), ageSex, null),
        };

    public static bool Shearable(this PawnKindDef pawnKind)
    {
        if (pawnKind == null)
        {
            return false;
        }

        var ret = false;
        if (ShearablePawnKindCache.TryGetValue(pawnKind, out var cachedValue))
        {
            if (cachedValue.TryGetValue(out ret))
            {
                return ret;
            }

            ret = pawnKind
                .race.comps.OfType<CompProperties_Shearable>()
                .Any(cp => cp.woolDef != null);
            _ = cachedValue.Update(ret);
            return ret;
        }

        ret = pawnKind.race.comps.OfType<CompProperties_Shearable>().Any(cp => cp.woolDef != null);
#pragma warning disable CS0618 // TODO: Use CachedValue's 'updated' constructor once Laboratory v0.25 has been out for a while.
        ShearablePawnKindCache.Add(pawnKind, new CachedValue<bool>(ret, int.MaxValue));
#pragma warning restore CS0618
        return ret;
    }

    public static bool Shearable(this Pawn pawn)
    {
        var shearablePawnCache = Manager.For(pawn.Map).LivestockCaches().ShearablePawnCache;

        if (shearablePawnCache.TryGetValue(pawn, out var cachedValue))
        {
            if (cachedValue.TryGetValue(out var value))
            {
                return value;
            }

            value = pawn.IsPawnShearable();
            _ = shearablePawnCache[pawn].Update(value);
            return value;
        }

        var ret = pawn.IsPawnShearable();
#pragma warning disable CS0618 // TODO: Use CachedValue's 'updated' constructor once Laboratory v0.25 has been out for a while.
        shearablePawnCache.Add(pawn, new CachedValue<bool>(ret, 5000));
#pragma warning restore CS0618
        return ret;
    }

    public static int TicksTillHarvestable(this CompHasGatherableBodyResource comp) =>
        comp.parent is not Pawn pawn
            ? throw new ArgumentException("harvestable should always be on a Pawn")
            : TicksTillHarvestable(
                comp.GatherResourcesIntervalDays,
                comp.Fullness,
                PawnUtility.BodyResourceGrowthSpeed(pawn)
            );

    internal static int TicksTillHarvestable(float intervalDays, float fullness, float growthSpeed)
    {
        var growthRatePerTick = 1f / (intervalDays * GenDate.TicksPerDay) * growthSpeed;

        return Mathf.CeilToInt((1 - fullness) / growthRatePerTick);
    }

    public static bool VisiblyPregnant(this Pawn pawn) =>
        pawn?.health.hediffSet.GetFirstHediff<Hediff_Pregnant>()?.Visible ?? false;

    private static bool IsPawnMilkable(this Pawn pawn) =>
        pawn?.TryGetComp<CompMilkable>()?.Active ?? false;

    private static bool IsPawnShearable(this Pawn pawn) =>
        pawn?.TryGetComp<CompShearable>()?.Active ?? false;
}
