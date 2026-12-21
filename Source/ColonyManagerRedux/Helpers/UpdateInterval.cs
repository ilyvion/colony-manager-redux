// UpdateInterval.cs
// Copyright Karel Kroeze, 2019-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ColonyManagerRedux;

/// <summary>
/// Represents an update interval for manager jobs, including its tick value and display label.
/// </summary>
[HotSwappable]
public class UpdateInterval
{
    private readonly Func<string> _label;

    /// <summary>
    /// Creates an update interval with a fixed display label.
    /// </summary>
    /// <param name="ticks">The number of ticks between updates.</param>
    /// <param name="label">The display label.</param>
    public UpdateInterval(int ticks, string label)
        : this(ticks, () => label) { }

    /// <summary>
    /// Creates an update interval whose display label is produced each time it is read, so a
    /// translated label follows a change of language.
    /// </summary>
    /// <param name="ticks">The number of ticks between updates.</param>
    /// <param name="label">Produces the display label.</param>
    public UpdateInterval(int ticks, Func<string> label)
    {
        ArgumentNullException.ThrowIfNull(label);

        Ticks = ticks;
        _label = label;
    }

    /// <summary>
    /// Gets the display label for this update interval.
    /// </summary>
    public string Label => _label();

    /// <summary>
    /// Gets the number of ticks for this update interval.
    /// </summary>
    public int Ticks { get; }

    /// <summary>
    /// The tick counts of the built-in update interval options, without labels so settings
    /// loading can use them before translations are available.
    /// </summary>
    internal static readonly IReadOnlyList<int> BuiltInTicks =
    [
        GenDate.TicksPerHour,
        GenDate.TicksPerHour * 2,
        GenDate.TicksPerHour * 4,
        GenDate.TicksPerHour * 8,
        GenDate.TicksPerDay,
        GenDate.TicksPerTwelfth,
        GenDate.TicksPerYear,
    ];

    /// <summary>
    /// Gets a daily update interval instance.
    /// </summary>
    public static UpdateInterval Daily
    {
        get
        {
            field ??= new UpdateInterval(
                GenDate.TicksPerDay,
                () => LanguageData.UpdateInterval.Daily
            );

            return field;
        }
    }

