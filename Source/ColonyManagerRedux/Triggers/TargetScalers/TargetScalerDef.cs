// TargetScalerDef.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Definition registering a <see cref="TargetScaler"/>: something a scaled threshold target (see
/// <see cref="Trigger_Threshold.TargetModes.Scaled"/>) can be set per unit of, such as colonists,
/// tamed animals or beds. <see cref="Def.label"/> names one unit ("colonist"), and the target menu
/// offers the scaler as "Per" followed by it.
/// </summary>
public sealed class TargetScalerDef : Def
{
    /// <summary>
    /// The type of the <see cref="TargetScaler"/> this def registers. Each scaled trigger gets its
    /// own instance, made with <see cref="MakeScaler"/>.
    /// </summary>
    public Type? scalerClass;

    /// <summary>
    /// The plural of <see cref="Def.label"/> ("colonists"). Pluralized from it by the active
    /// language if not given.
    /// </summary>
    public string? labelPlural;

    /// <summary>
    /// Gets <see cref="labelPlural"/>, or <see cref="Def.label"/> pluralized if it isn't given.
    /// </summary>
    public string PluralLabel =>
        labelPlural.NullOrEmpty() ? Find.ActiveLanguageWorker.Pluralize(label) : labelPlural!;

    /// <summary>
    /// Where the scaler comes in the target menu; lower comes first.
    /// </summary>
    public int order;

    /// <summary>
    /// Makes a new instance of <see cref="scalerClass"/> for this def.
    /// </summary>
    public TargetScaler MakeScaler()
    {
        var scaler = ActivatorUtility.CreateInstance<TargetScaler>(scalerClass);
        scaler.def = this;
        return scaler;
    }

    /// <summary>
    /// Gets every loaded scaler def, in menu order.
    /// </summary>
    public static IEnumerable<TargetScalerDef> AllInOrder =>
        DefDatabase<TargetScalerDef>
            .AllDefsListForReading.OrderBy(d => d.order)
            .ThenBy(d => d.index);

    /// <inheritdoc/>
    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var item in base.ConfigErrors())
        {
            yield return item;
        }

        foreach (var item in ValidateScalerClass(scalerClass))
        {
            yield return item;
        }
    }

    /// <summary>
    /// Validates that <paramref name="scalerClass"/> is non-null and assignable to
    /// <see cref="TargetScaler"/>, yielding a config-error string for each violation.
    /// </summary>
    internal static IEnumerable<string> ValidateScalerClass(Type? scalerClass)
    {
        if (scalerClass == null)
        {
            yield return $"{nameof(scalerClass)} is null";
        }
        else if (!typeof(TargetScaler).IsAssignableFrom(scalerClass) || scalerClass.IsAbstract)
        {
            yield return $"{nameof(scalerClass)} is not a non-abstract subclass of {nameof(TargetScaler)}";
        }
    }
}
