// AreaFilterDef.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Definition registering an <see cref="AreaFilter"/>.
/// </summary>
public sealed class AreaFilterDef : Def
{
    /// <summary>
    /// The type of the <see cref="AreaFilter"/> this def registers.
    /// </summary>
    public Type? filterClass;

    /// <summary>
    /// Gets the filter instance for this def, lazily created from <see cref="filterClass"/>.
    /// </summary>
    public AreaFilter Filter => field ??= ActivatorUtility.CreateInstance<AreaFilter>(filterClass);

    /// <inheritdoc/>
    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var item in base.ConfigErrors())
        {
            yield return item;
        }

        foreach (var item in ValidateFilterClass(filterClass))
        {
            yield return item;
        }
    }

    /// <summary>
    /// Validates that <paramref name="filterClass"/> is non-null and assignable to
    /// <see cref="AreaFilter"/>, yielding a config-error string for each violation.
    /// </summary>
    internal static IEnumerable<string> ValidateFilterClass(Type? filterClass)
    {
        if (filterClass == null)
        {
            yield return $"{nameof(filterClass)} is null";
        }
        else if (!typeof(AreaFilter).IsAssignableFrom(filterClass))
        {
            yield return $"{nameof(filterClass)} is not {nameof(AreaFilter)} or a subclass thereof";
        }
    }
}
