// AreaFilter.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Hides areas from the manager's area selectors, on top of vanilla's
/// <see cref="Area.AssignableAsAllowed"/>. Registered via <see cref="AreaFilterDef"/>.
/// </summary>
public abstract class AreaFilter
{
    /// <summary>
    /// Whether <paramref name="area"/> may be offered in a selector for
    /// <paramref name="purpose"/>. Called for every purpose, <see cref="AreaPurpose.Any"/>
    /// included, and only for areas that are <see cref="Area.AssignableAsAllowed"/>.
    /// </summary>
    public abstract bool Allows(Area area, AreaPurpose purpose);
}
