// WorkGiverManageSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using static ColonyManagerRedux.WorkGiver_Manage;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The verbose log trace of <see cref="WorkGiver_Manage.HasJobOnThing"/>.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class WorkGiverManageSceneTests
{
    [Test]
    public static void EvaluatedReasonIsLoggedWithVerboseLoggingOn()
    {
        using var scene = new ManagerScene();
        var cells = scene.Cells(2, 1).ToList();
        var pawn = scene.SpawnColonist(cells[0]);
        var thing = scene.SpawnThing(ThingDefOf.Steel, cells[1]);

        var hasJob = false;
        VerboseLog.With(
            true,
            () => hasJob = new WorkGiver_Manage().HasJobOnThing(pawn, thing, false)
        );

        Expect.IsFalse(hasJob);
        Expect.IsTrue(
            VerboseLog.Contains(
                $"WorkGiver_Manage: {pawn.LabelShort} at {thing.ThingID} -> {ManageBlockReason.NotAStation}"
            )
        );
    }

    [Test]
    public static void NothingIsLoggedWithVerboseLoggingOff()
    {
        using var scene = new ManagerScene();
        var cells = scene.Cells(2, 1).ToList();
        var pawn = scene.SpawnColonist(cells[0]);
        var thing = scene.SpawnThing(ThingDefOf.Steel, cells[1]);

        VerboseLog.With(false, () => _ = new WorkGiver_Manage().HasJobOnThing(pawn, thing, false));

        Expect.IsFalse(VerboseLog.Contains($" at {thing.ThingID} -> "));
    }
}
