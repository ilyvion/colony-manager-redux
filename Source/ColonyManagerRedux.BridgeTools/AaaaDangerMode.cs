// AaaaDangerMode.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>Switches a map into or out of AAAA's danger mode and reports the jobs' areas.</summary>
    [Tool(
        "cmr/aaaa_danger_mode",
        Description = "Switch a map into or out of Allowed Area Automatic Adapter (AAAA) danger mode, "
            + "through AAAA's own code, as a raid would. Needs AAAA active. "
            + "AAAA moves colonists to their safe areas ('<area>#safe' by default), and this mod's "
            + "integration moves the areas of each job field whose evacuation toggle is on. "
            + "The map stays in danger mode until called with danger false. "
            + "evacuation and createSafeAreas set up a colony for the check; their changes stay.",
        ResultDescription = "Returns success, message, map, createdAreas, areas (the map's allowed "
            + "areas), jobs (one entry per AAAA job field: id, def, field, evacuation (the "
            + "field's toggle), hidden (toggle not shown), before and after (area labels; null "
            + "is unrestricted)) and errors (error lines logged during the switch)."
    )]
    public static object AaaaDangerMode(
        [ToolParameter(Description = "true enters danger mode; false returns to normal mode.")]
            bool danger = true,
        [ToolParameter(Description = "Map uniqueID. -1 is the current map.")] int mapId = -1,
        [ToolParameter(
            Description = "Before switching, turn on the evacuation toggle of every AAAA job field on the map."
        )]
            bool evacuation = false,
        [ToolParameter(
            Description = "Before switching, create the missing safe area of each area the job fields "
                + "with evacuation on use (no area included), as AAAA names them."
        )]
            bool createSafeAreas = false
    ) => AaaaDangerModeSwitch.Run(danger, mapId, evacuation, createSafeAreas);
}

/// <summary><c>cmr/aaaa_danger_mode</c>: switches AAAA's danger mode on a map.</summary>
internal static class AaaaDangerModeSwitch
{
    private const string WatcherTypeName = "seekiworks_AllowedAreaAutomaticAdapter.Watcher";
    private const string SuffixFieldName = "seekiworks_AllowedAreaAutomaticAdapter.Setting:suffix";
    private const string DefaultSuffix = "#safe";

    // The AAAA integration assembly is loaded only with AAAA, so the companion doesn't reference
    // it, and reads its comp by name.
    private const string CompTypeName = "ColonyManagerRedux.AAAA.Core.AAAAManagerJobComp";
    private const string EvacuationFieldName = "_useAAAAEvacuation";

    public static object Run(bool danger, int mapId, bool evacuation, bool createSafeAreas)
    {
        var watcher = AccessTools.TypeByName(WatcherTypeName);
        if (watcher == null)
        {
            return ColonyManagerReduxBridgeTools.Failure("AAAA is not active.");
        }
        var methodName = danger ? "AllowedAreaChangeDangerMode" : "AllowedAreaChangeNormalMode";
        var method = AccessTools.Method(watcher, methodName);
        if (method == null)
        {
            return ColonyManagerReduxBridgeTools.Failure(
                $"AAAA has no {WatcherTypeName}.{methodName}."
            );
        }

        var map = ResolveMap(mapId);
        if (map == null)
        {
            return ColonyManagerReduxBridgeTools.Failure(
                mapId == -1 ? "No map is loaded." : $"No map has the id {mapId}."
            );
        }

        var fields = Manager
            .For(map)
            .JobTracker.Jobs.SelectMany(job =>
                job.CompsOfType<ManagerJobComp>()
                    .Where(c => c.GetType().FullName == CompTypeName)
                    .SelectMany(c => JobFields(job, c))
            )
            .ToList();

        if (evacuation)
        {
            foreach (var field in fields)
            {
                field.EnableEvacuation();
            }
        }

        List<string> createdAreas = [];
        if (createSafeAreas)
        {
            var created = CreateSafeAreas(map, fields, createdAreas);
            if (created != null)
            {
                return ColonyManagerReduxBridgeTools.Failure(created);
            }
        }

        var before = fields.Select(f => f.ReadAreas()).ToList();

        var errorSnapshot = SnapshotLogErrors();
        string? exception = null;
        try
        {
            // AllowedAreaChangeNormalMode(Map map, bool reverseLookup = false)
            object[] args = method.GetParameters().Length == 1 ? [map] : [map, false];
            _ = method.Invoke(null, args);
        }
        catch (TargetInvocationException ex)
        {
            exception = $"{ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}";
        }
        var errors = NewLogErrors(errorSnapshot);

