// AreaPurpose.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Who an area picked in an area selector is for, so an <see cref="AreaFilter"/> can hide areas
/// that aren't meant for them.
/// </summary>
public enum AreaPurpose
{
    /// <summary>
    /// Nobody in particular, such as an area that only marks where things are.
    /// </summary>
    Any,

    /// <summary>
    /// An area colonists work in or are restricted to.
    /// </summary>
    Colonists,

    /// <summary>
    /// An area animals are restricted to.
    /// </summary>
    Animals,
}
