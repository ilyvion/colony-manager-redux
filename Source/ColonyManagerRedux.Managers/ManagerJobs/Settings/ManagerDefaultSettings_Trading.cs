// ManagerDefaultSettings_Trading.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerDefaultSettings_Trading : ManagerDefaultSettings
{
    public TradeMode DefaultMode = TradeMode.PreTrade;
    public int DefaultReserveSilver;
    public bool DefaultExcludeImpairedPawns = true;
    public bool DefaultSendAutoTradeLetter;

    public override void DoTabContents(Rect rect)
    {
        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);

        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Trading.Settings",
            out var position,
            out var width
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawMode,
            "ColonyManagerRedux.Trading.Mode".Translate()
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawReserveSilver,
            "ColonyManagerRedux.Trading.ReserveSilver.Heading".Translate()
        );
        Widgets_Section.Section(ref position, width, DrawExcludeImpairedPawns);
        Widgets_Section.Section(ref position, width, DrawSendAutoTradeLetter);
        Widgets_Section.EndSectionColumn("Trading.Settings", position);
    }

    public float DrawMode(Vector2 pos, float width)
    {
        var start = pos;

        var modes = (TradeMode[])Enum.GetValues(typeof(TradeMode));
        var cellWidth = width / modes.Length;
        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var mode in modes)
        {
            Utilities.DrawToggle(
                cellRect,
                $"ColonyManagerRedux.Trading.Mode.{mode}".Translate(),
                $"ColonyManagerRedux.Trading.Mode.{mode}.Tip".Translate(),
                DefaultMode == mode,
                () => DefaultMode = mode,
                () => { },
                wrap: false
            );
            cellRect.x += cellWidth;
        }

        pos.y += ListEntryHeight;
        return pos.y - start.y;
    }

    private string _reserveSilverInput = "";

    public float DrawReserveSilver(Vector2 pos, float width)
    {
        var start = pos;

        const float FieldWidth = 80f;
        var labelRect = new Rect(pos.x, pos.y, width - FieldWidth - Margin, ListEntryHeight);
        var fieldRect = new Rect(labelRect.xMax + Margin, pos.y, FieldWidth, ListEntryHeight);

        IlyvionWidgets.Label(
            labelRect,
            "ColonyManagerRedux.Trading.ReserveSilver".Translate(DefaultReserveSilver),
            "ColonyManagerRedux.Trading.ReserveSilver.Tip".Translate(),
            TextAnchor.MiddleLeft
        );

        if (GUI.GetNameOfFocusedControl() != "ManagerDefaultSettings_Trading_ReserveSilver")
        {
            _reserveSilverInput = DefaultReserveSilver.ToString(CultureInfo.InvariantCulture);
        }
        var oldColor = GUI.color;
        if (int.TryParse(_reserveSilverInput, out var parsed) && parsed >= 0)
        {
            DefaultReserveSilver = parsed;
        }
        else
        {
            GUI.color = new Color(1f, 0f, 0f);
        }
        _reserveSilverInput = Widgets_TextField.TextField(
            fieldRect,
            _reserveSilverInput,
            "ManagerDefaultSettings_Trading_ReserveSilver"
        );
        GUI.color = oldColor;

        pos.y += ListEntryHeight;
        return pos.y - start.y;
    }

    public float DrawExcludeImpairedPawns(Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Trading.ExcludeImpairedPawns".Translate(),
            "ColonyManagerRedux.Trading.ExcludeImpairedPawns.Tip".Translate(),
            ref DefaultExcludeImpairedPawns
        );

        return ListEntryHeight;
    }

    public float DrawSendAutoTradeLetter(Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Trading.SendAutoTradeLetter".Translate(),
            "ColonyManagerRedux.Trading.SendAutoTradeLetter.Tip".Translate(),
            ref DefaultSendAutoTradeLetter
        );

        return ListEntryHeight;
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref DefaultMode, "defaultMode", TradeMode.PreTrade);
        Scribe_Values.Look(ref DefaultReserveSilver, "defaultReserveSilver");
        Scribe_Values.Look(ref DefaultExcludeImpairedPawns, "defaultExcludeImpairedPawns", true);
        Scribe_Values.Look(ref DefaultSendAutoTradeLetter, "defaultSendAutoTradeLetter");
    }
}
