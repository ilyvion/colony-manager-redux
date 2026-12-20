// ManagerJob_Livestock_AnimalGeneticsDefaultSettings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ColonyManagerRedux.AnimalGenetics.Core;

/// <summary>
/// The Animal Genetics taming and culling overrides and gene bias weights new Livestock jobs
/// start with.
/// </summary>
[HotSwappable]
internal sealed class ManagerJob_Livestock_AnimalGeneticsDefaultSettings
    : ManagerJobCompDefaultSettings
{
    private bool _useForTaming;
    private bool _useForCulling;
    private Dictionary<StatDef, float> _values = [];

    internal bool UseForTaming
    {
        get => _useForTaming;
        set => _useForTaming = value;
    }

    internal bool UseForCulling
    {
        get => _useForCulling;
        set => _useForCulling = value;
    }

    internal Dictionary<StatDef, float> GeneWeights
    {
        get => _values;
        set => _values = value;
    }

    public override string Header => LanguageData.Livestock.AnimalGenetics.Use;

    public override void PostMake() =>
        _values = ManagerJob_Livestock_AnimalGenetics.InitialGeneWeights(
            ManagerJob_Livestock_AnimalGenetics.AffectedStats
        );

    public override void ExposeData()
    {
        Scribe_Values.Look(ref _useForTaming, "useAnimalGeneticsForTaming");
        Scribe_Values.Look(ref _useForCulling, "useAnimalGeneticsForCulling");
        Scribe_Collections.Look(ref _values, "valuesAnimalGenetics", LookMode.Def, LookMode.Value);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            _values = ManagerJob_Livestock_AnimalGenetics.ReconcileGeneWeights(
                _values,
                ManagerJob_Livestock_AnimalGenetics.AffectedStats
            );
        }
    }

    public override float DoSettingsContents(Vector2 position, float width)
    {
        var start = position;

        position.y += ManagerJob_Livestock_AnimalGenetics.DrawOverrides(
            position,
            width,
            ref _useForTaming,
            ref _useForCulling
        );

        if (_useForTaming || _useForCulling)
        {
            IlyvionWidgets.Label(
                ref position,
                width,
                Constants.ListEntryHeight,
                LanguageData.Livestock.AnimalGenetics.GeneBias,
                TextAnchor.MiddleLeft,
                leftMmargin: Constants.Margin
            );
            position.y += ManagerJob_Livestock_AnimalGenetics.DrawGeneBias(
                position,
                width,
                ref _values
            );
        }

        return position.y - start.y;
    }
}
