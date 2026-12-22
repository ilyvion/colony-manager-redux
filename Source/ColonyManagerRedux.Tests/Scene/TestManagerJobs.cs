// TestManagerJobs.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Scripted <see cref="ManagerJob"/> for driving <see cref="JobTracker"/> in tests. It borrows the
/// Logs manager's def, which has no job comps and a tab whose labels need nothing from the job.
/// </summary>
internal abstract class TestManagerJob : ManagerJob
{
    /// <summary>What the job's phases do.</summary>
    public enum Mode
    {
        /// <summary>Two-phase job that reports work done.</summary>
        Work,

        /// <summary>Two-phase job that reports no work done.</summary>
        NoWork,

        /// <summary>Throws while setting up the gather coroutine.</summary>
        ThrowOnGatherSetup,

        /// <summary>Throws while the gather coroutine runs.</summary>
        ThrowMidGather,

        /// <summary>Throws while the execute coroutine runs.</summary>
        ThrowOnExecute,

        /// <summary>Implements neither the two-phase nor the legacy API.</summary>
        NoApi,

        /// <summary>Only implements the legacy <c>TryDoJobCoroutine</c>.</summary>
        Legacy,

        /// <summary>As <see cref="Legacy"/>, but waits for <see cref="Released"/>.</summary>
        WaitDuringLegacy,

        /// <summary>Two-phase job whose gather coroutine waits for <see cref="Released"/>.</summary>
        WaitDuringGather,

        /// <summary>
        /// Two-phase job whose execute coroutine waits for <see cref="Released"/>, and then reports
        /// work done.
        /// </summary>
        WaitDuringExecute,
    }

    public Mode Behavior = Mode.Work;

    /// <summary>Lets the modes that wait finish.</summary>
    public bool Released { get; set; }

    /// <summary>A setting that exporting the job leaves out.</summary>
    public object? SettingLeftOutOfExport { get; set; }

    public override IEnumerable<object?> SettingsLeftOutOfExport => [SettingLeftOutOfExport];

    /// <summary>What the gather phase passes to the execute phase.</summary>
    public object GatheredData { get; set; } = "gathered";

    /// <summary>What the execute phase was last passed.</summary>
    public object? ExecutedData { get; private set; }

    public int GatherCount;
    public int ExecuteCount;
    public int LegacyCount;
    public int ExpectedCount;
    public bool ExpectedCountFailed;

    public override int ExpectedAdditionalCount => ExpectedCount;

    public override bool ExpectedAdditionalCountFailed => ExpectedCountFailed;
    public bool ThrowOnCleanUp { get; set; }
    public int CleanUpCount;
    public ManagerJobState StateAfterRun = ManagerJobState.Active;

    protected TestManagerJob(Manager manager)
        : base(manager)
    {
        _def = DefDatabase<ManagerDef>.GetNamed("CM_LogsManager");
    }

    public List<string> TargetList { get; } = [];
    public int TargetsEnumerations;
    public bool ThrowOnTick { get; set; }
    public int TickCount;
    public bool ThrowOnAreaRemoved { get; set; }
    public int AreaRemovedCount;

    protected internal override void Notify_AreaRemoved(Area area)
    {
        AreaRemovedCount++;
        if (ThrowOnAreaRemoved)
        {
            throw new InvalidOperationException("Notify_AreaRemoved failed on purpose");
        }
    }

    public void SetTrigger(Trigger? trigger) => Trigger = trigger;

    public override IEnumerable<string> Targets
    {
        get
        {
            TargetsEnumerations++;
            return TargetList;
        }
    }

    public override void Tick()
    {
        TickCount++;
        if (ThrowOnTick)
        {
            throw new InvalidOperationException("Tick failed on purpose");
        }
    }

    public void CleanDead(List<Designation> designations, DesignationDef? def, ManagerLog? log) =>
        CleanDeadDesignations(designations, def, log);

    public static void CleanUpAll(List<Designation> designations, ManagerLog? log) =>
        CleanUpDesignations(designations, log);

    public static List<Designation> PlanDisallowed(
        IEnumerable<Designation> designations,
        ICollection<Designation> alreadyRemoving,
        Func<Designation, bool> isDisallowed
    ) => PlanDisallowedDesignations(designations, alreadyRemoving, isDisallowed);

    public static void ExecuteDisallowed(
        List<Designation> designations,
        IEnumerable<Designation> toRemove,
        Func<Designation, bool> isDisallowed,
        ManagerLog log
    ) => ExecuteDisallowedDesignations(designations, toRemove, isDisallowed, "things", log);

    public override WorkTypeDef? WorkTypeDef => null;

    public ManagerJobState State
    {
        get => JobState;
        set => JobState = value;
    }

