// JobTimeLimitException.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;

namespace ColonyManagerRedux;

/// <summary>
/// The reason a job was suspended for going over <see cref="Settings.JobTimeLimitTicks"/> on two
/// runs in a row. Its text is the explanation shown to the player.
/// </summary>
[SuppressMessage("Design", "CA1032", Justification = "Only made with an explanation")]
[SuppressMessage("Design", "CA1064", Justification = "Never thrown")]
internal sealed class JobTimeLimitException(string text) : Exception(text)
{
    /// <inheritdoc/>
    public override string ToString() => Message;
}
