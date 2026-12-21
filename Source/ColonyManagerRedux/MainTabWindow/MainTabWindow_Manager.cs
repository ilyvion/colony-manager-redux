// MainTabWindow_Manager.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux;

/// <summary>
/// Main tab window for the Colony Manager, handling tab navigation and rendering.
/// </summary>
[HotSwappable]
public sealed class MainTabWindow_Manager : MainTabWindow
{
    [AllowNull]
    private Manager Manager
    {
        get
        {
            field ??= Manager.For(Find.CurrentMap);
            return field;
        }
        set;
    }

    /// <summary>
    /// Gets or sets the currently selected manager tab.
    /// </summary>
    public static ManagerTab CurrentTab
    {
        get => field ??= DefaultTab;
        set;
    }

    // The tab the learning helper was last told about; null until the opened window has drawn one.
    private ManagerTab? _shownTab;

    [AllowNull]
    private List<ManagerTab> ManagerTabsLeft
    {
        get
        {
            field ??= [.. Manager.Tabs.Where(tab => tab.Def.iconArea == IconArea.Left && tab.Show)];
            return field;
        }
        set;
    }

    [AllowNull]
    private List<ManagerTab> ManagerTabsMiddle
    {
        get
        {
            field ??=
            [
                .. Manager.Tabs.Where(tab => tab.Def.iconArea == IconArea.Middle && tab.Show),
            ];
            return field;
        }
        set;
    }

    [AllowNull]
    private List<ManagerTab> ManagerTabsRight
    {
        get
        {
            field ??=
            [
                .. Manager.Tabs.Where(tab => tab.Def.iconArea == IconArea.Right && tab.Show),
            ];
            return field;
        }
        set;
    }

    /// <summary>
    /// Gets the default manager tab for the current map: the first tab that is shown and enabled,
    /// or the first tab if there is no such tab.
    /// </summary>
    public static ManagerTab DefaultTab
    {
        get
        {
            var tabs = Manager.For(Find.CurrentMap).Tabs;
            return FirstAvailableTab(tabs) ?? tabs[0];
        }
    }

    /// <summary>
    /// Whether <paramref name="tab"/> can be opened: it is shown and enabled.
    /// </summary>
    internal static bool IsAvailable(ManagerTab tab) => tab.Show && tab.Enabled;

    private static ManagerTab? FirstAvailableTab(IEnumerable<ManagerTab> tabs) =>
        tabs.FirstOrDefault(IsAvailable);

    /// <summary>
    /// Navigates to the specified manager tab, optionally selecting a job.
    /// </summary>
    /// <param name="tab">The tab to navigate to.</param>
    /// <param name="job">The job to select, if any.</param>
    public static void GoTo(ManagerTab tab, ManagerJob? job = null)
    {
        ArgumentNullException.ThrowIfNull(tab);
        // call pre/post open/close methods
        var old = CurrentTab;
        old.PreClose();
        tab.PreOpen();
        CurrentTab = tab;
        old.PostClose();
        tab.PostOpen();

        // if desired, set selected.
        if (job != null)
        {
            tab.Selected = job;
        }
    }

    /// <inheritdoc/>
    public override void DoWindowContents(Rect inRect)
    {
        // zooming in seems to cause Text.Font to start at Tiny, make sure it's set to Small for our panels.
        Text.Font = GameFont.Small;

        // three areas of icons for tabs, left middle and right.
        var leftIcons = new Rect(
            0f,
            0f,
            (ManagerTabsLeft.Count * LargeIconSize)
                + (Mathf.Max(0, ManagerTabsLeft.Count - 1) * Margin),
            LargeIconSize
        );
        var rightIcons = new Rect(
            0f,
            0f,
            (ManagerTabsRight.Count * LargeIconSize)
                + (Mathf.Max(0, ManagerTabsRight.Count - 1) * Margin),
            LargeIconSize
        );

        var widthRemaining = inRect.width - leftIcons.width - rightIcons.width - (2 * Margin);

        var middleIcons = new Rect(
            0f,
            0f,
            Margin + (ManagerTabsMiddle.Count * (LargeIconSize + Margin)),
            LargeIconSize
        );

        var middleMargin = Margin;
        if (middleIcons.width > widthRemaining)
        {
            middleMargin -= (middleIcons.width - widthRemaining) / (ManagerTabsMiddle.Count + 1);
            middleIcons.width -= middleIcons.width - widthRemaining;
            middleIcons.width = Mathf.Max(
                middleIcons.width,
                ManagerTabsMiddle.Count * LargeIconSize
            );
        }

        var outerMargin = Margin;
        if (middleMargin < 0)
        {
            outerMargin -= -middleMargin;
            middleMargin = 0;
        }

        // finetune rects
        var middleCanvas = new Rect(inRect);
        middleCanvas.xMin += leftIcons.width;
        middleCanvas.xMax -= rightIcons.width;
        middleIcons = middleIcons.CenteredOnXIn(middleCanvas);
        rightIcons.x += inRect.width - rightIcons.width;

        IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
        {
            Widgets.DrawRectFast(leftIcons, Color.red.ToTransparent(.5f));
            Widgets.DrawRectFast(middleIcons, Color.green.ToTransparent(.5f));
            Widgets.DrawRectFast(rightIcons, Color.blue.ToTransparent(.5f));
            Widgets.DrawLineHorizontal(middleCanvas.x, LargeIconSize + 8f, middleCanvas.width);
        });

