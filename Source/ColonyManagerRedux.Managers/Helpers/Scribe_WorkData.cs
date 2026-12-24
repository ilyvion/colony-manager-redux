// Scribe_WorkData.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>Helpers for saving what a job's gather phase planned.</summary>
internal static class Scribe_WorkData
{
    /// <summary>
    /// Saves a list of planned changes as a list of <typeparamref name="TSaved"/>.
    /// </summary>
    /// <param name="plan">The planned changes.</param>
    /// <param name="saved">Holds what was loaded until <paramref name="plan"/> is made from it.</param>
    /// <param name="label">The label to save the list under.</param>
    /// <param name="save">Makes the saved form, or null to leave the change out.</param>
    /// <param name="load">Makes the change from its saved form, or null to leave it out.</param>
    internal static void LookPlan<T, TSaved>(
        ref List<T> plan,
        ref List<TSaved>? saved,
        string label,
        Func<T, TSaved?> save,
        Func<TSaved, T?> load
    )
        where T : struct
        where TSaved : class, IExposable
    {
        ScribeSaved(plan, ref saved, label, save);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            plan = [.. LoadedEntries(saved).Select(load).OfType<T>()];
            saved = null;
        }
    }

    /// <inheritdoc cref="LookPlan{T, TSaved}(ref List{T}, ref List{TSaved}, string, Func{T, TSaved}, Func{TSaved, Nullable{T}})"/>
    internal static void LookPlan<TSaved>(
        ref List<Designation> plan,
        ref List<TSaved>? saved,
        string label,
        Func<Designation, TSaved?> save,
        Func<TSaved, Designation?> load
    )
        where TSaved : class, IExposable
    {
        ScribeSaved(plan, ref saved, label, save);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            plan = [.. LoadedEntries(saved).Select(load).OfType<Designation>()];
            saved = null;
        }
    }

    /// <summary>Saves a list of planned changes that are each just a reference.</summary>
    /// <param name="plan">What to change.</param>
    /// <param name="label">The label to save the list under.</param>
    /// <param name="canSave">Whether something is still in the game, and so can be referred to.</param>
    internal static void LookReferences<T>(ref List<T> plan, string label, Func<T, bool> canSave)
        where T : class, ILoadReferenceable
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            var saved = plan.Where(canSave).ToList();
            Scribe_Collections.Look(ref saved, label, LookMode.Reference);
            return;
        }

        Scribe_Collections.Look(ref plan, label, LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            plan = [.. LoadedEntries(plan)];
        }
    }

    private static void ScribeSaved<T, TSaved>(
        List<T> plan,
        ref List<TSaved>? saved,
        string label,
        Func<T, TSaved?> save
    )
        where TSaved : class, IExposable
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            saved = [.. plan.Select(save).OfType<TSaved>()];
        }
        Scribe_Collections.Look(ref saved, label, LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            saved = null;
        }
    }

    // An entry that failed to load, or refers to something that is missing, is null.
    private static IEnumerable<TSaved> LoadedEntries<TSaved>(List<TSaved>? saved)
        where TSaved : class => (saved ?? []).Where(s => s != null);
}

/// <summary>A designation planned to be removed, in the form it is saved in.</summary>
internal sealed class SavedDesignation : IExposable
{
    private LocalTargetInfo _target;
    private DesignationDef? _def;
    private Map? _map;

    public int Yield;
    public int CountAfter;

    /// <summary>The saved form of a designation, or null if it is no longer in the game.</summary>
    public static SavedDesignation? Of(Designation designation) => Of(designation, 0, 0);

    /// <inheritdoc cref="Of(Designation)"/>
    public static SavedDesignation? Of(Designation designation, int yield, int countAfter) =>
        designation.IsInGame()
            ? new()
            {
                _target = designation.target,
                _def = designation.def,
                _map = designation.designationManager.map,
                Yield = yield,
                CountAfter = countAfter,
            }
            : null;

    /// <summary>The game's own instance of the designation, or null if there is none.</summary>
    public Designation? Find() =>
        _map == null ? null : Utilities.FindGameDesignation(_target, _def, _map);

