// AAAAManagerJobCompDefaultSettings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.AAAA.Core;

/// <summary>
/// Whether new jobs of a job type start with AAAA evacuation turned on, for each of its area
/// fields.
/// </summary>
[HotSwappable]
internal sealed class AAAAManagerJobCompDefaultSettings : ManagerJobCompDefaultSettings
{
    internal new CompProperties_AAAAManagerJob Props => (CompProperties_AAAAManagerJob)base.Props;

    // Keyed by each field's scribeLabelPrefix, which is unique within the comp.
    private Dictionary<string, bool> _useEvacuation = [];

    public override string Header => LanguageData.AAAA.Evacuation;

    public override void PostMake()
    {
        foreach (var field in Props.fields)
        {
            _useEvacuation[field.scribeLabelPrefix] = field.defaultValue;
        }
    }

    internal bool UseEvacuationFor(AAAAManagerJobCompFieldProperties field) =>
        _useEvacuation.TryGetValue(field.scribeLabelPrefix, out var useEvacuation)
            ? useEvacuation
            : field.defaultValue;

    internal void SetUseEvacuationFor(AAAAManagerJobCompFieldProperties field, bool value) =>
        _useEvacuation[field.scribeLabelPrefix] = value;

    private void SetAll(bool value)
    {
        foreach (var field in Props.fields)
        {
            SetUseEvacuationFor(field, value);
        }
    }

    public override void ExposeData()
    {
        Scribe_Collections.Look(
            ref _useEvacuation,
            "useEvacuation",
            LookMode.Value,
            LookMode.Value
        );

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            _useEvacuation ??= [];
        }
    }

    public override float DoSettingsContents(Vector2 position, float width)
    {
        var start = position;

        if (Props.fields.Count > 1)
        {
            Utilities.DrawToggle(
                new Rect(position.x, position.y, width, Constants.ListEntryHeight),
                LanguageData.AAAA.UseEvacuation.AllAreas.Self,
                LanguageData.AAAA.DefaultUseEvacuation.AllAreas.Tip,
                Props.fields.All(UseEvacuationFor),
                !Props.fields.Any(UseEvacuationFor),
                () => SetAll(true),
                () => SetAll(false)
            );
            position.y += Constants.ListEntryHeight;
        }

        foreach (var field in Props.fields)
        {
            var useEvacuation = UseEvacuationFor(field);
            Utilities.DrawToggle(
                ref position,
                width,
                field.toggleLabelKey.Translate(),
                LanguageData.AAAA.DefaultUseEvacuation.Tip,
                ref useEvacuation
            );
            SetUseEvacuationFor(field, useEvacuation);
        }

        return position.y - start.y;
    }
}
