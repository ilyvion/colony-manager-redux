// AvailableAndJobListTabs.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;
using TabRecord = ilyvion.Laboratory.UI.TabRecord;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// The Available/Current tab strip a manager tab draws in place of its plain job list: Available
/// lists what a new job can be made for, Current lists the tab's jobs.
/// </summary>
internal sealed class AvailableAndJobListTabs
{
    private const float TabStripHeight = 31f;

    private Tab? _currentTab;
    private readonly List<TabRecord> _tabs;

    /// <param name="drawAvailable">Draws the Available tab's contents.</param>
    /// <param name="drawJobList">Draws the tab's job list in the Current tab.</param>
    public AvailableAndJobListTabs(Action<Rect> drawAvailable, Action<Rect> drawJobList)
    {
        _tabs =
        [
            new TabRecord(new AvailableTab(drawAvailable), () => ref _currentTab!),
            new TabRecord(new JobListTab(drawJobList), () => ref _currentTab!),
        ];
    }

    /// <summary>The Current tab, which shows the job list.</summary>
    internal Tab CurrentJobListTab => _tabs[1].Tab;

    /// <summary>Shows the Available tab.</summary>
    internal void ShowAvailable() => _currentTab = _tabs[0].Tab;

    /// <summary>Shows the Current tab, with the job list.</summary>
    internal void ShowJobList() => _currentTab = CurrentJobListTab;

    /// <summary>Draws the tab strip at the top of <paramref name="rect"/> and the shown tab below it.</summary>
    internal void Draw(Rect rect)
    {
        rect.yMin += TabStripHeight;

        _currentTab ??= _tabs[0].Tab;

        using (GUIScope.WidgetGroup(rect))
        {
            _currentTab.DoTabContents(rect.AtZero());
        }

        _ = TabDrawer.DrawTabs(rect, _tabs);
    }

    private sealed class AvailableTab(Action<Rect> drawAvailable) : Tab
    {
        public override string Title => LanguageData.Thresholds.Available;

        public override void DoTabContents(Rect inRect) => drawAvailable(inRect);
    }

    private sealed class JobListTab(Action<Rect> drawJobList) : Tab
    {
        public override string Title => LanguageData.Thresholds.Current;

        public override void DoTabContents(Rect inRect)
        {
            inRect.yMin += Margin;
            drawJobList(inRect);
        }
    }
}
