// ManagerSettings_Trading.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerSettings_Trading : ManagerSettings
{
    internal const int DefaultRefusedCommsRetryHours = 1;
    internal const int MinRefusedCommsRetryHours = 1;
    internal const int MaxRefusedCommsRetryHours = 24;

    /// <summary>
    /// How many in-game hours an orbital trader that refused to open comms is passed over before
    /// it is called again.
    /// </summary>
    public int RefusedCommsRetryHours = DefaultRefusedCommsRetryHours;

    public override void DoTabContents(Rect rect)
    {
        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);

        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Trading.ManagerSettings",
            out var position,
            out var width
        );
        Widgets_Section.Section(ref position, width, DrawRefusedCommsRetryHours);
        Widgets_Section.EndSectionColumn("Trading.ManagerSettings", position);
    }

    public float DrawRefusedCommsRetryHours(Vector2 pos, float width)
    {
        var start = pos;

        var labelRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        IlyvionWidgets.Label(
            labelRect,
            "ColonyManagerRedux.Trading.RefusedCommsRetry".Translate(
                (RefusedCommsRetryHours * GenDate.TicksPerHour).ToStringTicksToPeriod()
            ),
            "ColonyManagerRedux.Trading.RefusedCommsRetry.Tip".Translate(),
            TextAnchor.MiddleLeft
        );
        pos.y += ListEntryHeight;

        var sliderRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        RefusedCommsRetryHours = Mathf.RoundToInt(
            Widgets.HorizontalSlider(
                sliderRect,
                RefusedCommsRetryHours,
                MinRefusedCommsRetryHours,
                MaxRefusedCommsRetryHours,
                roundTo: 1f
            )
        );
        pos.y += ListEntryHeight;

        return pos.y - start.y;
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(
            ref RefusedCommsRetryHours,
            "refusedCommsRetryHours",
            DefaultRefusedCommsRetryHours
        );
    }
}
