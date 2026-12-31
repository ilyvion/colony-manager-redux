// WorkPrioritiesLoadTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml.Linq;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Vanilla saves a pawn's work priorities as a list indexed by <see cref="WorkTypeDef"/> index, so
/// a save written before the <c>ManagedTrading</c> work type existed must still load every
/// priority onto its own work type.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class WorkPrioritiesLoadTests
{
    private static WorkTypeDef Trading => DefDatabase<WorkTypeDef>.GetNamed("ManagedTrading");

    private static WorkTypeDef Managing => DefDatabase<WorkTypeDef>.GetNamed("Managing");

    // Trading and Managing are neighbours in the def list, so a shift between them shows up only
    // if the pawn can do both.
    private static Pawn SpawnPawn(ManagerScene scene) =>
        scene.SpawnColonist(
            scene.Cells(1, 1, 30, 30).First(),
            p => !p.WorkTypeIsDisabled(Trading) && !p.WorkTypeIsDisabled(Managing)
        );

    /// <summary>
    /// Gives neighbouring work types different priorities, so a list shifted by one entry can't
    /// load the same values.
    /// </summary>
    private static List<int> AssignPriorities(Pawn pawn)
    {
        foreach (var workType in DefDatabase<WorkTypeDef>.AllDefsListForReading)
        {
            pawn.workSettings.SetPriority(
                workType,
                pawn.WorkTypeIsDisabled(workType) ? 0 : (workType.index % 4) + 1
            );
        }
        return [.. pawn.workSettings.priorities.values];
    }

    /// <summary>
    /// The element that marks a saved priority list as having a <c>ManagedTrading</c> entry. Saves
    /// made before the mod wrote it don't have it.
    /// </summary>
    private const string MarkerName = "ColonyManagerRedux_HasTradingWorkType";

    private static WorkTypeDef LastWorkType => DefDatabase<WorkTypeDef>.AllDefsListForReading[^1];

    private static List<string> RunningModIds =>
        [.. LoadedModManager.RunningMods.Select(m => m.PackageId)];

    /// <summary>
    /// Saves the pawn's work settings, lets <paramref name="edit"/> change the saved XML of them,
    /// and loads the result as part of a save made with the mods in <paramref name="savedModIds"/>.
    /// </summary>
    private static List<int> SaveAndLoad(
        Pawn pawn,
        List<string>? savedModIds,
        Action<XElement> edit
    )
    {
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.DeepHarness<Pawn_WorkSettings>(pawn) { Value = pawn.workSettings }
        );
        var document = XDocument.Parse(xml.TrimStart('\uFEFF'));
        edit(document.Descendants("priorities").Single().Parent!);

        using var restorer = new StateRestorer();
        restorer.Set(
            () => ScribeMetaHeaderUtility.loadedModIdsList,
            v => ScribeMetaHeaderUtility.loadedModIdsList = v,
            savedModIds!
        );
        var loaded = new ScribeRoundTrip.DeepHarness<Pawn_WorkSettings>(pawn);
        ScribeRoundTrip.Load(document.ToString(), loaded);
        return [.. loaded.Value!.priorities.values];
    }

    private static void RemoveEntry(XElement workSettings, WorkTypeDef workType) =>
        workSettings
            .Element("priorities")!
            .Element("vals")!
            .Elements()
            .ElementAt(workType.index)
            .Remove();

    private static void RemoveMarker(XElement workSettings) =>
        workSettings.Element(MarkerName)?.Remove();

    private static void SaveWithoutTradingLoadsCorrectly(List<string>? savedModIds)
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);
        expected[Trading.index] = 0;

        var loaded = SaveAndLoad(
            pawn,
            savedModIds,
            workSettings =>
            {
                RemoveMarker(workSettings);
                RemoveEntry(workSettings, Trading);
            }
        );

        Expect.That(() => loaded.SequenceEqual(expected));
    }

    [Test]
    public static void SaveWithoutTradingWorkTypeLoadsEveryPriorityOntoItsOwnWorkType() =>
        SaveWithoutTradingLoadsCorrectly(RunningModIds);

    [Test]
    public static void SaveWithoutTradingWorkTypeAndUnknownModsLoadsEveryPriorityOntoItsOwnWorkType() =>
        SaveWithoutTradingLoadsCorrectly(null);

    /// <summary>
    /// A mod's package id has a <c>_steam</c> suffix only while a local copy of it is installed
    /// too, so it can differ between the save and the running game.
    /// </summary>
    [Test]
    public static void SteamSuffixInTheSavedModListDoesNotMakeAModCountAsAdded() =>
        SaveWithoutTradingLoadsCorrectly([
            .. RunningModIds.Select(id =>
                id.EndsWith("_steam", StringComparison.Ordinal)
                    ? id[..^"_steam".Length]
                    : id + "_steam"
            ),
        ]);

    /// <summary>
    /// Such a save has one work type fewer than the game too, which used to be taken for a save
    /// without the trading work type.
    /// </summary>
    [Test]
    public static void SaveFromBeforeAnotherModAddedOneWorkTypeKeepsPriorities()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);
        expected[LastWorkType.index] = 0;

        // Makes the last work type the only one of a mod that the save doesn't list.
        var addedMod = LoadedModManager.RunningMods.First(m =>
            !DefDatabase<WorkTypeDef>.AllDefs.Any(w => w.modContentPack == m)
        );
        using var restorer = new StateRestorer();
        var lastWorkType = LastWorkType;
        restorer.Set(
            () => lastWorkType.modContentPack,
            v => lastWorkType.modContentPack = v,
            addedMod
        );

        var loaded = SaveAndLoad(
            pawn,
            [.. RunningModIds.Where(id => id != addedMod.PackageId)],
            workSettings =>
            {
                RemoveMarker(workSettings);
                RemoveEntry(workSettings, lastWorkType);
            }
        );

        Expect.That(() => loaded.SequenceEqual(expected));
    }

    /// <summary>
    /// An update of a mod that the save already lists can add a work type, which only the marker
    /// tells from a save without the trading work type.
    /// </summary>
    [Test]
    public static void SaveMarkedAsHavingTheTradingWorkTypeKeepsPriorities()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);
        expected[LastWorkType.index] = 0;

        var loaded = SaveAndLoad(
            pawn,
            RunningModIds,
            workSettings => RemoveEntry(workSettings, LastWorkType)
        );

        Expect.That(() => loaded.SequenceEqual(expected));
    }

    /// <summary>
    /// The Keyed Job Priorities mod saves priorities by def name and marks the list with this
    /// attribute, so the number of saved entries says nothing about their positions.
    /// </summary>
    [Test]
    public static void PrioritiesSavedByDefNameAreLeftAlone()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);
        expected[LastWorkType.index] = 0;

        var loaded = SaveAndLoad(
            pawn,
            RunningModIds,
            workSettings =>
            {
                RemoveMarker(workSettings);
                RemoveEntry(workSettings, LastWorkType);
                workSettings.Element("priorities")!.SetAttributeValue("IsKeyed", "true");
            }
        );

        Expect.That(() => loaded.SequenceEqual(expected));
    }

    [Test]
    public static void RepairUndoesTheShiftOfASaveLoadedWithoutTheFix()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);
        expected[Trading.index] = 0;

        // What loading a save without the trading entry gave before the load-time fix: the
        // entries from the trading index onwards one early, and a zero padded on at the end.
        var shifted = new List<int>(expected);
        shifted.RemoveAt(Trading.index);
        shifted.Add(0);
        pawn.workSettings.priorities.values.Clear();
        pawn.workSettings.priorities.values.AddRange(shifted);

        Expect.AreEqual(1, TradingWorkTypePriorities.Repair([pawn]));

        Expect.That(() => pawn.workSettings.priorities.values.SequenceEqual(expected));
    }

    [Test]
    public static void RepairSkipsPawnsWithoutWorkPriorities()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var workSettings = pawn.workSettings;
        try
        {
            pawn.workSettings = null;
            Expect.AreEqual(0, TradingWorkTypePriorities.Repair([pawn]));
        }
        finally
        {
            pawn.workSettings = workSettings;
        }
    }

    /// <summary>
    /// What loading a save that already had the trading entry gave when a mod had added one work
    /// type: a second, disabled trading entry, and the last entry dropped.
    /// </summary>
    [Test]
    public static void RepairSecondTradingEntryUndoesTheShiftFromAnAddedWorkType()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);
        expected[LastWorkType.index] = 0;

        var values = pawn.workSettings.priorities.values;
        values.Insert(Trading.index, 0);
        values.RemoveLast();

        Expect.AreEqual(1, TradingWorkTypePriorities.RepairSecondTradingEntry([pawn]));

        Expect.That(() => values.SequenceEqual(expected));
    }

    [Test]
    public static void RepairSecondTradingEntrySkipsPawnsThatTrade()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);

        Expect.AreEqual(0, TradingWorkTypePriorities.RepairSecondTradingEntry([pawn]));

        Expect.That(() => pawn.workSettings.priorities.values.SequenceEqual(expected));
    }

    [Test]
    public static void SaveWithTradingWorkTypeLoadsUnchanged()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);

        var loaded = SaveAndLoad(pawn, RunningModIds, _ => { });

        Expect.That(() => loaded.SequenceEqual(expected));
    }
}
