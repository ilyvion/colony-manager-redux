// ManagerJob_Livestock_AnimalGenetics.cs
// Copyright gregorycurrie
// Copyright Mlie
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using ilyvion.Laboratory.UI;

namespace ColonyManagerRedux.AnimalGenetics.Core;

[HotSwappable]
internal sealed class ManagerJob_Livestock_AnimalGenetics : ManagerJobComp
{
    private bool _useForCulling;
    private bool _useForTaming;
    private Dictionary<StatDef, float> _values = [];

#pragma warning disable CS8618 // Set in Initialize
    private Func<Pawn, float, float> OriginalTamingPawnSortScore;
    private Func<AgeAndSex, IEnumerable<Pawn>, IEnumerable<Pawn>> OriginalCullingPawnSorter;
#pragma warning restore CS8618

    internal bool UseForTaming => _useForTaming;
    internal bool UseForCulling => _useForCulling;

    internal IReadOnlyDictionary<StatDef, float> GeneWeights => _values;

    internal static List<StatDef> AffectedStats =>
#if v1_5
        global::AnimalGenetics.Constants.affectedStats;
#else
        global::AnimalGenetics.Constants.AffectedStats;
#endif

    protected override void Initialize()
    {
        ColonyManagerReduxMod.Instance.LogDevMessage("AnimalGenetics job comp initialized!");

        var livestockJob = (ManagerJob_Livestock)Parent;

        OriginalTamingPawnSortScore = livestockJob.TamingPawnSortScore;
        livestockJob.TamingPawnSortScore = TamingPawnSortScore;

        OriginalCullingPawnSorter = livestockJob.CullingPawnSorter;
        livestockJob.CullingPawnSorter = CullingPawnSorter;

        foreach (var (gene, weight) in InitialGeneWeights(AffectedStats))
        {
            _values[gene] = weight;
        }
    }

    protected override void PostMake()
    {
        if (DefaultSettings is not ManagerJob_Livestock_AnimalGeneticsDefaultSettings defaults)
        {
            return;
        }

        _useForTaming = defaults.UseForTaming;
        _useForCulling = defaults.UseForCulling;
        _values = new(ReconcileGeneWeights(defaults.GeneWeights, AffectedStats));
    }

    private const float WeightSumTolerance = 0.001f;

    /// <summary>Every gene weighted equally, summing to 1.</summary>
    internal static Dictionary<TKey, float> InitialGeneWeights<TKey>(
        IReadOnlyCollection<TKey> genes
    )
        where TKey : notnull => genes.ToDictionary(gene => gene, _ => 1.0f / genes.Count);

    /// <summary>
    /// The saved weights limited to <paramref name="genes"/>, with an equal-share weight for each
    /// gene missing from the save, normalized to sum to 1; equal weights when nothing was saved.
    /// The saved weights unchanged when they already cover exactly <paramref name="genes"/> and sum
    /// to 1.
    /// </summary>
    internal static Dictionary<TKey, float> ReconcileGeneWeights<TKey>(
        Dictionary<TKey, float>? saved,
        IReadOnlyCollection<TKey> genes
    )
        where TKey : notnull
    {
        if (saved is null || genes.Count == 0)
        {
            return InitialGeneWeights(genes);
        }

        if (
            saved.Count == genes.Count
            && genes.All(saved.ContainsKey)
            && Math.Abs(saved.Values.Sum() - 1f) < WeightSumTolerance
        )
        {
            return saved;
        }

        var equalShare = 1.0f / genes.Count;
        var result = genes.ToDictionary(
            gene => gene,
            gene => saved.TryGetValue(gene, out var weight) ? weight : equalShare
        );
        var sum = result.Values.Sum();
        return sum > 0f
            ? result.ToDictionary(pair => pair.Key, pair => pair.Value / sum)
            : InitialGeneWeights(genes);
    }

