// SetJobState.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>Puts a job into a chosen state and reports the alerts that follow.</summary>
    [Tool(
        "cmr/set_job_state",
        Description = "Put a manager job into a chosen state, in this game only. "
            + "Actions: suspend, resume, error (suspends it with an exception, as a throwing job would), "
            + "overdue (last updated its interval plus 'days' ago), force_update, manage, unmanage, "
            + "delete, and the order buttons top, bottom, up, down. "
            + "error leaves the job suspended until resume.",
        ResultDescription = "Returns success, message, notes (why an expected alert may not show), "
            + "before and after (cmr/describe_jobs job summaries; after is null for delete), "
            + "alerts (every active alert's label, read 30 frames later)"
            + "and managerAlerts (this mod's active alerts: label, priority, explanation)."
    )]
    public static Task<object> SetJobState(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken,
        [ToolParameter(
            Description = "Required. The job: its unique load id (any map) or bare load id (current map)."
        )]
            string jobId = "",
        [ToolParameter(
            Description = "Required. suspend, resume, error, overdue, force_update, manage, unmanage, delete, top, bottom, up or down."
        )]
            string action = "",
        [ToolParameter(Description = "For error: the exception's message.")]
            string message = "Error set by cmr/set_job_state",
        [ToolParameter(
            Description = "For overdue: how many days past its update interval the job is."
        )]
            float days = 1f,
        [ToolParameter(
            Description = "For delete: skip the job's clean-up (its designations etc. stay)."
        )]
            bool skipCleanUp = false
    ) => JobStateChange.RunAsync(ctx, jobId, action, message, days, skipCleanUp, cancellationToken);
}