    public void ExposeData()
    {
        Scribe_TargetInfo.Look(ref _target, "target");
        _ = ScribeMissingUtility.LookDefOrMissingName(ref _def, "def");
        Scribe_References.Look(ref _map, "map");
        Scribe_Values.Look(ref Yield, "yield");
        Scribe_Values.Look(ref CountAfter, "countAfter");
    }
}

/// <summary>
/// A thing planned to be designated that may not be saved by itself. The game saves most natural
/// rocks and rock chunks as part of the map, and makes new ones after loading, once everything else
/// has loaded. So one that was loaded is only known by its cell and def until it is looked up.
/// </summary>
internal readonly record struct PlannedTarget(Thing? Thing, IntVec3 Cell, ThingDef Def)
{
    public static implicit operator PlannedTarget(Thing thing)
    {
        return new(thing, thing.Position, thing.def);
    }

    /// <summary>The planned thing, or null if there is none.</summary>
    public Thing? Find(Map map)
    {
        if (Thing != null || !Cell.InBounds(map))
        {
            return Thing;
        }

        var def = Def;
        return map.thingGrid.ThingsListAtFast(Cell).FirstOrDefault(t => t.def == def);
    }
}

/// <summary>A <see cref="PlannedTarget"/> and its designation, in the form it is saved in.</summary>
internal sealed class SavedPlannedTarget : IExposable
{
    private Thing? _thing;
    private IntVec3 _cell = IntVec3.Invalid;
    private ThingDef? _thingDef;

    public DesignationDef? Def;
    public int Yield;
    public int CountAfter;

    /// <summary>The saved form of a target, or null if it is no longer on a map.</summary>
    public static SavedPlannedTarget? Of(
        PlannedTarget target,
        DesignationDef def,
        int yield,
        int countAfter
    )
    {
        if (target.Thing is { Spawned: false })
        {
            return null;
        }

        var saved = new SavedPlannedTarget
        {
            Def = def,
            Yield = yield,
            CountAfter = countAfter,
        };
        if (target.Thing is { def.saveCompressible: false })
        {
            saved._thing = target.Thing;
        }
        else
        {
            saved._cell = target.Thing?.Position ?? target.Cell;
            saved._thingDef = target.Def;
        }
        return saved;
    }

    /// <summary>The target, or null if what it was saved as is gone.</summary>
    public PlannedTarget? Target =>
        _thing is { } thing ? (PlannedTarget?)thing
        : _thingDef != null && _cell.IsValid ? new(null, _cell, _thingDef)
        : null;

    public void ExposeData()
    {
        Scribe_References.Look(ref _thing, "thing");
        Scribe_Values.Look(ref _cell, "cell", IntVec3.Invalid);
        _ = ScribeMissingUtility.LookDefOrMissingName(ref _thingDef, "thingDef");
        _ = ScribeMissingUtility.LookDefOrMissingName(ref Def, "def");
        Scribe_Values.Look(ref Yield, "yield");
        Scribe_Values.Look(ref CountAfter, "countAfter");
    }
}

/// <summary>A thing planned to be designated or unforbidden, in the form it is saved in.</summary>
internal sealed class SavedDesignationTarget : IExposable
{
    public Thing? Target;
    public int Yield;
    public int CountAfter;

    /// <summary>The saved form of a target, or null if it is no longer on a map.</summary>
    public static SavedDesignationTarget? Of(Thing target, int yield, int countAfter) =>
        target.Spawned
            ? new()
            {
                Target = target,
                Yield = yield,
                CountAfter = countAfter,
            }
            : null;

    public void ExposeData()
    {
        Scribe_References.Look(ref Target, "target");
        Scribe_Values.Look(ref Yield, "yield");
        Scribe_Values.Look(ref CountAfter, "countAfter");
    }
}

/// <summary>
/// A bill to change, or a work table to add one to, and its repeat count, in the form it is saved
/// in.
/// </summary>
internal sealed class SavedRepeatCount<T> : IExposable
    where T : class, ILoadReferenceable
{
    public T? Target;
    public int RepeatCount;

    public void ExposeData()
    {
        Scribe_References.Look(ref Target, "target");
        Scribe_Values.Look(ref RepeatCount, "repeatCount");
    }
}