        var jobs = fields
            .Select(
                (f, i) =>
                    new
                    {
                        id = f.Job.GetUniqueLoadID(),
                        def = f.Job.Def.defName,
                        field = f.AreaFieldName,
                        evacuation = f.Evacuation,
                        hidden = f.Hidden,
                        before = before[i],
                        after = f.ReadAreas(),
                    }
            )
            .ToList();

        return new
        {
            success = exception == null,
            message = exception != null
                ? $"AAAA's {methodName} threw {exception}"
                : $"{map} is in {(danger ? "danger" : "normal")} mode; {jobs.Count} job field(s), "
                    + $"{jobs.Count(j => !AreasEqual(j.before, j.after))} changed.",
            map = MapSummary(map),
            createdAreas,
            areas = map.areaManager.AllAreas.OfType<Area_Allowed>().Select(a => a.Label).ToList(),
            jobs,
            errors,
        };
    }

    /// <summary>
    /// Creates <c>&lt;label&gt;&lt;suffix&gt;</c> for each area label the fields with evacuation on
    /// use, unless an allowed area has that label; returns why it couldn't, or null.
    /// </summary>
    private static string? CreateSafeAreas(
        Map map,
        List<AaaaJobField> fields,
        List<string> createdAreas
    )
    {
        var suffix = AccessTools.Field(SuffixFieldName)?.GetValue(null) as string;
        if (suffix.NullOrEmpty())
        {
            suffix = DefaultSuffix;
        }
        var noArea = "NoAreaAllowed".Translate().ToString();
        var labels = fields
            .Where(f => f.Evacuation == true)
            .SelectMany(f => f.ReadAreas() ?? [])
            .Select(label => (label ?? noArea) + suffix)
            .Distinct()
            .ToList();
        foreach (var label in labels)
        {
            if (
                map
                    .areaManager.AllAreas.OfType<Area_Allowed>()
                    .Any(a => string.Equals(a.Label, label, StringComparison.OrdinalIgnoreCase))
            )
            {
                continue;
            }
            if (!map.areaManager.TryMakeNewAllowed(out var area))
            {
                return $"Could not create the area '{label}': the map has the most allowed areas it can.";
            }
            area.RenamableLabel = label;
            createdAreas.Add(label);
        }
        return null;
    }

    private static bool AreasEqual(List<string?>? a, List<string?>? b) =>
        a == null || b == null ? a == b : a.SequenceEqual(b);

    /// <summary>
    /// One entry per field of <paramref name="comp"/>'s <c>CompProperties_AAAAManagerJob.fields</c>,
    /// paired with the comp's runtime field of the same index.
    /// </summary>
    private static IEnumerable<AaaaJobField> JobFields(ManagerJob job, ManagerJobComp comp)
    {
        if (ReadField(comp.Props, "fields") is not IList propsFields)
        {
            yield break;
        }
        var compFields = ReadField(comp, "Fields") is IList list ? list : null;
        for (var i = 0; i < propsFields.Count; i++)
        {
            var fieldName = ReadField(propsFields[i], "jobAreaFieldName") as string ?? "";
            yield return new AaaaJobField(
                job,
                fieldName,
                AccessTools.Field(job.GetType(), fieldName),
                compFields != null && i < compFields.Count ? compFields[i] : null
            );
        }
    }

    private static object? ReadField(object? obj, string name) =>
        obj == null ? null : AccessTools.Field(obj.GetType(), name)?.GetValue(obj);

    /// <summary>
    /// A job's area field, with <c>CompField</c> the comp's <c>AAAAManagerJobCompField</c> for it.
    /// </summary>
    private sealed record AaaaJobField(
        ManagerJob Job,
        string AreaFieldName,
        FieldInfo? AreaField,
        object? CompField
    )
    {
        public bool? Evacuation => ReadField(CompField, EvacuationFieldName) as bool?;

        public bool? Hidden =>
            CompField == null
                ? null
                : AccessTools.Method(CompField.GetType(), "IsHidden")?.Invoke(CompField, null)
                    as bool?;

        public void EnableEvacuation()
        {
            if (CompField != null)
            {
                AccessTools
                    .Field(CompField.GetType(), EvacuationFieldName)
                    ?.SetValue(CompField, true);
            }
        }

        /// <summary>The field's area labels; null for a missing field, a null entry for no area.</summary>
        public List<string?>? ReadAreas() =>
            AreaField?.GetValue(Job) switch
            {
                Area area => [area.Label],
                IEnumerable<Area?> areas => [.. areas.Select(a => a?.Label)],
                _ => AreaField == null ? null : [null],
            };
    }
}