    protected override void PostExposeData()
    {
        Scribe_Values.Look(ref _useForTaming, "useAnimalGeneticsForTaming");
        Scribe_Values.Look(ref _useForCulling, "useAnimalGeneticsForCulling");
        ScribeMissingUtility.LookValuesByDef(ref _values, "valuesAnimalGenetics");

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            _values = ReconcileGeneWeights(_values, AffectedStats);
        }
    }

    protected override void PostRenderSection(
        string sectionColumn,
        string section,
        ref Vector2 position,
        float width
    )
    {
        if (
            sectionColumn == ManagerTab_Livestock.LivestockOptions
            && section == "CullingExceptions"
        )
        {
            Widgets_Section.Section(
                this,
                ref position,
                width,
                DrawOverrides,
                LanguageData.Livestock.AnimalGenetics.Use,
                HashCode.Combine(nameof(DrawOverrides), Parent.Def)
            );
            if (_useForTaming || _useForCulling)
            {
                Widgets_Section.Section(
                    this,
                    ref position,
                    width,
                    DrawGeneBias,
                    LanguageData.Livestock.AnimalGenetics.GeneBias,
                    HashCode.Combine(nameof(DrawGeneBias), Parent.Def)
                );
            }
        }
    }

    private static float DrawOverrides(
        ManagerJob_Livestock_AnimalGenetics comp,
        Vector2 position,
        float width
    ) => DrawOverrides(position, width, ref comp._useForTaming, ref comp._useForCulling);

    private static float DrawGeneBias(
        ManagerJob_Livestock_AnimalGenetics comp,
        Vector2 position,
        float width
    ) => DrawGeneBias(position, width, ref comp._values);

    /// <summary>
    /// Draws a slider and percentage for each gene's weight, rebalancing the others on a change,
    /// and a button that resets every weight to an equal share.
    /// </summary>
    /// <returns>The height used.</returns>
    internal static float DrawGeneBias(
        Vector2 position,
        float width,
        ref Dictionary<StatDef, float> values
    )
    {
        var rect = new Rect(position, new Vector2(width, 1000));

        var listingStandard = new Listing_Standard();
        listingStandard.Begin(rect);

        using var _ = GUIScope.Font(GameFont.Tiny);

        foreach (var gene in AffectedStats)
        {
            var label = global::AnimalGenetics.Constants.GetLabel(gene);
            var description = global::AnimalGenetics.Constants.GetDescription(gene);

#if v1_5
            var highlightRect = listingStandard.Label(label, -1f, description);
#else
            var highlightRect = listingStandard.Label(label, -1f, (TipSignal?)description);
#endif

            using (GUIScope.TextAnchor(TextAnchor.MiddleRight))
            {
                Widgets.Label(highlightRect, FormatGeneWeight(values[gene]));
            }

            highlightRect.height += DoGeneSlider(listingStandard, gene, ref values);

            Widgets.DrawHighlightIfMouseover(highlightRect);
        }

        if (listingStandard.ButtonText(LanguageData.Livestock.AnimalGenetics.ResetGeneBias))
        {
            values = InitialGeneWeights(AffectedStats);
        }

        listingStandard.End();

        return listingStandard.CurHeight;
    }

    /// <summary>A gene weight as a percentage with at most one decimal.</summary>
    internal static string FormatGeneWeight(float weight) => weight.ToStringPercent("0.#");

    private const float MinGeneValue = 0.0001f;
    private const float MaxGeneValue = 0.999f;

    private static float DoGeneSlider(
        Listing_Standard listingStandard,
        StatDef gene,
        ref Dictionary<StatDef, float> values
    )
    {
        var startHeight = listingStandard.CurHeight;

        var newValue = listingStandard.Slider(values[gene], MinGeneValue, MaxGeneValue);

        if (newValue == values[gene])
        {
            return listingStandard.CurHeight - startHeight;
        }

        values = RebalanceAfterSliderChange(values, gene, newValue, MinGeneValue, MaxGeneValue);

        return listingStandard.CurHeight - startHeight;
    }

    // Redistributes 1 - newValue proportionally across the other genes, clamps each to
    // [min, max], then re-normalizes the clamped others so the full set still sums to 1.0
    // instead of drifting over repeated edits (regression test for the bug fixed in d3700fa).
    internal static Dictionary<TKey, float> RebalanceAfterSliderChange<TKey>(
        IReadOnlyDictionary<TKey, float> values,
        TKey changedKey,
        float newValue,
        float min,
        float max
    )
        where TKey : notnull
    {
        var result = new Dictionary<TKey, float>(values) { [changedKey] = newValue };

        var otherKeys = result.Keys.Where(key => !key.Equals(changedKey)).ToList();
        var target = 1.0f - newValue;
        var others = otherKeys.Sum(key => result[key]);

        // When the other genes carry no weight to scale from, share the remainder evenly.
        foreach (var key in otherKeys)
        {
            var scaled = others > 0f ? target / others * result[key] : target / otherKeys.Count;
            result[key] = Math.Min(Math.Max(scaled, min), max);
        }

        var clampedOthersSum = otherKeys.Sum(key => result[key]);
        if (clampedOthersSum > 0f)
        {
            foreach (var key in otherKeys)
            {
                result[key] = result[key] / clampedOthersSum * target;
            }
        }

        return result;
    }

    /// <summary>Draws the taming and culling override toggles.</summary>
    /// <returns>The height used.</returns>
    internal static float DrawOverrides(
        Vector2 pos,
        float width,
        ref bool useForTaming,
        ref bool useForCulling
    )
    {
        var start = pos;

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Livestock.AnimalGenetics.OverrideTaming,
            LanguageData.Livestock.AnimalGenetics.OverrideTamingTip,
            ref useForTaming
        );
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Livestock.AnimalGenetics.OverrideCulling,
            LanguageData.Livestock.AnimalGenetics.OverrideCullingTip,
            ref useForCulling
        );

        return pos.y - start.y;
    }

    private IEnumerable<Pawn> CullingPawnSorter(AgeAndSex ageAndSex, IEnumerable<Pawn> pawns) =>
        OrderForCulling(
            _useForCulling,
            pawns,
            CalculatePreferenceScore,
            () => OriginalCullingPawnSorter(ageAndSex, pawns)
        );

    private float TamingPawnSortScore(Pawn pawn, float distance) =>
        TamingSortScore(
            _useForTaming,
            () =>
            {
                var preferenceScore = CalculatePreferenceScore(pawn);
                ColonyManagerReduxMod.Instance.LogDebug(() =>
                    $"{pawn} preference score: {preferenceScore}"
                );
                return preferenceScore;
            },
            () => OriginalTamingPawnSortScore(pawn, distance)
        );

    /// <summary>
    /// Lowest preference score first, so the animals with the worst genes are culled first.
    /// </summary>
    internal static IEnumerable<T> OrderForCulling<T>(
        bool useOverride,
        IEnumerable<T> items,
        Func<T, float> preferenceScore,
        Func<IEnumerable<T>> original
    ) => useOverride ? items.OrderBy(preferenceScore) : original();

    /// <summary>
    /// The preference score itself, which sorts descending, so the best genes are tamed first.
    /// </summary>
    internal static float TamingSortScore(
        bool useOverride,
        Func<float> preferenceScore,
        Func<float> original
    ) => useOverride ? preferenceScore() : original();

    private float CalculatePreferenceScore(Pawn pawn) =>
        CalculatePreferenceScore(AffectedStats, _values, pawn, GetGene);

    /// <summary>
    /// Weighted dot-product of per-gene values against a pawn's actual gene stats: the score
    /// used to sort/rank animals for taming and culling when the AnimalGenetics override is
    /// active.
    /// </summary>
    internal static float CalculatePreferenceScore<TStat, TPawn>(
        IEnumerable<TStat> affectedStats,
        IReadOnlyDictionary<TStat, float> values,
        TPawn pawn,
        Func<TPawn, TStat, float> geneValue
    )
        where TStat : notnull => affectedStats.Sum(gene => geneValue(pawn, gene) * values[gene]);

    private static float GetGene(Pawn pawn, StatDef gene) =>
        gene == global::AnimalGenetics.AnimalGenetics.GatherYield
        && !global::AnimalGenetics.Genes.Gatherable(pawn)
            ? 0.0f
            : global::AnimalGenetics.Genes.GetGene(pawn, gene);
}
