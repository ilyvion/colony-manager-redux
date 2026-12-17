// PathData.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Tests;

internal static class PathData
{
    /// <summary>
    /// Makes <paramref name="map"/>'s next path request reread every cell and door. The
    /// pathfinder reads the map's cells, doors and pawns at most once per tick, and tests don't
    /// tick: <see cref="ManagerScene"/> calls this when it starts, and a test that changes the map
    /// after a path request in the same scene calls it again before the next one.
    /// </summary>
    public static void MarkStale(Map map)
    {
        map.pathFinder.MapData.lastGatherTick = -1;
        map.pathFinder.cachedTick = -1;
    }
}
