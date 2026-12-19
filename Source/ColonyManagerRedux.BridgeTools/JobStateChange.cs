// JobStateChange.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

/// <summary><c>cmr/set_job_state</c>: puts a job into a chosen state.</summary>
internal static class JobStateChange
{
    private static readonly string[] Actions =
    [
        "suspend",
        "resume",
        "error",
        "overdue",
        "force_update",
        "manage",
        "unmanage",
        "delete",
        "top",
        "bottom",
        "up",
        "down",
    ];

    /// <summary>Frames for <c>AlertsReadout</c> to check every alert once.</summary>
    private const int AlertsReadoutFrames = 30;

    /// <summary>The tick before which <c>AlertsReadout</c> shows no alert.</summary>
    private const int AlertsReadoutStartTick = 600;

    public static async Task<object> RunAsync(
        IRimBridgeContext ctx,
        string jobId,
        string action,
        string message,
        float days,
        bool skipCleanUp,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrEmpty(jobId))
        {
            return ColonyManagerReduxBridgeTools.Failure("jobId is required.");
        }
        var job = FindJob(jobId, Find.CurrentMap);
        if (job == null)
        {
            return ColonyManagerReduxBridgeTools.Failure($"No job has the id '{jobId}'.");
        }
        var known = Actions.FirstOrDefault(a =>
            string.Equals(a, action, StringComparison.OrdinalIgnoreCase)
        );
        if (known == null)
        {
            return ColonyManagerReduxBridgeTools.Failure(
                $"Unknown action '{action}'. Use one of: {string.Join(", ", Actions)}."
            );
        }

        var before = JobSummary(job, recount: false);
        var tracker = job.Manager.JobTracker;
        var notes = new List<string>();
        string done;
        switch (known)
        {
            case "suspend":
                job.IsSuspended = true;
                done = "Suspended the job.";
                break;
            case "resume":
                job.IsSuspended = false;
                done = "Resumed the job.";
                break;
            case "error":
                // The IsSuspended setter clears CausedException, so it goes first.
                job.IsSuspended = true;
                job.CausedException = new InvalidOperationException(message);
                done = "Suspended the job with an error.";
                break;
            case "overdue":
                var now = Find.TickManager.TicksGame;
                var lastAction = now - job.UpdateInterval.Ticks - (int)(days * GenDate.TicksPerDay);
                if (lastAction < 0)
                {
                    return ColonyManagerReduxBridgeTools.Failure(
                        $"The game is at tick {now}: the job can't have been last updated "
                            + $"{now - lastAction} ticks ago. Advance at least {-lastAction} ticks "
                            + "first (rimworld/set_time_speed Ultrafast with ultraSpeedBoost), "
                            + "or pass fewer days."
                    );
                }
                job.SetLastActionTick(lastAction);
                done = $"The job was last updated at tick {lastAction}.";
                notes.AddRange(OverdueAlertNotes(job, days));
                break;
            case "force_update":
                job.Untouch();
                done = "Requested a force update.";
                break;
            case "manage":
                job.IsManaged = true;
                done = "The job is managed.";
                break;
            case "unmanage":
                job.IsManaged = false;
                done = "The job is no longer managed.";
                break;
            case "delete":
                tracker.Delete(job, cleanup: !skipCleanUp);
                done = skipCleanUp ? "Deleted the job without its clean-up." : "Deleted the job.";
                break;
            default:
                done = Reorder(job, tracker, known);
                break;
        }

        // The mod's alerts cache their reports for a number of ticks, which don't pass while
        // paused, and the readout checks each alert only once every 24 frames.
        foreach (var alert in Find.Alerts.AllAlerts.OfType<IJobStateAlert>())
        {
            alert.InvalidateCache();
        }
        await ctx.Game.FramesAsync(AlertsReadoutFrames, cancellationToken);
        if (Find.TickManager.TicksGame < AlertsReadoutStartTick)
        {
            notes.Add(
                $"The game is at tick {Find.TickManager.TicksGame}: no alert shows before tick "
                    + $"{AlertsReadoutStartTick} (rimworld/step_game_ticks)."
            );
        }
        var (alerts, managerAlerts, alertsError) = await ListAlertsAsync(ctx, cancellationToken);
        if (alertsError != null)
        {
            notes.Add($"rimworld/list_alerts failed: {alertsError}");
        }