    public override void CleanUp(ManagerLog? jobLog = null)
    {
        CleanUpCount++;
        if (ThrowOnCleanUp)
        {
            throw new InvalidOperationException("CleanUp failed on purpose");
        }
    }

    public override Coroutine? GatherJobDataCoroutine(ManagerLog jobLog, AnyBoxed<object?> data) =>
        Behavior switch
        {
            Mode.NoApi or Mode.Legacy or Mode.WaitDuringLegacy => null,
            Mode.ThrowOnGatherSetup => throw new InvalidOperationException(
                "Gather setup failed on purpose"
            ),
            Mode.Work
            or Mode.NoWork
            or Mode.ThrowMidGather
            or Mode.ThrowOnExecute
            or Mode.WaitDuringGather
            or Mode.WaitDuringExecute => Gather(data),
            _ => throw new InvalidOperationException("Unknown behavior"),
        };

    private Coroutine Gather(AnyBoxed<object?> data)
    {
        GatherCount++;
        if (Behavior == Mode.ThrowMidGather)
        {
            throw new InvalidOperationException("Gather failed on purpose");
        }
        data.Value = GatheredData;
        yield return Behavior == Mode.WaitDuringGather
            ? new ResumeWhenTrue(() => Released)
            : ResumeImmediately.Singleton;
    }

    public override Coroutine? ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        object? data,
        Boxed<bool> workDone
    ) => Execute(data, workDone);

    private Coroutine Execute(object? data, Boxed<bool> workDone)
    {
        ExecuteCount++;
        ExecutedData = data;
        if (Behavior == Mode.ThrowOnExecute)
        {
            throw new InvalidOperationException("Execute failed on purpose");
        }
        workDone.Value = Behavior is Mode.Work or Mode.WaitDuringExecute;
        JobState = StateAfterRun;
        yield return Behavior == Mode.WaitDuringExecute
            ? new ResumeWhenTrue(() => Released)
            : ResumeImmediately.Singleton;
    }

#pragma warning disable CS0672,CS0618 // Member overrides obsolete member
    public override Coroutine? TryDoJobCoroutine(ManagerLog jobLog, Boxed<bool> workDone) =>
        Behavior is Mode.Legacy or Mode.WaitDuringLegacy ? Legacy(workDone) : null;
#pragma warning restore CS0672,CS0618

    private Coroutine Legacy(Boxed<bool> workDone)
    {
        LegacyCount++;
        workDone.Value = true;
        yield return Behavior == Mode.WaitDuringLegacy
            ? new ResumeWhenTrue(() => Released)
            : ResumeImmediately.Singleton;
    }
}

internal sealed class TestManagerJobA(Manager manager) : TestManagerJob(manager);

internal sealed class TestManagerJobB(Manager manager) : TestManagerJob(manager);

/// <summary>Work data that can be saved, and that throws in one of Scribe's modes if told to.</summary>
internal sealed class TestWorkData : IExposable
{
    /// <summary>The mode in which <see cref="ExposeData"/> throws, inside a node it entered.</summary>
    public static LoadSaveMode? ThrowIn { get; set; }

    public string? Value;
    public Thing? Thing;

    public void ExposeData()
    {
        Scribe_Values.Look(ref Value, "value");
        Scribe_References.Look(ref Thing, "thing");
        if (Scribe.mode == ThrowIn)
        {
            _ = Scribe.EnterNode("value");
            throw new InvalidOperationException("Work data failed on purpose");
        }
    }
}

/// <summary>
/// <see cref="ManagerJob{TSettings, TWorkData}"/> whose typed gather phase throws, for checking
/// that the failure reaches <see cref="JobTracker"/> through the untyped gather phase that waits
/// for it.
/// </summary>
internal sealed class TestTypedManagerJobThrowingMidGather : ManagerJob<ManagerSettings, string>
{
    public int ExecuteCount;

    public TestTypedManagerJobThrowingMidGather(Manager manager)
        : base(manager)
    {
        _def = DefDatabase<ManagerDef>.GetNamed("CM_LogsManager");
    }

    public override IEnumerable<string> Targets => [];

    public override WorkTypeDef? WorkTypeDef => null;

    public override void CleanUp(ManagerLog? jobLog = null) { }

    protected override Coroutine GatherJobDataCoroutine(ManagerLog jobLog, AnyBoxed<string?> data)
    {
        yield return ResumeImmediately.Singleton;
        throw new InvalidOperationException("Typed gather failed on purpose");
    }

    protected override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        string data,
        Boxed<bool> workDone
    )
    {
        ExecuteCount++;
        yield return ResumeImmediately.Singleton;
    }
}
