// Alerts.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class Alert_AutoslaughterOverlap : Alert
{
    private readonly CachedValue<List<ManagerJob_Livestock>> _overlappingJobs;
    private int _nextJobToShow;

    public Alert_AutoslaughterOverlap()
    {
        defaultLabel = "ColonyManagerRedux.Alerts.AutoslaughterOverlapLabel".Translate();

        _overlappingJobs = new(() => [.. ManagerAlertMaps.HomeMaps.SelectMany(OverlappingJobs)]);
    }

    public override AlertPriority Priority => AlertPriority.Medium;

    public override AlertReport GetReport() => _overlappingJobs.Value.Count > 0;

    public override TaggedString GetExplanation() =>
        "ColonyManagerRedux.Alerts.AutoslaughterOverlap".Translate(
            "ColonyManagerRedux.Livestock.CullExcess".Translate(),
            "- "
                + _overlappingJobs
                    .Value.Select(job =>
                        ManagerAlertMaps.OnMapText(
                            job.TriggerPawnKind.pawnKind!.race.race.AnyPawnKind.GetLabelPlural(),
                            job.Manager.map
                        )
                    )
                    .Distinct()
                    .Join(delimiter: "\n- ")
        );

    protected override void OnClick()
    {
        if (ManagerAlertMaps.Next(_overlappingJobs.Value, ref _nextJobToShow) is { } job)
        {
            ManagerAlertMaps.ShowJob(job);
        }
    }

    /// <summary>
    /// The livestock jobs on <paramref name="map"/> that cull animals that the map's auto-slaughter
    /// also limits.
    /// </summary>
    private static IEnumerable<ManagerJob_Livestock> OverlappingJobs(Map map)
    {
        var autoSlaughterAnimals = AutoSlaughterVanillaAnimals(map).ToHashSet();
        return Manager
            .For(map)
            .JobTracker.JobsOfType<ManagerJob_Livestock>()
            .Where(job =>
                job.CullExcess
                && job.TriggerPawnKind.pawnKind != null
                && autoSlaughterAnimals.Contains(job.TriggerPawnKind.pawnKind.race)
            );
    }

    private static IEnumerable<ThingDef> AutoSlaughterVanillaAnimals(Map map)
    {
        foreach (var config in map.autoSlaughterManager.configs)
        {
            if (
                IsAutoSlaughterConfigActive(
                    config.maxTotal,
                    config.maxFemales,
                    config.maxFemalesYoung,
                    config.maxMales,
                    config.maxMalesYoung
                )
            )
            {
                yield return config.animal;
            }
        }
    }

    /// <summary>
    /// An <see cref="AutoSlaughterConfig"/> is "active" (worth flagging as potentially
    /// overlapping with a Colony Manager cull-excess job) if any of its five max-count fields
    /// isn't <c>-1</c>, RimWorld's sentinel for "unlimited"/"off".
    /// </summary>
    internal static bool IsAutoSlaughterConfigActive(
        int maxTotal,
        int maxFemales,
        int maxFemalesYoung,
        int maxMales,
        int maxMalesYoung
    ) =>
        maxTotal != -1
        || maxFemales != -1
        || maxFemalesYoung != -1
        || maxMales != -1
        || maxMalesYoung != -1;
}