        return new
        {
            success = true,
            message = done,
            notes,
            before,
            after = tracker.HasJob(job) ? JobSummary(job, recount: false) : null,
            alerts,
            managerAlerts,
        };
    }

    private static string Reorder(ManagerJob job, JobTracker tracker, string action)
    {
        var (top, bottom) = job.Tab.GetJobOrderBounds(job, tracker);
        var from = job.Priority;
        switch (action)
        {
            case "top" or "up" when top:
                return $"The job is already first of its kind (priority {from}).";
            case "bottom" or "down" when bottom:
                return $"The job is already last of its kind (priority {from}).";
            case "top":
                job.Tab.TopPriority(tracker, job);
                break;
            case "up":
                job.Tab.IncreasePriority(tracker, job);
                break;
            case "down":
                job.Tab.DecreasePriority(tracker, job);
                break;
            default:
                job.Tab.BottomPriority(tracker, job);
                break;
        }
        return $"Moved the job {action}: priority {from} → {job.Priority}.";
    }

    /// <summary>The reasons the 'jobs not updating' alert won't list an overdue job.</summary>
    private static IEnumerable<string> OverdueAlertNotes(ManagerJob job, float days)
    {
        var settings = ColonyManagerReduxMod.Settings;
        if (!settings.ShowJobsNotUpdatingAlert)
        {
            yield return "The 'jobs not updating' alert is turned off in the mod settings.";
        }
        if (!job.IsManaged)
        {
            yield return "The job isn't managed, so the alert ignores it.";
        }
        if (job.IsSuspended)
        {
            yield return "The job is suspended, so the alert ignores it.";
        }
        if (days < settings.DaysBeforeShowingAlert)
        {
            yield return $"The alert shows from {settings.DaysBeforeShowingAlert} days overdue.";
        }
        if (settings.ShowNoManagerAlert && Alert_NoManager.NeedsManager(job.Manager.map))
        {
            yield return "The map has no manager, so the 'no manager' alert shows instead "
                + "(cmr/setup_manager_colony gives it one).";
        }
    }

    private static async Task<(
        List<string> Alerts,
        List<object> ManagerAlerts,
        string? Error
    )> ListAlertsAsync(IRimBridgeContext ctx, CancellationToken cancellationToken)
    {
        var result = await ctx.Tools.CallAsync(
            "rimworld/list_alerts",
            new { limit = 100 },
            cancellationToken: cancellationToken
        );
        if (
            !result.Succeeded()
            || !result.TryReadResult<System.Collections.IEnumerable>(out var raw, "alerts")
        )
        {
            return ([], [], result.Error?.ToString() ?? "no alerts in its result");
        }

        var alerts = new List<string>();
        var managerAlerts = new List<object>();
        foreach (var alert in raw)
        {
            var label = ReadMember(alert, "label");
            alerts.Add(label ?? "");
            if (
                ReadMember(alert, "type")
                    ?.StartsWith($"{nameof(ColonyManagerRedux)}.", StringComparison.Ordinal) == true
            )
            {
                managerAlerts.Add(
                    new
                    {
                        label,
                        priority = ReadMember(alert, "priority"),
                        explanation = ReadMember(alert, "explanation"),
                    }
                );
            }
        }
        return (alerts, managerAlerts, null);
    }

    /// <summary>A member of one entry of a tool's result: a dictionary or a plain object.</summary>
    private static string? ReadMember(object? item, string name) =>
        item switch
        {
            null => null,
            System.Collections.IDictionary dictionary => dictionary.Contains(name)
                ? dictionary[name]?.ToString()
                : null,
            _ => item.GetType().GetProperty(name)?.GetValue(item)?.ToString(),
        };
}
