// JobDriverPhase.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// What <see cref="JobDriver_ManagingAtManagingStation"/>'s toil is currently doing, together with
/// only the state that's valid for that. How far the jobs' work itself has come is kept by the
/// <see cref="ManagerRun"/>.
/// </summary>
[TaggedUnions.TaggedUnion]
internal abstract partial class JobDriverPhase
{
    private JobDriverPhase() { }

    [TaggedUnions.NoImplicitOperator]
    public sealed class NotStarted : JobDriverPhase
    {
        public NotStarted() { }
    }

    /// <summary>Working on a run, until it completes or the pawn is interrupted.</summary>
    [TaggedUnions.NoImplicitOperator]
    public sealed partial class Working(ManagerRun Run) : JobDriverPhase;

    [TaggedUnions.NoImplicitOperator]
    public sealed class NoWorkFound : JobDriverPhase
    {
        public NoWorkFound() { }
    }
}
