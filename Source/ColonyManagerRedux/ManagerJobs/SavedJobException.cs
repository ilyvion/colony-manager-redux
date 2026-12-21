// SavedJobException.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;

namespace ColonyManagerRedux;

/// <summary>
/// Stands in for the exception that suspended a job before the game was saved. Its message and
/// its <see cref="ToString"/> are the original exception's full text.
/// </summary>
[SuppressMessage("Design", "CA1032", Justification = "Only made from a saved text")]
[SuppressMessage("Design", "CA1064", Justification = "Never thrown")]
internal sealed class SavedJobException(string text) : Exception(text)
{
    /// <inheritdoc/>
    public override string ToString() => Message;
}
