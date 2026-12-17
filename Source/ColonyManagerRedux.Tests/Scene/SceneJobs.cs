// SceneJobs.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Shared job factories for scene tests. Each job keeps the scene's fresh default settings and
/// pins the job's own settings to one known baseline, which a test then adjusts.
/// </summary>
internal static class SceneJobs
{
    /// <summary>A trigger target no test map reaches, so the job always wants more.</summary>
    public const int FarTarget = 100000;

    public static ThingDef SteelVein => DefDatabase<ThingDef>.GetNamed("MineableSteel");

    /// <summary>
    /// Adds a Mining job with its roof, room and reachability checks off that mines steel veins,
    /// may deconstruct walls (while <see cref="ManagerJob_Mining.DeconstructBuildings"/> is on),
    /// and counts only steel, up to <paramref name="targetCount"/>.
    /// </summary>
    public static ManagerJob_Mining AddMiningJob(
        this ManagerScene scene,
        int targetCount = FarTarget
    )
    {
        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");
        job.CheckRoofSupport = false;
        job.CheckRoomDivision = false;
        job.ShouldCheckReachable = false;
        job.AllowedMinerals.Clear();
        _ = job.AllowedMinerals.Add(SteelVein);
        job.AllowedBuildings.Clear();
        _ = job.AllowedBuildings.Add(ThingDefOf.Wall);
        job.TriggerThreshold.ThresholdFilter.SetDisallowAll();
        job.TriggerThreshold.ThresholdFilter.SetAllow(ThingDefOf.Steel, true);
        job.TriggerThreshold.Op = Trigger_Threshold.Ops.LowerThan;
        job.TriggerThreshold.TargetCount = targetCount;
        return job;
    }

    /// <summary>
    /// Adds a Hunting job with its reachability check off that hunts only
    /// <paramref name="prey"/> and counts only its <paramref name="resource"/>, up to
    /// <paramref name="targetCount"/>. Spawns a colonist at <paramref name="colonistCell"/> when
    /// given, for code that judges reachability from the colony.
    /// </summary>
    public static ManagerJob_Hunting AddHuntingJob(
        this ManagerScene scene,
        PawnKindDef prey,
        ManagerJob_Hunting.HuntingTargetResource resource =
            ManagerJob_Hunting.HuntingTargetResource.Meat,
        int targetCount = FarTarget,
        IntVec3? colonistCell = null
    )
    {
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        job.ShouldCheckReachable = false;
        job.TargetResource = resource;
        job.AllowedAnimals.Clear();
        _ = job.AllowedAnimals.Add(prey);
        job.TriggerThreshold.ThresholdFilter.SetDisallowAll();
        job.TriggerThreshold.ThresholdFilter.SetAllow(ResourceOf(prey, resource), true);
        job.TriggerThreshold.Op = Trigger_Threshold.Ops.LowerThan;
        job.TriggerThreshold.TargetCount = targetCount;
        if (colonistCell is { } cell)
        {
            _ = scene.SpawnColonist(cell);
        }
        return job;
    }

    /// <summary>The thing a hunt of <paramref name="kind"/> yields as <paramref name="resource"/>.</summary>
    public static ThingDef ResourceOf(
        PawnKindDef kind,
        ManagerJob_Hunting.HuntingTargetResource resource
    ) =>
        resource == ManagerJob_Hunting.HuntingTargetResource.Meat
            ? kind.race.race.meatDef
            : kind.race.race.leatherDef;
}
