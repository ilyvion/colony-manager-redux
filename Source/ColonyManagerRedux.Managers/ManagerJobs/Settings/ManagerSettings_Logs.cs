// ManagerSettings_Logs.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerSettings_Logs : ManagerSettings
{
    public int KeepLogCount = 100;
    public bool ShowLogsWithNoWorkDone = true;

    public override void DoTabContents(Rect rect)
    {
        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);

        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Logs.Settings",
            out var position,
            out var width
        );
        Widgets_Section.Section(ref position, width, DrawLogSettings);
        Widgets_Section.EndSectionColumn("Logs.Settings", position);
    }

    public float DrawLogSettings(Vector2 cur, float width)
    {
        var start = cur;

        Utilities.DrawToggle(
            ref cur,
            width,
            LanguageData.Logs.ManagerSettings.ShowLogsWithNoWorkDone.Self,
            LanguageData.Logs.ManagerSettings.ShowLogsWithNoWorkDone.Tip(
                LanguageData.Logs.NoWorkDone
            ),
            ref ShowLogsWithNoWorkDone
        );

        Settings.DrawIntSliderConfig(
            KeepLogCount,
            v => KeepLogCount = v,
            DefaultMaxUpperThreshold,
            ref cur,
            width,
            SliderHeight,
            LanguageData.Logs.ManagerSettings.KeepLogCount.Self(KeepLogCount),
            LanguageData.Logs.ManagerSettings.KeepLogCount.Tip
        );

        return cur.y - start.y;
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref KeepLogCount, "keepLogCount", 100);

        Scribe_Values.Look(ref ShowLogsWithNoWorkDone, "showLogsWithNoWorkDone", true);
    }
}
