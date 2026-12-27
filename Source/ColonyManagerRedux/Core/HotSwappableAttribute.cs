// HotSwappableAttribute.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Indicates that a class or struct supports hot swapping at runtime.
/// </summary>
/// <remarks>
/// Released mods, such as Farming Hysteresis 0.15.0, are compiled against this type, and the game
/// can't load them without it.
/// </remarks>
[Obsolete(
    "Declare an attribute named HotSwappableAttribute in your own mod instead; "
        + "HotSwap finds it by name. Will be removed in 0.35.0."
)]
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class HotSwappableAttribute : Attribute { }
