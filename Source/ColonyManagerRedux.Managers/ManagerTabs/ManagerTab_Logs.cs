// ManagerTab_Logs.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed partial class ManagerTab_Logs(Manager manager)
    : ManagerTab<ManagerJob, ManagerSettings_Logs>(manager)
{
    protected override bool AllowJobDeselect => true;
    protected override bool DoMainContentWhenNothingSelected => true;
    protected override bool ShouldHaveNewJobButton => false;

    private ManagerLog? selectedLog;

    private readonly ScrollViewStatus _logListScrollViewStatus = new();

    private readonly List<LookTargets[]> cachedLookTargets = [];

    private void RecacheLookTargets()
    {
        cachedLookTargets.Clear();
        if (selectedLog != null)
        {
            cachedLookTargets.AddRange(
                selectedLog.Details.Select(
                    (d) => d.Targets.Select(t => new LookTargets(t.ToTargetInfo(Manager))).ToArray()
                )
            );
        }
    }

    protected override void PostSelect() => selectedLog = null;

    /// <summary>
    /// The logs to list, newest first: only those matching <paramref name="forSelectedJob"/>
    /// when one is given, and without the ones that did no work unless
    /// <paramref name="showNoWork"/>.
    /// </summary>
    internal static IEnumerable<T> VisibleLogs<T>(
        IEnumerable<T> logsOldestFirst,
        Func<T, bool>? forSelectedJob,
        bool showNoWork,
        Func<T, bool> workDone
    )
    {
        var logs = logsOldestFirst;
        if (forSelectedJob != null)
        {
            logs = logs.Where(forSelectedJob);
        }
        return logs.Reverse().Where(l => showNoWork || workDone(l));
    }

    /// <returns>
    /// The dialog that confirms purging the history of every job on this map, or null if the
    /// map has no jobs.
    /// </returns>
    internal Dialog_Confirm? RequestPurgeAllHistory() =>
        Manager.JobTracker.HasNoJobs
            ? null
            : new Dialog_Confirm(LanguageData.History.PurgeAll.Confirm, PurgeAllHistory);

    private void PurgeAllHistory()
    {
        Manager.PurgeHistory();
        Messages.Message(
            LanguageData.History.PurgeAll.Done,
            MessageTypeDefOf.TaskCompletion,
            historical: false
        );
    }

    private void DrawPurgeAllHistoryButton(Rect rect)
    {
        var hasJobs = !Manager.JobTracker.HasNoJobs;
        if (
            IlyvionWidgets.DisableableButtonText(
                rect,
                LanguageData.History.PurgeAll.Self,
                enabled: hasJobs
            )
        )
        {
            var dialog = RequestPurgeAllHistory();
            if (dialog != null)
            {
                Find.WindowStack.Add(dialog);
            }
        }
        TooltipHandler.TipRegion(
            rect,
            hasJobs ? LanguageData.History.PurgeAll.Tip : LanguageData.History.PurgeAll.NoJobs.Tip
        );
    }

    protected override void DoMainContent(Rect rect)
    {
        var buttonRect = new Rect(rect.x, rect.yMax - ListEntryHeight, rect.width, ListEntryHeight);
        rect.height -= ListEntryHeight + Margin;
        DrawPurgeAllHistoryButton(buttonRect);

        Widgets.DrawMenuSection(rect);

        using var scrollView = GUIScope.ScrollView(rect, _logListScrollViewStatus);
        using var _g = GUIScope.WidgetGroup(scrollView.ViewRect);

        var cur = Vector2.zero;
        var i = 0;

        var selectedJob = Selected;
        foreach (
            var log in VisibleLogs(
                Manager.Logs(),
                selectedJob == null ? null : l => l.IsForJob(selectedJob),
                ManagerSettings.ShowLogsWithNoWorkDone,
                l => l.WorkDone
            )
        )
        {
            var isSelectedLog = selectedLog == log;

            var row = new Rect(0f, cur.y, scrollView.ViewRect.width, 56f);
            if (!scrollView.CanCull(row.height, cur.y))
            {
                DrawLogEntry(log, ref cur, scrollView.ViewRect.width, isSelectedLog);
                row.height = cur.y - row.y; // 56 px

                Widgets.DrawHighlightIfMouseover(row);
                if (isSelectedLog)
                {
                    Widgets.DrawHighlightSelected(row);
                }

                if (i++ % 2 == 1)
                {
                    Widgets.DrawAltRect(row);
                }

                if (Widgets.ButtonInvisible(row))
                {
                    if (!isSelectedLog)
                    {
                        selectedLog = log;
                        RecacheLookTargets();
                    }
                    else
                    {
                        selectedLog = null;
                    }
                }
            }
            else
            {
                cur.y += row.height;
            }

            var curDetail = new Vector2(LargeIconSize, row.yMax);
            var j = 0;
            if (isSelectedLog)
            {
                foreach (var details in log.Details)
                {
                    var detailRow = new Rect(
                        curDetail.x,
                        curDetail.y,
                        scrollView.ViewRect.width - LargeIconSize,
                        0f
                    );
                    DrawLogDetailsEntry(
                        details,
                        ref curDetail,
                        scrollView.ViewRect.width - LargeIconSize
                    );
                    detailRow.height = curDetail.y - detailRow.y;

                    if (j % 2 == 1)
                    {
                        Widgets.DrawAltRect(detailRow);
                    }

                    if (details.Targets.Count > 0)
                    {
                        Widgets.DrawHighlightIfMouseover(detailRow);
                        if (Mouse.IsOver(detailRow))
                        {
                            foreach (var target in cachedLookTargets[j])
                            {
                                target.Highlight();
                            }
                        }
                        if (Widgets.ButtonInvisible(detailRow))
                        {
                            CameraJumper.TryJumpAndSelect(
                                details.Targets[details.NextTargetIndex].ToGlobalTargetInfo(Manager)
                            );
                            if (Event.current.button == 0)
                            {
                                Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
                            }
                        }
                    }

                    j++;
                }
                cur.y = curDetail.y;

                Widgets.DrawLineHorizontal(row.x, row.yMax, row.width, Color.gray);
                using (GUIScope.Color(Color.gray))
                {
                    Widgets.DrawLineVertical(LargeIconSize, row.yMax, cur.y - row.yMax);
                }
                Widgets.DrawLineHorizontal(
                    LargeIconSize,
                    cur.y,
                    row.width - LargeIconSize,
                    Color.gray
                );
            }
        }
        if (i == 0)
        {
            IlyvionWidgets.Label(
                rect,
                LanguageData.Logs.NoLogs,
                TextAnchor.MiddleCenter,
                color: Color.gray
            );
        }

        scrollView.Height = cur.y;
    }

    private static void DrawLogEntry(
        ManagerLog log,
        ref Vector2 position,
        float width,
        bool isSelectedLog
    )
    {
        // set up rects
        var iconRect = new Rect(Margin, Margin, LargeIconSize, LargeIconSize);

        var labelWidth = width - LargeIconSize - (3 * Margin);
        var headerLabel = log.JobLabelCap;
        if (!headerLabel.Fits(labelWidth, out var labelSize))
        {
            headerLabel = headerLabel.Truncate(labelWidth);
        }
        if (!log.WorkDone)
        {
            headerLabel = $"<color=#7f7f7f>{headerLabel}</color>";
        }
        var headerLabelRect = new Rect(iconRect.xMax + Margin, iconRect.y, labelWidth, labelSize.y);

        var dateLabel = $"<color=#7f7f7f>{log.LogDate}</color>";
        var dateLabelRect = new Rect(
            iconRect.xMax + Margin,
            headerLabelRect.yMax,
            labelWidth,
            Text.LineHeight
        );

        var rowHeight = Mathf.Max(dateLabelRect.yMax, iconRect.yMax) + Margin;
        var rowRect = new Rect(position.x, position.y, width, rowHeight);

        using var _g = GUIScope.WidgetGroup(rowRect);

        IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
        {
            Widgets.DrawRectFast(iconRect, ColorLibrary.HotPink.ToTransparent(.5f));
            Widgets.DrawRectFast(headerLabelRect, Color.blue.ToTransparent(.2f));
            Widgets.DrawRectFast(dateLabelRect, Color.green.ToTransparent(.2f));
        });

        if (log.HasJob)
        {
            var tab = log.Tab!;
            if (tab.Enabled)
            {
                if (Widgets.ButtonImage(iconRect, tab.Def.icon))
                {
                    log.GoToJobTab();
                }
                TooltipHandler.TipRegion(iconRect, LanguageData.Common.GoToJob(log.JobLabel));
            }
            else
            {
                using var color = GUIScope.Color(Color.gray);
                GUI.DrawTexture(iconRect, tab.Def.icon);
                TooltipHandler.TipRegion(
                    iconRect,
                    DisabledTabTooltip.Text(tab.Label, tab.DisabledReason)
                );
            }
        }
        else
        {
            using var color = GUIScope.Color(Color.gray);
            GUI.DrawTexture(iconRect, log.Icon);
            TooltipHandler.TipRegion(iconRect, LanguageData.Logs.JobDoesNotExist);
        }

        // draw label
        IlyvionWidgets.Label(headerLabelRect, headerLabel, null, TextAnchor.UpperLeft);
        TooltipHandler.TipRegion(
            headerLabelRect,
            LanguageData.Logs.ClickToExpandCollapse(
                (
                    isSelectedLog ? LanguageData.Keys.Logs.Collapse : LanguageData.Keys.Logs.Expand
                ).Translate()
            )
        );

        IlyvionWidgets.Label(dateLabelRect, dateLabel, null, TextAnchor.UpperLeft);
        TooltipHandler.TipRegion(
            dateLabelRect,
            LanguageData.Logs.ClickToExpandCollapse(
                (
                    isSelectedLog ? LanguageData.Keys.Logs.Collapse : LanguageData.Keys.Logs.Expand
                ).Translate()
            )
        );

        position.y += rowRect.height;
    }

    private static void DrawLogDetailsEntry(LogDetails details, ref Vector2 position, float width)
    {
        var labelWidth = width - (2 * Margin);
        var labelHeight = Text.CalcHeight(details.Text, labelWidth);
        var labelRect = new Rect(Margin + position.x, Margin + position.y, labelWidth, labelHeight);

        Widgets.Label(labelRect, details.Text);

        position.y += labelHeight + (2 * Margin);
    }

    public override void DrawLocalListEntry(
        ManagerJob job,
        ref Vector2 position,
        float width,
        DrawLocalListEntryParameters? parameters
    )
    {
        // set up rects
        var iconRect = new Rect(Margin, Margin, LargeIconSize, LargeIconSize);

        var labelWidth = width - LargeIconSize - (3 * Margin);
        var tab = job.Tab;
        var (label, labelSize) = tab.GetFullLabel(job, labelWidth, null);
        var labelRect = new Rect(iconRect.xMax + Margin, iconRect.y, labelWidth, labelSize.y);

        var rowHeight = labelRect.yMax + Margin;
        var rowRect = new Rect(position.x, position.y, width, rowHeight);

        using var _g = GUIScope.WidgetGroup(rowRect);

        IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
        {
            Widgets.DrawRectFast(iconRect, ColorLibrary.HotPink.ToTransparent(.5f));
            Widgets.DrawRectFast(labelRect, Color.blue.ToTransparent(.2f));
        });

        // draw label
        var selectToFilter = LanguageData.Logs.SelectToFilterLogsByJob;
        IlyvionWidgets.Label(labelRect, label, selectToFilter, TextAnchor.UpperLeft);

        if (tab.Enabled)
        {
            if (Widgets.ButtonImage(iconRect, tab.Def.icon))
            {
                MainTabWindow_Manager.GoTo(tab, job);
            }
        }
        else
        {
            using var color = GUIScope.Color(Color.gray);
            GUI.DrawTexture(iconRect, tab.Def.icon);
            TooltipHandler.TipRegion(
                iconRect,
                DisabledTabTooltip.Text(tab.Label, tab.DisabledReason)
            );
        }

        position.y += rowRect.height;
    }
}
