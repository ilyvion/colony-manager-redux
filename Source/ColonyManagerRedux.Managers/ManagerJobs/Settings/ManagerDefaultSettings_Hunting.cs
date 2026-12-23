// ManagerDefaultSettings_Hunting.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerDefaultSettings_Hunting : ManagerDefaultSettings
{
    public bool DefaultSyncFilterAndAllowed = true;
    public ManagerJob_Hunting.HuntingTargetResource DefaultTargetResource = ManagerJob_Hunting
        .HuntingTargetResource
        .Meat;
    public bool DefaultAllowHumanLikeMeat;
    public bool DefaultAllowInsectMeat;
    public bool DefaultAllowTwistedMeat;
    public bool DefaultUnforbidCorpses = true;
    public bool DefaultUnforbidAllCorpses = true;
    public bool DefaultUnforbidHumanCorpses;
    public bool DefaultUseKillForMe;

    public override void DoTabContents(Rect rect)
    {
        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);

        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Hunting.Settings",
            out var position,
            out var width
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawTargetResource,
            LanguageData.Hunting.ManagerSettings.DefaultTargetResource
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawThresholdSettings,
            LanguageData.ManagerSettings.DefaultThresholdSettings
        );
        if (ManagerJob_Hunting.KillForMeAvailable)
        {
            Widgets_Section.Section(ref position, width, DrawUseKillForMe);
        }
        Widgets_Section.Section(ref position, width, DrawUnforbidCorpses);
        DoCompDefaultSettings(ref position, width);
        Widgets_Section.EndSectionColumn("Hunting.Settings", position);
    }

    public float DrawThresholdSettings(Vector2 pos, float width)
    {
        var start = pos;
        pos.y += DrawTargetOverride(pos, width);
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.SyncFilterAndAllowed,
            LanguageData.Hunting.SyncFilterAndAllowed.Tip,
            ref DefaultSyncFilterAndAllowed
        );
        pos.y += DrawAllowWeirdMeat(pos, width);

        return pos.y - start.y;
    }

    public float DrawTargetResource(Vector2 pos, float width)
    {
        var targetResource = Enum.GetValues<ManagerJob_Hunting.HuntingTargetResource>();

        var cellWidth = width / targetResource.Length;

        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var type in targetResource)
        {
            Utilities.DrawToggle(
                cellRect,
                LanguageData.Hunting.TargetResource.Of(type),
                LanguageData.Hunting.TargetResource.Tip(type),
                DefaultTargetResource == type,
                () => DefaultTargetResource = type,
                () => { },
                wrap: false
            );
            cellRect.x += cellWidth;
        }

        return ListEntryHeight;
    }

    public float DrawAllowWeirdMeat(Vector2 pos, float width)
    {
        var start = pos;
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Hunting.AllowHumanMeat.Self,
            LanguageData.Hunting.AllowHumanMeat.Tip,
            ref DefaultAllowHumanLikeMeat
        );
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Hunting.AllowInsectMeat.Self,
            LanguageData.Hunting.AllowInsectMeat.Tip,
            ref DefaultAllowInsectMeat
        );

        if (ModsConfig.AnomalyActive)
        {
            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.Hunting.AllowTwistedMeat.Self,
                LanguageData.Hunting.AllowTwistedMeat.Tip,
                ref DefaultAllowTwistedMeat
            );
        }

        return pos.y - start.y;
    }

    public float DrawUseKillForMe(Vector2 pos, float width)
    {
        var start = pos;
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Hunting.UseKillForMe.Self,
            LanguageData.Hunting.UseKillForMe.Tip,
            ref DefaultUseKillForMe
        );
        return pos.y - start.y;
    }

    public float DrawUnforbidCorpses(Vector2 pos, float width)
    {
        var start = pos;

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Hunting.UnforbidCorpses.Self,
            LanguageData.Hunting.UnforbidCorpses.Tip,
            ref DefaultUnforbidCorpses
        );
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Hunting.UnforbidAllCorpses.Self,
            LanguageData.Hunting.UnforbidAllCorpses.Tip,
            ref DefaultUnforbidAllCorpses
        );

        if (DefaultUnforbidAllCorpses)
        {
            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.Hunting.UnforbidHumanCorpses.Self,
                LanguageData.Hunting.UnforbidHumanCorpses.Tip,
                ref DefaultUnforbidHumanCorpses
            );
        }

        return pos.y - start.y;
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref DefaultSyncFilterAndAllowed, "defaultSyncFilterAndAllowed", true);
        Scribe_Values.Look(
            ref DefaultTargetResource,
            "defaultTargetResource",
            ManagerJob_Hunting.HuntingTargetResource.Meat
        );
        Scribe_Values.Look(ref DefaultAllowHumanLikeMeat, "defaultAllowHumanLikeMeat", false);
        Scribe_Values.Look(ref DefaultAllowInsectMeat, "defaultAllowInsectMeat", false);
        Scribe_Values.Look(ref DefaultAllowTwistedMeat, "defaultAllowTwistedMeat", false);
        Scribe_Values.Look(ref DefaultUnforbidCorpses, "defaultUnforbidCorpses", true);
        Scribe_Values.Look(ref DefaultUnforbidAllCorpses, "defaultUnforbidAllCorpses", true);
        Scribe_Values.Look(ref DefaultUnforbidHumanCorpses, "defaultUnforbidHumanCorpses", false);
        Scribe_Values.Look(ref DefaultUseKillForMe, "defaultUseKillForMe", false);
    }

    public override bool MigrateFrom(ManagerSettings legacy)
    {
        if (legacy is not ManagerSettings_Hunting old)
        {
            return false;
        }

        DefaultSyncFilterAndAllowed = old.DefaultSyncFilterAndAllowed;
        DefaultTargetResource = old.DefaultTargetResource;
        DefaultAllowHumanLikeMeat = old.DefaultAllowHumanLikeMeat;
        DefaultAllowInsectMeat = old.DefaultAllowInsectMeat;
        DefaultAllowTwistedMeat = old.DefaultAllowTwistedMeat;
        DefaultUnforbidCorpses = old.DefaultUnforbidCorpses;
        DefaultUnforbidAllCorpses = old.DefaultUnforbidAllCorpses;
        DefaultUnforbidHumanCorpses = old.DefaultUnforbidHumanCorpses;
        return true;
    }
}
