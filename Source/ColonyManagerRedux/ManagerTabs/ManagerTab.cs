// ManagerTab.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux;

/// <summary>
/// Represents a manager tab for a specific job and settings type.
/// </summary>
/// <typeparam name="TJob">The type of manager job.</typeparam>
/// <typeparam name="TSettings">The type of manager settings.</typeparam>
/// <param name="manager">The manager instance.</param>
public abstract class ManagerTab<TJob, TSettings>(Manager manager) : ManagerTab<TJob>(manager)
    where TJob : ManagerJob
    where TSettings : ManagerSettings
{
    /// <summary>
    /// Gets the manager settings for this tab.
    /// </summary>
    public TSettings ManagerSettings =>
        ColonyManagerReduxMod.Settings.ManagerSettingsFor<TSettings>(Def)
        ?? throw new InvalidOperationException(
            $"Type {GetType().Name} claims to have a "
                + $"manager settings type of {typeof(TSettings).Name}, but no such type has been "
                + "registered. Did you remember to add your settings type to your ManagerDef with a "
                + " managerSettingsClass value?"
        );
}

/// <summary>
/// Represents a manager tab for a specific job type.
/// </summary>
/// <typeparam name="T">The type of manager job.</typeparam>
/// <param name="manager">The manager instance.</param>
public abstract class ManagerTab<T>(Manager manager) : ManagerTab(manager)
    where T : ManagerJob
{
    /// <inheritdoc/>
    protected override IEnumerable<ManagerJob> ManagerJobs => Manager.JobTracker.JobsOfType<T>();

    /// <summary>
    /// Gets the currently selected job of type <typeparamref name="T"/> in this manager tab, or null if none is selected.
    /// </summary>
    public T? SelectedJob => (T?)Selected;

    internal const string ManageTipKey = LanguageData.Keys.Common.Manage.Tip;
    internal const string DeleteTipKey = LanguageData.Keys.Common.Delete.Tip;
    internal const string DeleteConfirmKey = LanguageData.Keys.Common.Delete.Confirm;
    internal const string CopyTipKey = LanguageData.Keys.Common.Copy.Tip;

    /// <summary>
    /// Gets a value indicating whether the Copy button is shown next to the Delete button of a
    /// managed job.
    /// </summary>
    protected virtual bool AllowJobCopy => true;

    /// <summary>
    /// Draws the Manage button when the selected job is not managed yet, or the Delete button when
    /// it is. Delete asks for confirmation first, unless Shift is held. Next to Delete, to its
    /// left, it draws the Copy button, unless <see cref="AllowJobCopy"/> is false.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw the button.</param>
    protected void DrawManageDeleteButton(Rect rect)
    {
        var job = SelectedJob!;
        if (!job.IsManaged)
        {
            if (Widgets.ButtonText(rect, LanguageData.Common.Manage.Self))
            {
                ManageJob(job);
            }
            TooltipHandler.TipRegionByKey(rect, ManageTipKey);
            UIHighlighter.HighlightOpportunity(rect, ManagerHighlightTags.ManageButton);
            ManagerLessons.Notify_ManageButtonShown();
        }
        else
        {
            if (CanCopyJob(job))
            {
                var copyRect = new Rect(rect) { x = rect.x - ButtonSize.x };
                if (Widgets.ButtonText(copyRect, LanguageData.Common.Copy.Self))
                {
                    _ = CopyJob(job);
                }
                TooltipHandler.TipRegionByKey(copyRect, CopyTipKey);
            }

            if (
                Widgets.ButtonText(rect, LanguageData.Common.Delete.Self)
                && RequestDeleteJob(job, skipConfirmation: Event.current.shift) is { } dialog
            )
            {
                Find.WindowStack.Add(dialog);
            }
            TooltipHandler.TipRegionByKey(rect, DeleteTipKey);
        }
    }

    internal bool CanCopyJob(T job) => AllowJobCopy && job.IsManaged;

    /// <summary>
    /// Selects a new, unmanaged job with <paramref name="job"/>'s settings. Logs the error and
    /// tells the player when the job can't be copied.
    /// </summary>
    /// <returns>The copy, or null if the job could not be copied.</returns>
    internal T? CopyJob(T job)
    {
        T copy;
        try
        {
            copy = ManagerJobCopy.Copy(job);
        }
        catch (Exception ex)
        {
            ColonyManagerReduxMod.Instance.LogException($"Failed to copy {job}", ex);
            Messages.Message(
                LanguageData.Common.Copy.Failed,
                MessageTypeDefOf.RejectInput,
                historical: false
            );
            return null;
        }

        Selected = copy;
        Refresh();
        return copy;
    }

    internal void ManageJob(T job)
    {
        job.IsManaged = true;
        Manager.JobTracker.Add(job);
        PostManageJob(job);
        Refresh();
        ManagerLessons.Notify_JobManaged(job);
    }

    /// <returns>
    /// The confirmation dialog to show, or null if the job was deleted right away.
    /// </returns>
    internal Dialog_Confirm? RequestDeleteJob(T job, bool skipConfirmation)
    {
        if (skipConfirmation)
        {
            DeleteJob(job);
            return null;
        }

        return new Dialog_Confirm(DeleteConfirmKey.Translate(Def.label), () => DeleteJob(job));
    }

    internal void DeleteJob(T job)
    {
        Manager.JobTracker.Delete(job);
        if (Selected == job)
        {
            PostDeleteSelectedJob();
        }
        Refresh();
    }

    /// <summary>
    /// Called by <see cref="DrawManageDeleteButton"/> after <paramref name="job"/> has been added
    /// to the manager's jobs, before the tab is refreshed.
    /// </summary>
    /// <param name="job">The job that is now managed.</param>
    protected virtual void PostManageJob(T job) { }

    /// <summary>
    /// Called by <see cref="DrawManageDeleteButton"/> after the selected job has been deleted,
    /// before the tab is refreshed. Selects a new, unmanaged job by default.
    /// </summary>
    protected virtual void PostDeleteSelectedJob() => Selected = MakeNewJob();

    internal override (bool top, bool bottom) GetJobOrderBounds(
        ManagerJob job,
        JobTracker jobTracker
    )
    {
        var (lowest, highest) = jobTracker.GetBoundsForJobsOfType<T>();
        var top = job.Priority == lowest;
        var bottom = job.Priority == highest;
        return (top, bottom);
    }

    internal override void TopPriority(JobTracker jobTracker, ManagerJob job) =>
        jobTracker.TopPriority((T)job);

    internal override void IncreasePriority(JobTracker jobTracker, ManagerJob job) =>
        jobTracker.IncreasePriority((T)job);

    internal override void DecreasePriority(JobTracker jobTracker, ManagerJob job) =>
        jobTracker.DecreasePriority((T)job);

    internal override void BottomPriority(JobTracker jobTracker, ManagerJob job) =>
        jobTracker.BottomPriority((T)job);

    /// <summary>
    /// Draws a section for the selected job, including pre-render and post-render hooks for job components.
    /// </summary>
    /// <param name="sectionColumn">The section column identifier.</param>
    /// <param name="section">The section identifier.</param>
    /// <param name="position">The position vector, passed by reference and updated after drawing.</param>
    /// <param name="width">The width of the section.</param>
    /// <param name="drawerFunc">A function to draw the section content for the job.</param>
    /// <param name="header">An optional header for the section.</param>
    protected void DrawSection(
        string sectionColumn,
        string section,
        ref Vector2 position,
        float width,
        Func<T, Vector2, float, float> drawerFunc,
        string header = ""
    ) => DrawSection(sectionColumn, section, ref position, width, drawerFunc, header, 0);

    /// <summary>
    /// Draws a section for the selected job, including pre-render and post-render hooks for job components.
    /// </summary>
    /// <param name="sectionColumn">The section column identifier.</param>
    /// <param name="section">The section identifier.</param>
    /// <param name="position">The position vector, passed by reference and updated after drawing.</param>
    /// <param name="width">The width of the section.</param>
    /// <param name="drawerFunc">A function to draw the section content for the job.</param>
    /// <param name="header">An optional header for the section.</param>
    /// <param name="id">A unique identifier for the section, used for stable UI state.</param>
    protected void DrawSection(
        string sectionColumn,
        string section,
        ref Vector2 position,
        float width,
        Func<T, Vector2, float, float> drawerFunc,
        string header,
        int id = 0
    )
    {
        ArgumentNullException.ThrowIfNull(drawerFunc);
        if (id == 0 && Utilities.IsLikelyAnonymous(drawerFunc))
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"DrawSection drawerFunc seems to be an anonymous function; not providing a manual value for id "
                    + "may lead to unexpected behavior as these don't have a stable hash value. "
                    + $"Auto-generated id for {drawerFunc.Method.Name} is {Utilities.GetDelegateId(drawerFunc)}"
            );
        }
        id = id != 0 ? id : Utilities.GetDelegateId(drawerFunc);

        var localPosition = position;
        SelectedJob!.ForAllCompsOfType<ManagerJobComp>(c =>
            c.PreRenderSection(sectionColumn, section, ref localPosition, width)
        );
        Widgets_Section.Section(
            SelectedJob,
            ref localPosition,
            width,
            (job, pos, width) =>
            {
                var start = pos;
                SelectedJob!.ForAllCompsOfType<ManagerJobComp>(c =>
                    pos.y += c.RenderSectionPrefix(sectionColumn, section, job, pos, width)
                );

                pos.y += drawerFunc(job, pos, width);

                SelectedJob!.ForAllCompsOfType<ManagerJobComp>(c =>
                    pos.y += c.RenderSectionPostfix(sectionColumn, section, job, pos, width)
                );

                return pos.y - start.y;
            },
            header,
            id
        );
        SelectedJob.ForAllCompsOfType<ManagerJobComp>(c =>
            c.PostRenderSection(sectionColumn, section, ref localPosition, width)
        );
        UIHighlighter.HighlightOpportunity(
            new Rect(position.x, position.y, width, localPosition.y - position.y - Margin),
            ManagerHighlightTags.Section(section)
        );
        position = localPosition;
    }
}

