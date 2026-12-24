// JobProblemException.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;

namespace ColonyManagerRedux;

/// <summary>
/// A problem with a job that is explained to the player, such as a missing def. Set it as
/// <see cref="ManagerJob.CausedException"/> rather than throwing it. Its text is only
/// <paramref name="explanation"/>.
/// </summary>
/// <param name="explanation">The explanation shown to the player, in their language.</param>
[SuppressMessage("Design", "CA1032", Justification = "Only made with an explanation")]
public class JobProblemException(string explanation) : Exception(explanation)
{
    /// <inheritdoc/>
    public override string ToString() => Message;
}
