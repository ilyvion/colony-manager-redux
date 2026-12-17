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

    private static List<int> SaveAndLoad(Pawn pawn, int? removedIndex)
    {
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.DeepHarness<Pawn_WorkSettings>(pawn) { Value = pawn.workSettings }
        );
        if (removedIndex is int index)
        {
            var document = XDocument.Parse(xml.TrimStart('\uFEFF'));
            document
                .Descendants("priorities")
                .Single()
                .Element("vals")!
                .Elements()
                .ElementAt(index)
                .Remove();
            xml = document.ToString();
        }

        var loaded = new ScribeRoundTrip.DeepHarness<Pawn_WorkSettings>(pawn);
        ScribeRoundTrip.Load(xml, loaded);
        return [.. loaded.Value!.priorities.values];
    }

    [Test]
    public static void SaveWithoutTradingWorkTypeLoadsEveryPriorityOntoItsOwnWorkType()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);
        expected[Trading.index] = 0;

        var loaded = SaveAndLoad(pawn, Trading.index);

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

    [Test]
    public static void SaveWithTradingWorkTypeLoadsUnchanged()
    {
        using var scene = new ManagerScene();
        var pawn = SpawnPawn(scene);
        var expected = AssignPriorities(pawn);

        var loaded = SaveAndLoad(pawn, null);

        Expect.That(() => loaded.SequenceEqual(expected));
    }
}