    /// <summary>
    /// Draws the update interval UI for a manager job, including tooltips and interaction.
    /// </summary>
    /// <param name="canvas">The rectangle in which to draw.</param>
    /// <param name="job">The manager job to display the interval for.</param>
    /// <param name="exporting">Whether the UI is being exported (non-interactive).</param>
    /// <param name="suspended">Whether the job is suspended.</param>
    public static void Draw(Rect canvas, ManagerJob job, bool exporting, bool suspended)
    {
        ArgumentNullException.ThrowIfNull(job);

        var originalColor = GUI.color;
        var originalFont = Text.Font;
        var originalAnchor = Text.Anchor;

        using var _ = new DoOnDispose(() =>
        {
            GUI.color = originalColor;
            Text.Font = originalFont;
            Text.Anchor = originalAnchor;
        });

        var nextUpdateColor = suspended ? GenUI.MouseoverColor.Muted(1.5f) : GenUI.MouseoverColor;

        string lastUpdateTooltip;
        var display = ComputeIntervalDisplay(
            job.UpdateInterval.Ticks,
            job.HasBeenUpdated ? job.TicksSinceLastUpdate : 0,
            exporting,
            job.IsForceUpdatePending,
            job.HasBeenUpdated,
            suspended
        );
        var nextUpdate = display.NextUpdateHours;
        if (display.State == IntervalDisplayState.Exporting)
        {
            if (display.UseClock)
            {
                var nextUpdateHandle = new ClockHandle(nextUpdate, nextUpdateColor);
                var progressHandle = new ClockHandle(0f, Color.white);
                Clock.Draw(canvas.ContractedBy(4f), nextUpdateHandle, progressHandle);
            }
            else
            {
                var nextUpdateMarker = new CalendarMarker(
                    nextUpdate / GenDate.HoursPerDay,
                    nextUpdateColor,
                    false
                );
                var progressMarker = new CalendarMarker(0f, Color.white, true);
                Calendar.Draw(canvas.ContractedBy(2f), progressMarker, nextUpdateMarker);
            }

            lastUpdateTooltip = "";
        }
        else if (display.State == IntervalDisplayState.ForceUpdatePending)
        {
            GUI.color = nextUpdateColor;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(canvas, "- ! -");
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.LowerLeft;

            lastUpdateTooltip = LanguageData.Job.ForceUpdatePendingTooltip + " ";
        }
        else if (display.State == IntervalDisplayState.Progress)
        {
            var lastUpdate = job.TicksSinceLastUpdate;
            var progress = display.ProgressHours;
            var progressColour = display.ProgressColor;

            if (display.UseClock)
            {
                var nextUpdateHandle = new ClockHandle(nextUpdate, nextUpdateColor);
                var progressHandle = new ClockHandle(progress, progressColour);
                Clock.Draw(canvas.ContractedBy(4f), nextUpdateHandle, progressHandle);
            }
            else
            {
                var nextUpdateMarker = new CalendarMarker(
                    nextUpdate / GenDate.HoursPerDay,
                    nextUpdateColor,
                    false
                );
                var progressMarker = new CalendarMarker(
                    progress / GenDate.HoursPerDay,
                    progressColour,
                    true
                );
                Calendar.Draw(canvas.ContractedBy(2f), progressMarker, nextUpdateMarker);
            }

            lastUpdateTooltip =
                LanguageData.Job.LastUpdatedTooltip(lastUpdate.ToStringTicksToPeriod()) + " ";
        }
        else
        {
            GUI.color = nextUpdateColor;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(canvas, "---");
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.LowerLeft;

            lastUpdateTooltip = LanguageData.Job.NeverUpdatedTooltip + " ";
        }

        if (suspended)
        {
            lastUpdateTooltip += LanguageData.Job.ScheduledToBeUpdatedSuspendedTooltip(
                job.UpdateInterval.Ticks.ToStringTicksToPeriod()
            );
        }
        else
        {
            lastUpdateTooltip += LanguageData.Job.ScheduledToBeUpdatedTooltip(
                job.UpdateInterval.Ticks.ToStringTicksToPeriod()
            );
        }

        if (!exporting)
        {
            lastUpdateTooltip += "\n\n" + LanguageData.Job.ClickToChangeUpdateIntervalTooltip;
        }
        TooltipHandler.TipRegion(canvas, lastUpdateTooltip);

        if (!exporting)
        {
            Widgets.DrawHighlightIfMouseover(canvas);
            UIHighlighter.HighlightOpportunity(canvas, ManagerHighlightTags.UpdateInterval);
            if (Widgets.ButtonInvisible(canvas))
            {
                var options = new List<FloatMenuOption>();
                if (CanForceUpdate(job.IsSuspended, job.ShouldDoNow))
                {
                    options.Add(new FloatMenuOption(LanguageData.Job.ForceUpdate, job.Untouch));
                }
                else
                {
                    options.Add(
                        new FloatMenuOption(
                            LanguageData.Job.ForceUpdate
                                + " ("
                                + LanguageData.Job.AlreadyUpdatingOrSuspended
                                + ")",
                            null
                        )
                    );
                }
                foreach (var interval in Utilities.UpdateIntervalOptions)
                {
                    options.Add(
                        new FloatMenuOption(
                            LanguageData.Job.Update(interval.Label.UncapitalizeFirst()),
                            () => job.UpdateInterval = interval
                        )
                    );
                }

                Find.WindowStack.Add(new FloatMenu(options));
            }
        }
    }

    /// <summary>What <see cref="Draw"/> shows for a job.</summary>
    internal enum IntervalDisplayState
    {
        Exporting,
        ForceUpdatePending,
        Progress,
        NeverUpdated,
    }

    /// <summary>The presentation decisions for a job's update interval.</summary>
    internal readonly record struct IntervalDisplay(
        IntervalDisplayState State,
        bool UseClock,
        float NextUpdateHours,
        float ProgressHours,
        Color ProgressColor
    );

    internal static IntervalDisplay ComputeIntervalDisplay(
        int intervalTicks,
        int ticksSinceLastUpdate,
        bool exporting,
        bool forceUpdatePending,
        bool hasBeenUpdated,
        bool suspended
    )
    {
        var nextUpdate = (float)intervalTicks / GenDate.TicksPerHour;
        if (exporting)
        {
            return new(
                IntervalDisplayState.Exporting,
                nextUpdate < 12,
                nextUpdate,
                0f,
                Color.white
            );
        }
        if (forceUpdatePending)
        {
            return new(IntervalDisplayState.ForceUpdatePending, false, nextUpdate, 0f, Color.white);
        }
        if (!hasBeenUpdated)
        {
            return new(IntervalDisplayState.NeverUpdated, false, nextUpdate, 0f, Color.white);
        }

        var progress = (float)ticksSinceLastUpdate / GenDate.TicksPerHour;

        // Draw redder the further over time the job is; a zero-length interval is always fully over.
        var overdue = nextUpdate > 0 ? (progress - nextUpdate) / nextUpdate * 2f : 1f;
        var progressColor = suspended
            ? Color.gray
            : (progress < nextUpdate ? Color.white : Color.Lerp(Color.white, Color.red, overdue));

        return new(
            IntervalDisplayState.Progress,
            nextUpdate < 12 && progress < 12,
            nextUpdate,
            progress,
            progressColor
        );
    }

    internal static bool CanForceUpdate(bool isSuspended, bool shouldDoNow) =>
        !isSuspended && !shouldDoNow;
}