#pragma warning disable CS8618 // Set by ManagerDefMaker.MakeManagerTab
/// <summary>
/// Base class for all manager tabs in the Colony Manager Redux mod.
/// </summary>
/// <param name="manager">The manager instance associated with this tab.</param>
public abstract class ManagerTab(Manager manager)
#pragma warning restore CS8618
{
    internal const string CopyExceptionKey = LanguageData.Keys.Job.CopyExceptionToClipboard;
    internal const string ExceptionCopiedKey = LanguageData.Keys.Job.ExceptionCopiedToClipboard;

    /// <summary>
    /// The default width of the left row in the manager tab UI.
    /// </summary>
    public const float DefaultLeftRowSize = 300f;

    /// <summary>
    /// The size of the stamp icon in the manager tab UI.
    /// </summary>
    public const float StampSize = SmallIconSize;

    /// <summary>
    /// The width of the last update rectangle in the manager tab UI.
    /// </summary>
    public const float LastUpdateRectWidth = 50f;

    /// <summary>
    /// The width of the progress rectangle in the manager tab UI.
    /// </summary>
    public const float ProgressRectWidth = 60f;

    /// <summary>
    /// The width of the status rectangle in the manager tab UI.
    /// </summary>
    public const float StatusRectWidth =
        StampSize + LastUpdateRectWidth + ProgressRectWidth + (2 * Margin);

#pragma warning disable CS8618 // Set externally
    /// <summary>
    /// Gets the manager definition associated with this tab.
    /// </summary>
    public ManagerDef Def { get; internal set; }
#pragma warning restore CS8618

    /// <summary>
    /// Gets a value indicating whether this manager tab should be shown, based on whether it is disabled in the settings.
    /// </summary>
    public bool Show => !ColonyManagerReduxMod.Settings.DisabledManagers.Contains(Def);

    /// <summary>
    /// Gets the manager instance associated with this tab.
    /// </summary>
    public Manager Manager { get; private set; } = manager;

    /// <summary>
    /// Gets the reason why this manager tab is disabled, if any.
    /// </summary>
    public virtual string DisabledReason => "";

    /// <summary>
    /// Gets a value indicating whether this manager tab is enabled.
    /// </summary>
    public virtual bool Enabled => true;

    /// <summary>
    /// Gets a value indicating whether a new job should be created and selected when the manager tab is made.
    /// </summary>
    protected virtual bool CreateNewSelectedJobOnMake => true;

    /// <summary>
    /// Gets the label for this manager tab, with the first letter capitalized.
    /// </summary>
    public virtual string Label => Def.label.CapitalizeFirst();

    /// <summary>
    /// Gets or sets the currently selected manager job in this tab.
    /// </summary>
    public ManagerJob? Selected
    {
        get;
        set
        {
            PreSelect();
            field = value;
            PostSelect();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the currently selected job can be deselected in this manager tab.
    /// </summary>
    protected virtual bool AllowJobDeselect => false;

    /// <summary>
    /// Gets a value indicating whether the main content should be drawn when no job is selected.
    /// </summary>
    protected virtual bool DoMainContentWhenNothingSelected => false;

    internal void RenderTab(Rect rect) => DoTabContents(rect);

    /// <summary>
    /// Gets a value indicating whether the "New Job" button should be shown in the manager tab UI.
    /// </summary>
    protected virtual bool ShouldHaveNewJobButton => true;
    private readonly ScrollViewStatus _exceptionScrollViewStatus = new();

    /// <summary>
    /// Draws the contents of the manager tab, including the job list and main content area.
    /// </summary>
    /// <param name="canvas">The rectangle area in which to draw the tab contents.</param>
    protected virtual void DoTabContents(Rect canvas)
    {
        // set up rects
        var leftRow = new Rect(0f, 0f, DefaultLeftRowSize, canvas.height);
        var contentCanvas = new Rect(
            leftRow.xMax + Margin,
            0f,
            canvas.width - leftRow.width - Margin,
            canvas.height
        );

        if (ShouldHaveNewJobButton)
        {
            leftRow.yMin += ButtonSize.y + Margin;
            var newJobButtonRect = new Rect(leftRow) { y = 0f, height = ButtonSize.y };
            DrawNewJobButton(newJobButtonRect);
            UIHighlighter.HighlightOpportunity(newJobButtonRect, ManagerHighlightTags.NewJobButton);
        }

        // draw overview row
        DoJobList(leftRow);
        UIHighlighter.HighlightOpportunity(leftRow, ManagerHighlightTags.JobList);

        // draw job interface if something is selected.
        if (Selected != null)
        {
            if (Selected.CausedException != null)
            {
                const float ExceptionBoxHeight = 110f;

                var exceptionText = Selected.CausedExceptionText!;
                var exceptionRect = new Rect(
                    contentCanvas.x,
                    contentCanvas.y,
                    contentCanvas.width,
                    ExceptionBoxHeight + (2 * Margin)
                );

                Widgets.DrawMenuSection(exceptionRect);
                Widgets.DrawBox(exceptionRect, lineTexture: Resources.Error);

                using (
                    var scrollView = GUIScope.ScrollView(exceptionRect, _exceptionScrollViewStatus)
                )
                {
                    var textHeight = Text.CalcHeight(
                        exceptionText,
                        scrollView.ViewRect.width - (2 * Margin)
                    );

                    var textRect = exceptionRect.AtZero();
                    textRect.width = scrollView.ViewRect.width;
                    textRect.height = Mathf.Max(textHeight + (4 * Margin), exceptionRect.height);
                    scrollView.Height = textRect.height;

                    IlyvionWidgets.Label(
                        textRect.TrimLeft(Margin).TrimRight(Margin),
                        exceptionText,
                        TextAnchor.MiddleLeft,
                        color: ColorLibrary.LogError
                    );
                    contentCanvas.yMin += ExceptionBoxHeight + (3 * Margin);
                }

                using var _t = GUIScope.Font(GameFont.Tiny);
                const float ButtonWidth = 130f;
                Rect buttonRect = new(
                    contentCanvas.xMax - ButtonWidth - Margin,
                    Margin,
                    ButtonWidth,
                    Text.LineHeight
                );
                if (Widgets.ButtonText(buttonRect, CopyExceptionKey.Translate()))
                {
                    GUIUtility.systemCopyBuffer = exceptionText;
                    Messages.Message(
                        ExceptionCopiedKey.Translate(),
                        MessageTypeDefOf.NeutralEvent,
                        historical: false
                    );
                }
            }
            using var _g = GUIScope.WidgetGroup(contentCanvas);
            DoMainContent(contentCanvas.AtZero());
        }
        else if (DoMainContentWhenNothingSelected)
        {
            using var _g = GUIScope.WidgetGroup(contentCanvas);
            DoMainContent(contentCanvas.AtZero());
        }
    }

    /// <summary>
    /// Gets the collection of manager jobs associated with this tab.
    /// </summary>
    protected virtual IEnumerable<ManagerJob> ManagerJobs =>
        Manager.JobTracker.JobsOfType<ManagerJob>();

    /// <summary>
    /// Draws the main content area of the manager tab.
    /// </summary>
    /// <param name="rect">The rectangle area in which to draw the main content.</param>
    protected virtual void DoMainContent(Rect rect) { }

#pragma warning disable CA1062 // Validate arguments of public methods

    /// <summary>
    /// Draws a local list entry for a manager job in the job list UI.
    /// </summary>
    /// <param name="job">The manager job to draw.</param>
    /// <param name="position">The position vector, passed by reference and updated after drawing.</param>
    /// <param name="width">The width of the entry.</param>
    /// <param name="parameters">Optional parameters for drawing the entry.</param>
    public virtual void DrawLocalListEntry(
        ManagerJob job,
        ref Vector2 position,
        float width,
        DrawLocalListEntryParameters? parameters = null
    )
    {
        parameters ??= new();

        var tab = job.Tab;

        var labelWidth =
            width - (4 * Margin) - StampSize - LargeListEntryHeight - LastUpdateRectWidth;

        // create label string
        var subLabel = tab.GetSubLabel(job);
        var (label, labelSize) = tab.GetFullLabel(job, labelWidth, subLabel);

        Rect labelRect = new(Margin, Margin, labelWidth, labelSize.y);

        Rect statusRect = new(
            0,
            labelRect.yMax + Margin,
            width - (parameters.ShowOrdering ? LargeListEntryHeight : Margin),
            parameters.StatusHeight
        );

        Rect rowRect = new(
            position.x,
            position.y,
            width,
            Mathf.Max(labelRect.yMax, statusRect.yMax) + Margin
        );

        Rect lastUpdateRect = new(
            labelRect.xMax + Margin,
            labelRect.y,
            LastUpdateRectWidth,
            labelRect.height
        );

        Rect stampRegionRect = new(
            lastUpdateRect.xMax + Margin,
            labelRect.y,
            StampSize,
            labelRect.height
        );

        Rect progressRect = new(Margin, statusRect.y, statusRect.width - Margin, statusRect.height);

        Rect orderRect = new(
            stampRegionRect.xMax + Margin,
            stampRegionRect.y,
            LargeListEntryHeight,
            progressRect.yMax - Margin
        );

        // do the drawing
        GUI.BeginGroup(rowRect);

        IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
        {
            Widgets.DrawRectFast(labelRect, Color.blue.ToTransparent(.2f));
            Widgets.DrawRectFast(statusRect, Color.yellow.ToTransparent(.2f));
            Widgets.DrawRectFast(lastUpdateRect, ColorLibrary.Orange.ToTransparent(.2f));
            Widgets.DrawRectFast(stampRegionRect, Color.red.ToTransparent(.2f));
            Widgets.DrawRectFast(progressRect, Color.green.ToTransparent(.2f));
            Widgets.DrawRectFast(orderRect, ColorLibrary.Aqua.ToTransparent(.5f));
        });

        // draw label
        IlyvionWidgets.Label(labelRect, label, subLabel, TextAnchor.UpperLeft);

        // if we're not doing export, render stamp
        var stampRect = new Rect(0, 0, StampSize, StampSize).CenteredIn(stampRegionRect);
        if (Utilities.DrawStampButton(stampRect, job))
        {
            job.IsSuspended = !job.IsSuspended;
        }

        if (job.IsSuspended)
        {
            if (job.CausedException != null)
            {
                TooltipHandler.TipRegion(
                    stampRect,
                    new TipSignal(
                        job.IsSuspendedDueToExceptionTooltip
                            + "\n\n"
                            + LanguageData.Job.ClickToChangeJob(LanguageData.Job.Unsuspend)
                    )
                    {
                        // We do this so the exception is shown after
                        priority = TooltipPriority.Pawn,
                    }
                );
            }
            else
            {
                TooltipHandler.TipRegion(
                    stampRect,
                    job.IsSuspendedTooltip
                        + "\n\n"
                        + LanguageData.Job.ClickToChangeJob(LanguageData.Job.Unsuspend)
                );
            }
        }
        else if (job.IsCompleted)
        {
            TooltipHandler.TipRegion(
                stampRect,
                job.IsCompletedTooltip
                    + "\n\n"
                    + LanguageData.Job.ClickToChangeJob(LanguageData.Job.Suspend)
            );
        }
        else
        {
            TooltipHandler.TipRegion(
                stampRect,
                LanguageData.Job.ClickToChangeJob(LanguageData.Job.Suspend)
            );
        }

        if (parameters.ShowProgressbar && job.Trigger != null)
        {
            job.Trigger.DrawHorizontalProgressBars(
                progressRect,
                !job.IsSuspended && !job.IsCompleted
            );
        }

        UpdateInterval.Draw(lastUpdateRect, job, false, job.IsSuspended);

        if (parameters.ShowOrdering && DrawOrderButtons(orderRect, job, Manager.JobTracker))
        {
            Refresh();
        }

        GUI.EndGroup();
        position.y += rowRect.height;
    }

    /// <summary>
    /// Gets the full label and its size for a manager job, optionally including a sublabel.
    /// </summary>
    /// <param name="job">The manager job for which to get the label.</param>
    /// <param name="labelWidth">The maximum width for the label.</param>
    /// <param name="subLabel">An optional sublabel to include below the main label.</param>
    /// <param name="drawSubLabel">Whether to include the sublabel in the returned label.</param>
    /// <returns>A tuple containing the label string and its calculated size.</returns>
    public virtual (string label, Vector2 labelSize) GetFullLabel(
        ManagerJob job,
        float labelWidth,
        string? subLabel = null,
        bool drawSubLabel = true
    )
    {
        if (drawSubLabel)
        {
            subLabel ??= GetSubLabel(job);
            if (!subLabel.Fits(labelWidth, out var _))
            {
                subLabel = TruncateCached(subLabel, labelWidth);
            }
        }
        var mainLabel = GetMainLabel(job);
        if (!mainLabel.Fits(labelWidth, out var _))
        {
            mainLabel = TruncateCached(mainLabel, labelWidth);
        }
        var label = mainLabel + (drawSubLabel ? "\n" + subLabel : "");
        return (label, Text.CalcSize(label));
    }

    // Truncate() trims one character at a time re-measuring text width on every step, which is
    // very expensive for long, untruncated strings (e.g. job sub-labels listing hundreds of
    // targets). Cache results per (text, width) pair so repeated draws of the same job/window
    // size don't repeat that work every frame.
    private const int MaxCachedTruncateStrings = 200;
    private const int MaxCachedTruncateWidths = 32;
    private readonly Dictionary<float, Dictionary<string, string>> _truncateCache = [];

    /// <summary>
    /// Truncates <paramref name="text"/> to fit <paramref name="width"/>, caching the result.
    /// </summary>
    /// <param name="text">The text to truncate.</param>
    /// <param name="width">The maximum width of the text.</param>
    /// <returns>The truncated text.</returns>
    protected string TruncateCached(string text, float width)
    {
        if (!_truncateCache.TryGetValue(width, out var cache))
        {
            if (_truncateCache.Count >= MaxCachedTruncateWidths)
            {
                _truncateCache.Clear();
            }
            _truncateCache[width] = cache = [];
        }
        else if (cache.Count >= MaxCachedTruncateStrings)
        {
            cache.Clear();
        }
        return text.Truncate(width, cache);
    }

    /// <summary>
    /// Gets the main label for the specified manager job.
    /// </summary>
    /// <param name="job">The manager job for which to get the main label.</param>
    /// <returns>The main label string.</returns>
    public virtual string GetMainLabel(ManagerJob job) => Label;

    /// <summary>
    /// Gets the sublabel for the specified manager job, typically a comma-separated list of targets or a default string if none exist.
    /// </summary>
    /// <param name="job">The manager job for which to get the sublabel.</param>
    /// <returns>A string representing the sublabel for the job.</returns>
    public virtual string GetSubLabel(ManagerJob job) => job.TargetsLabel;

    /// <summary>
    /// Gets the job's label on one line, for a list or a log: the first line of its main label,
    /// followed by its sub label in parentheses if that has only one line.
    /// </summary>
    internal string GetOneLineLabel(ManagerJob job)
    {
        var mainLabel = GetMainLabel(job).Split('\n')[0];
        return GetSubLabel(job).Split('\n') is [var subLabel]
            ? $"{mainLabel} ({subLabel})"
            : mainLabel;
    }

    /// <summary>
    /// Draws the overview details for the specified manager job in the given rectangle.
    /// </summary>
    /// <param name="job">The manager job for which to draw the overview details.</param>
    /// <param name="rect">The rectangle area in which to draw the overview details.</param>
    /// <returns>True if the overview details were drawn; otherwise, false.</returns>
    public virtual bool DrawOverviewDetails(ManagerJob job, Rect rect)
    {
        if (job.CompOfType<CompManagerJobHistory>() is not CompManagerJobHistory historyComp)
        {
            return false;
        }

        historyComp.History.DrawPlot(rect);
        if (job.IsSuspended)
        {
            Widgets.DrawRectFast(rect, Color.white.ToTransparent(.2f));
            var bgRect = new Rect(rect);
            bgRect.yMin += (rect.height / 2) - 50f;
            bgRect.yMax -= (rect.height / 2) - 50f;
            bgRect = bgRect.ContractedBy(10f);
            Widgets.DrawRectFast(bgRect, Color.black.ToTransparent(.8f));
            IlyvionWidgets.Label(
                new(rect) { height = rect.height - 15f },
                LanguageData.History.JobSuspended,
                TextAnchor.MiddleCenter,
                GameFont.Medium
            );
            IlyvionWidgets.Label(
                new(rect) { y = rect.y + 20, height = rect.height - 15f },
                "(" + LanguageData.Job.ClickToChangeJob(LanguageData.Job.Unsuspend) + ")",
                TextAnchor.MiddleCenter,
                GameFont.Small
            );

            if (Widgets.ButtonInvisible(rect, false))
            {
                job.IsSuspended = false;
            }
        }

        return true;
    }
#pragma warning restore CA1062 // Validate arguments of public methods

    internal void PostMakeInt()
    {
        if (CreateNewSelectedJobOnMake)
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                // Postpone creation until after LoadingVars, since it's too early in the scribing
                // process for things like defs to be ready yet.
                LongEventHandler.ExecuteWhenFinished(() =>
                {
                    Selected = MakeNewJob();
                });
            }
            else
            {
                Selected = MakeNewJob();
            }
        }
        PostMake();
    }

    /// <summary>
    /// Called after the manager tab is created; can be overridden to perform additional initialization.
    /// </summary>
    public virtual void PostMake() { }

    /// <summary>
    /// Creates a new manager job for this tab using the specified arguments.
    /// </summary>
    /// <param name="args">Arguments to pass to the job constructor.</param>
    /// <returns>A new instance of <see cref="ManagerJob"/> or null if creation fails.</returns>
    public ManagerJob? MakeNewJob(params object[] args) =>
        ManagerDefMaker.MakeManagerJob(Def, Manager, args);

    /// <summary>
    /// Called before the manager tab is closed.
    /// </summary>
    public virtual void PreClose() { }

    /// <summary>
    /// Called after the manager tab is closed.
    /// </summary>
    public virtual void PostClose() { }

    /// <summary>
    /// Called before the manager tab is opened.
    /// </summary>
    public virtual void PreOpen() { }

    /// <summary>
    /// Called after the manager tab is opened.
    /// </summary>
    public virtual void PostOpen() { }

    /// <summary>
    /// Called every tick to update the manager tab.
    /// </summary>
    public virtual void Tick() { }

    /// <summary>
    /// Called before a new job is selected in this manager tab.
    /// </summary>
    protected virtual void PreSelect() { }

    /// <summary>
    /// Called after a new job is selected in this manager tab.
    /// </summary>
    protected virtual void PostSelect() { }

    /// <summary>
    /// Whether a shortcut row that toggles <paramref name="matchCount"/> of
    /// <paramref name="optionCount"/> options is worth showing. Rows that toggle nothing, or
    /// (unless <paramref name="isAllRow"/>) everything, add nothing over the All row and are
    /// never shown.
    /// </summary>
    internal static bool IsShortcutRowVisible(
        int matchCount,
        int optionCount,
        bool isAllRow = false
    ) => matchCount > 0 && (isAllRow || matchCount < optionCount);

    /// <summary>
    /// How a click on a shortcut row combines the row's options with the current selection.
    /// </summary>
    internal enum ShortcutClickMode
    {
        /// <summary>Turns the row's options all on, or all off if they already were all on.</summary>
        Toggle,

        /// <summary>Turns the row's options on and leaves everything else as is.</summary>
        Add,

        /// <summary>Turns the row's options off and leaves everything else as is.</summary>
        Remove,

        /// <summary>Turns the row's options on and every other option off.</summary>
        Restrict,
    }

    /// <summary>
    /// Maps held modifier keys to a click mode. Ctrl takes precedence over Alt, which takes
    /// precedence over Shift.
    /// </summary>
    internal static ShortcutClickMode ShortcutClickModeFromModifiers(
        bool control,
        bool alt,
        bool shift
    ) =>
        control ? ShortcutClickMode.Restrict
        : alt ? ShortcutClickMode.Remove
        : shift ? ShortcutClickMode.Add
        : ShortcutClickMode.Toggle;

    /// <summary>
    /// Applies a shortcut row click. <paramref name="plainTurnsOn"/> is whether a
    /// <see cref="ShortcutClickMode.Toggle"/> click turns the row's options on (as opposed to off).
    /// </summary>
    internal static void ApplyShortcutClick<T>(
        List<T> matching,
        List<T> allOptions,
        Action<T, bool> setAllowed,
        ShortcutClickMode mode,
        bool plainTurnsOn
    )
    {
        switch (mode)
        {
            case ShortcutClickMode.Toggle:
                matching.ForEach(o => setAllowed(o, plainTurnsOn));
                break;
            case ShortcutClickMode.Add:
                matching.ForEach(o => setAllowed(o, true));
                break;
            case ShortcutClickMode.Remove:
                matching.ForEach(o => setAllowed(o, false));
                break;
            case ShortcutClickMode.Restrict:
                var keep = new HashSet<T>(matching);
                allOptions.ForEach(o => setAllowed(o, keep.Contains(o)));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }
    }

    private static class ShortcutScratch<T>
    {
        internal static readonly List<T> Matching = [];
    }

    /// <summary>
    /// Draws an All row followed by one row per <paramref name="categories"/> entry that
    /// toggles at least one option.
    /// </summary>
    /// <returns>The height used.</returns>
    protected static float DrawShortcutRows<T>(
        Vector2 pos,
        float width,
        List<T> options,
        HashSet<T> selected,
        Action<T, bool> setAllowed,
        IEnumerable<ShortcutCategory<T>> categories,
        bool includeAllRow = true
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(categories);

        var y = pos.y;
        if (includeAllRow)
        {
            DrawShortcutRow(
                ref y,
                pos.x,
                width,
                options,
                options,
                selected,
                setAllowed,
                LanguageData.Shortcuts.All.Self,
                LanguageData.Shortcuts.All.Tip,
                isAllRow: true
            );
        }

        var matching = ShortcutScratch<T>.Matching;
        try
        {
            foreach (var category in categories)
            {
                matching.Clear();
                foreach (var option in options)
                {
                    if (category.Predicate(option))
                    {
                        matching.Add(option);
                    }
                }

                DrawShortcutRow(
                    ref y,
                    pos.x,
                    width,
                    matching,
                    options,
                    selected,
                    setAllowed,
                    category.LabelKey.Translate(),
                    category.TipKey.Translate()
                );
            }
        }
        finally
        {
            matching.Clear();
        }

        return y - pos.y;
    }

    /// <summary>
    /// Draws a single shortcut row at <paramref name="y"/> and advances <paramref name="y"/>
    /// past it, unless the row is redundant (see <see cref="IsShortcutRowVisible"/>), in which
    /// case nothing is drawn and <paramref name="y"/> is unchanged.
    /// </summary>
    /// <param name="y">The top of the row; advanced by the row height if drawn.</param>
    /// <param name="x">The left edge of the row.</param>
    /// <param name="width">The width of the row.</param>
    /// <param name="matching">The options this row toggles.</param>
    /// <param name="allOptions">All options in the list the row belongs to.</param>
    /// <param name="selected">The set of currently selected options.</param>
    /// <param name="setAllowed">The action called to set whether an option is allowed (selected).</param>
    /// <param name="label">The row label, already resolved to displayable text.</param>
    /// <param name="tooltip">The row tooltip, already resolved to displayable text.</param>
    /// <param name="isAllRow">Whether this is the All row, which is shown even when it matches every option.</param>
    protected static void DrawShortcutRow<T>(
        ref float y,
        float x,
        float width,
        List<T> matching,
        List<T> allOptions,
        HashSet<T> selected,
        Action<T, bool> setAllowed,
        TaggedString label,
        TaggedString tooltip,
        bool isAllRow = false
    )
    {
        ArgumentNullException.ThrowIfNull(matching);
        ArgumentNullException.ThrowIfNull(allOptions);
        ArgumentNullException.ThrowIfNull(selected);

        if (!IsShortcutRowVisible(matching.Count, allOptions.Count, isAllRow))
        {
            return;
        }

        var (allSelected, noneSelected) = Utilities.ToggleState(matching, selected);

        void OnClick(bool plainTurnsOn)
        {
            ApplyShortcutClick(
                matching,
                allOptions,
                setAllowed,
                ShortcutClickModeFromModifiers(
                    Event.current.control,
                    Event.current.alt,
                    Event.current.shift
                ),
                plainTurnsOn
            );
        }

        Utilities.DrawToggle(
            new Rect(x, y, width, ListEntryHeight),
            label.Italic(),
            tooltip + "\n\n" + LanguageData.Shortcuts.Modifiers.Tip,
            allSelected,
            noneSelected,
            () => OnClick(true),
            () => OnClick(false)
        );
        y += ListEntryHeight;
    }

    private readonly ScrollViewStatus _jobListScrollViewStatus = new();

    // Row heights are variable (depend on each job's comps), so a row's height can only be
    // measured by actually drawing it. Cache the last measured height per job so that, on
    // later frames, off-screen rows can be culled without drawing them; rows we haven't
    // measured yet are never culled, so their real height gets established on first draw.
    private readonly Dictionary<int, float> _jobRowHeights = [];

    private readonly QuickSearchWidget _jobSearch = new();

    /// <summary>The filter of the search box <see cref="DoJobList"/> draws above the job list.</summary>
    internal QuickSearchFilter JobSearchFilter => _jobSearch.filter;

    /// <summary>Whether <paramref name="job"/> is in this tab's job list.</summary>
    internal bool ListsJob(ManagerJob job) => ManagerJobs.Contains(job);

    /// <summary>
    /// Returns the jobs whose main label or sub-label matches <paramref name="filter"/>, or all
    /// of them when the filter is inactive.
    /// </summary>
    internal static IEnumerable<ManagerJob> FilterJobsBySearch(
        IEnumerable<ManagerJob> jobs,
        QuickSearchFilter filter
    ) =>
        filter.Active
            ? jobs.Where(job =>
                filter.Matches(job.Tab.GetMainLabel(job))
                || filter.Matches(job.Tab.GetSubLabel(job))
            )
            : jobs;

    /// <summary>
    /// Draws the job list UI for the manager tab, with a search field above it.
    /// </summary>
    /// <param name="rect">The rectangle area in which to draw the job list.</param>
    protected virtual void DoJobList(Rect rect)
    {
        var searchRect = new Rect(rect.x, rect.y, rect.width, QuickSearchWidget.WidgetHeight);
        _jobSearch.OnGUI(searchRect);
        rect.yMin = searchRect.yMax + Margin;

        Widgets.DrawMenuSection(rect);

        using var scrollView = GUIScope.ScrollView(rect, _jobListScrollViewStatus);
        using var _g = GUIScope.WidgetGroup(scrollView.ViewRect);

        var cur = Vector2.zero;
        var i = 0;

        foreach (var job in FilterJobsBySearch(ManagerJobs, _jobSearch.filter))
        {
            var row = CullingScrollList.DrawRow(
                scrollView,
                ref cur,
                _jobRowHeights,
                job.LoadID,
                job,
                (j, ref c, w) => DrawLocalListEntry(j, ref c, w, null)
            );

            if (row is { } drawnRow)
            {
                Widgets.DrawHighlightIfMouseover(drawnRow);
                if (Selected == job)
                {
                    Widgets.DrawHighlightSelected(drawnRow);
                }

                if (i % 2 == 1)
                {
                    Widgets.DrawAltRect(drawnRow);
                }

                if (job.CausedExceptionTooltip is { } errorTooltip)
                {
                    Widgets.DrawBox(drawnRow, 2, Resources.Error);

                    TooltipHandler.TipRegion(drawnRow, new TipSignal(errorTooltip));
                }

                if (Widgets.ButtonInvisible(drawnRow))
                {
                    if (Selected != job)
                    {
                        Selected = job;
                    }
                    else if (AllowJobDeselect)
                    {
                        Selected = null;
                    }
                }
            }

            i++;
        }

        _jobSearch.noResultsMatched = _jobSearch.filter.Active && i == 0;
        scrollView.Height = cur.y;
    }

    /// <summary>
    /// Draws the "New Job" button in the manager tab UI.
    /// </summary>
    /// <param name="rect">The rectangle area in which to draw the button.</param>
    protected virtual void DrawNewJobButton(Rect rect)
    {
        if (Widgets.ButtonText(rect, LanguageData.Job.New.Resolve()))
        {
            Selected = MakeNewJob();
        }
    }

    /// <summary>
    /// Called to refresh the manager tab UI or data.
    /// </summary>
    protected virtual void Refresh() { }

    internal virtual (bool top, bool bottom) GetJobOrderBounds(
        ManagerJob job,
        JobTracker jobTracker
    )
    {
        var top = job.Priority == 0;
        var bottom = job.Priority == jobTracker.MaxPriority;

        return (top, bottom);
    }

    internal virtual void TopPriority(JobTracker jobTracker, ManagerJob job) =>
        jobTracker.TopPriority(job);

    internal virtual void IncreasePriority(JobTracker jobTracker, ManagerJob job) =>
        jobTracker.IncreasePriority(job);

    internal virtual void DecreasePriority(JobTracker jobTracker, ManagerJob job) =>
        jobTracker.DecreasePriority(job);

    internal virtual void BottomPriority(JobTracker jobTracker, ManagerJob job) =>
        jobTracker.BottomPriority(job);

    /// <summary>
    ///     Draw a square group of ordering buttons for a job in rect.
    /// </summary>
    public bool DrawOrderButtons(Rect rect, ManagerJob job, JobTracker jobTracker)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(jobTracker);

        float width = 22;
        float height = 22;

        Rect upRect = new(rect.xMin, rect.yMin, width, height),
            downRect = new(rect.xMin, rect.yMax - height, width, height),
            topRect = new(rect.xMax - width, rect.yMin, width, height),
            bottomRect = new(rect.xMax - width, rect.yMax - height, width, height);

        var reOrdered = false;

        var (top, bottom) = GetJobOrderBounds(job, jobTracker);

        IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
        {
            Widgets.DrawRectFast(upRect, ColorLibrary.Indigo.ToTransparent(.5f));
            Widgets.DrawRectFast(downRect, ColorLibrary.Indigo.ToTransparent(.5f));
            Widgets.DrawRectFast(topRect, ColorLibrary.Indigo.ToTransparent(.5f));
            Widgets.DrawRectFast(bottomRect, ColorLibrary.Indigo.ToTransparent(.5f));
            IlyvionWidgets.Label(
                rect,
                job.Priority.ToString(CultureInfo.InvariantCulture),
                TextAnchor.MiddleCenter
            );
        });

        reOrdered |= Utilities.DrawReorderButton(
            topRect,
            Resources.ArrowTop,
            LanguageData.Job.TopPriority,
            top,
            () => TopPriority(jobTracker, job)
        );
        reOrdered |= Utilities.DrawReorderButton(
            upRect,
            Resources.ArrowUp,
            LanguageData.Job.IncreasePriority,
            top,
            () => IncreasePriority(jobTracker, job)
        );
        reOrdered |= Utilities.DrawReorderButton(
            downRect,
            Resources.ArrowDown,
            LanguageData.Job.DecreasePriority,
            bottom,
            () => DecreasePriority(jobTracker, job)
        );
        reOrdered |= Utilities.DrawReorderButton(
            bottomRect,
            Resources.ArrowBottom,
            LanguageData.Job.BottomPriority,
            bottom,
            () => BottomPriority(jobTracker, job)
        );
        // A job that is both first and last has no arrows to highlight.
        if (!top || !bottom)
        {
            UIHighlighter.HighlightOpportunity(rect, ManagerHighlightTags.JobOrder);
        }

        if (reOrdered)
        {
            ManagerLessons.Notify_JobsReordered();
        }
        return reOrdered;
    }

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
    protected internal virtual void Notify_PawnsChanged()
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member
    { }
}

/// <summary>
/// Parameters for drawing a local list entry in the manager tab UI.
/// </summary>
public class DrawLocalListEntryParameters
{
    /// <summary>
    /// Gets or sets a value indicating whether ordering controls should be shown in the local list entry.
    /// </summary>
    public bool ShowOrdering { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the progress bar should be shown in the local list entry.
    /// </summary>
    public bool ShowProgressbar { get; set; } = true;

    /// <summary>
    /// Gets or sets the height of the status area in the local list entry.
    /// </summary>
    public float StatusHeight { get; set; } = SmallIconSize;
}