        // left icons (overview and logs from our end)
        DrawTabIcons(leftIcons, ManagerTabsLeft, 0f, outerMargin);
        UIHighlighter.HighlightOpportunity(leftIcons, ManagerHighlightTags.LeftTabs);

        // right icons (import/export from our end)
        DrawTabIcons(rightIcons, ManagerTabsRight, 0f, outerMargin);
        UIHighlighter.HighlightOpportunity(rightIcons, ManagerHighlightTags.RightTabs);

        // middle icons (the bulk of icons)
        DrawTabIcons(middleIcons, ManagerTabsMiddle, middleMargin, middleMargin);
        UIHighlighter.HighlightOpportunity(middleIcons, ManagerHighlightTags.MiddleTabs);

        // delegate actual content to the specific manager tab.
        var contentCanvas = new Rect(
            0f,
            LargeIconSize + Margin,
            inRect.width,
            inRect.height - LargeIconSize - Margin
        );
        if (!IsAvailable(CurrentTab) && FirstAvailableTab(Manager.Tabs) is { } availableTab)
        {
            GoTo(availableTab);
        }

        GUI.BeginGroup(contentCanvas);
        if (IsAvailable(CurrentTab))
        {
            NotifyTabShown(CurrentTab);
            CurrentTab.RenderTab(contentCanvas.AtZero());
        }
        else
        {
            using var _a = GUIScope.TextAnchor(TextAnchor.MiddleCenter);
            using var _c = GUIScope.Color(Color.grey);
            Widgets.Label(contentCanvas.AtZero(), LanguageData.Common.NoTabsAvailable);
        }
        GUI.EndGroup();

        // for some stupid reason, we sometimes get left a bad anchor
        Text.Anchor = TextAnchor.UpperLeft;
    }

    /// <summary>
    /// Lets the learning helper know when <paramref name="tab"/> wasn't the tab shown so far.
    /// </summary>
    internal void NotifyTabShown(ManagerTab tab)
    {
        if (tab == _shownTab)
        {
            return;
        }

        ManagerLessons.Notify_TabShown(tab, switched: _shownTab != null);
        _shownTab = tab;
    }

    private static void DrawTabIcons(Rect rect, List<ManagerTab> tabs, float startX, float margin)
    {
        GUI.BeginGroup(rect);
        var x = startX;
        foreach (var tab in tabs)
        {
            var iconRect = new Rect(x, 0f, LargeIconSize, LargeIconSize);
            DrawTabIcon(iconRect, tab);
            if (tab != CurrentTab)
            {
                UIHighlighter.HighlightOpportunity(
                    iconRect,
                    ManagerHighlightTags.TabNotCurrent(tab.Def)
                );
            }
            x += LargeIconSize + margin;
        }

        GUI.EndGroup();
    }

    /// <summary>
    /// Draws the icon for a manager tab, handling selection and tooltips.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw.</param>
    /// <param name="tab">The manager tab to draw.</param>
    public static void DrawTabIcon(Rect rect, ManagerTab tab)
    {
        ArgumentNullException.ThrowIfNull(tab);

        if (tab.Enabled)
        {
            if (tab == CurrentTab)
            {
                GUI.color = GenUI.MouseoverColor;
                _ = Widgets.ButtonImage(rect, tab.Def.icon, GenUI.MouseoverColor);
                GUI.color = Color.white;
            }
            else if (Widgets.ButtonImage(rect, tab.Def.icon))
            {
                GoTo(tab);
            }

            TooltipHandler.TipRegion(rect, tab.Label);
        }
        else
        {
            GUI.color = Color.grey;
            GUI.DrawTexture(rect, tab.Def.icon);
            GUI.color = Color.white;
            TooltipHandler.TipRegion(
                rect,
                tab.Label + " " + LanguageData.Common.TabDisabledBecause(tab.DisabledReason)
            );
        }
    }

    /// <inheritdoc/>
    public override void PostClose()
    {
        base.PostClose();
        CurrentTab.PostClose();
    }

    /// <inheritdoc/>
    public override void PostOpen()
    {
        base.PostOpen();
        CurrentTab.PostOpen();
        ManagerLessons.Notify_WindowOpened();
    }

    /// <inheritdoc/>
    public override void PreClose()
    {
        base.PreClose();
        CurrentTab.PreClose();
    }

    /// <inheritdoc/>
    public override void PreOpen()
    {
        base.PreOpen();

        // Reset these caches so we're not holding on to outdated values
        Manager = null;
        ManagerTabsLeft = null;
        ManagerTabsMiddle = null;
        ManagerTabsRight = null;
        _shownTab = null;

        // make sure the currently open tab is for this map and can be opened
        if (CurrentTab.Manager.map != Find.CurrentMap || !IsAvailable(CurrentTab))
        {
            CurrentTab = DefaultTab;
        }

        CurrentTab.PreOpen();
    }
}
