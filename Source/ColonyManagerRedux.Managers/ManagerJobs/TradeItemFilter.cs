// TradeItemFilter.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// The quality and hit points ranges an item must fall inside for a <see cref="TradeEntry"/> to
/// count it toward its stock and trade it. Items without quality or hit points pass the
/// respective range regardless of its value, the same as a stockpile filter.
/// </summary>
/// <param name="Qualities">The qualities an item with a quality must have.</param>
/// <param name="HitPointsPercents">The hit points percent an item with hit points must have.</param>
public readonly record struct TradeItemFilter(QualityRange Qualities, FloatRange HitPointsPercents)
{
    /// <summary>A filter that lets every item through.</summary>
    public static TradeItemFilter All => new(QualityRange.All, FloatRange.ZeroToOne);

    /// <summary>Whether <paramref name="thing"/> (or its inner thing, if minified) passes this filter.</summary>
    public bool Allows(Thing thing)
    {
        if (thing == null)
        {
            throw new ArgumentNullException(nameof(thing));
        }

        var inner = thing.GetInnerIfMinified();
        var hasQuality = inner.TryGetQuality(out var quality);
        return Allows(
            hasQuality,
            quality,
            inner.def.useHitPoints,
            inner.MaxHitPoints > 0 ? (float)inner.HitPoints / inner.MaxHitPoints : 1f
        );
    }

    /// <summary>
    /// Whether an item with the given quality/hit points state passes this filter. The hit points
    /// percent is clamped to 0-1, since a thing whose hit points weren't tracked at save time loads
    /// with <c>HitPoints == -1</c>.
    /// </summary>
    internal bool Allows(
        bool hasQuality,
        QualityCategory quality,
        bool useHitPoints,
        float hitPointsPercent
    ) =>
        (!hasQuality || Qualities.Includes(quality))
        && (!useHitPoints || HitPointsPercents.IncludesEpsilon(Mathf.Clamp01(hitPointsPercent)));

    /// <summary>
    /// Whether some item with the given quality/hit points support could pass both this filter
    /// and <paramref name="other"/>.
    /// </summary>
    internal bool Overlaps(TradeItemFilter other, bool hasQuality, bool useHitPoints) =>
        (
            !hasQuality
            || (Qualities.min <= other.Qualities.max && other.Qualities.min <= Qualities.max)
        )
        && (
            !useHitPoints
            || (
                HitPointsPercents.min <= other.HitPointsPercents.max
                && other.HitPointsPercents.min <= HitPointsPercents.max
            )
        );
}
