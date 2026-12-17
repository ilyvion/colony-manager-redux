// PathFinderExtensionsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using Verse.AI;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="PathFinderExtensions.FindPathCmr"/> paths with the traversal parameters and path
/// end mode its caller passes.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class PathFinderExtensionsSceneTests
{
    private static IntVec3 At(ManagerScene scene, int x, int z) => scene.Cells(1, 1, x, z).First();

    /// <summary>
    /// Builds two closed 3x3 rooms side by side, joined only by a closed door in the wall
    /// between them (or an empty cell when <paramref name="withDoor"/> is false), and returns a
    /// cell inside each room.
    /// </summary>
    internal static (IntVec3 roomA, IntVec3 roomB) BuildTwoRoomsJoinedByADoor(
        ManagerScene scene,
        bool withDoor = true
    )
    {
        var origin = At(scene, -40, -40);
        for (var x = 0; x <= 8; x++)
        {
            for (var z = 0; z <= 4; z++)
            {
                var cell = origin + new IntVec3(x, 0, z);
                if (x == 4 && z == 2)
                {
                    if (withDoor)
                    {
                        _ = scene.SpawnThing(ThingDefOf.Door, cell, stuff: ThingDefOf.Steel);
                    }
                }
                else if (x is 0 or 4 or 8 || z is 0 or 4)
                {
                    _ = scene.SpawnThing(ThingDefOf.Wall, cell, stuff: ThingDefOf.Steel);
                }
            }
        }
        scene.Map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
        return (origin + new IntVec3(2, 0, 2), origin + new IntVec3(6, 0, 2));
    }

    private static PawnPath FindPath(
        ManagerScene scene,
        IntVec3 source,
        IntVec3 target,
        TraverseMode mode,
        PathEndMode peMode = PathEndMode.Touch
    ) =>
        scene.Map.pathFinder.FindPathCmr(
            source,
            target,
            TraverseParms.For(mode, Danger.Some),
            peMode
        );

    [Test]
    public static void ClosedDoorBlocksAPathThatMayNotPassClosedDoors()
    {
        using var scene = new ManagerScene();
        var (roomA, roomB) = BuildTwoRoomsJoinedByADoor(scene);

        var path = FindPath(scene, roomA, roomB, TraverseMode.NoPassClosedDoors);
        try
        {
            Expect.IsFalse(path.Found);
        }
        finally
        {
            path.ReleaseToPool();
        }
    }

    [Test]
    public static void ClosedDoorLetsThroughAPathThatMayPassDoors()
    {
        using var scene = new ManagerScene();
        var (roomA, roomB) = BuildTwoRoomsJoinedByADoor(scene);

        var path = FindPath(scene, roomA, roomB, TraverseMode.PassDoors);
        try
        {
            Expect.IsTrue(path.Found);
        }
        finally
        {
            path.ReleaseToPool();
        }
    }

    [Test]
    public static void OnCellPathCostsMoreThanTouchPathToTheSameCell()
    {
        using var scene = new ManagerScene();
        var source = At(scene, -40, 20);
        var target = source + new IntVec3(5, 0, 0);

        var touch = FindPath(scene, source, target, TraverseMode.PassDoors, PathEndMode.Touch);
        var onCell = FindPath(scene, source, target, TraverseMode.PassDoors, PathEndMode.OnCell);
        try
        {
            Expect.IsTrue(touch.Found, "Touch path found");
            Expect.IsTrue(onCell.Found, "OnCell path found");
            Expect.GreaterThan(onCell.TotalCost, touch.TotalCost);
        }
        finally
        {
            touch.ReleaseToPool();
            onCell.ReleaseToPool();
        }
    }
}
