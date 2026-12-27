// ExtraMapPool.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using RimWorld.Planet;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The small extra player maps <see cref="ManagerScene.AddExtraMap"/> hands out. A fixture's maps
/// are kept for its later tests, since generating one takes a few hundred milliseconds, and a map
/// no scene uses is a camp, which isn't a player home. Every fixture that uses extra maps calls
/// <see cref="RemoveAll"/> from its <c>[OneTimeTearDown]</c>.
/// </summary>
internal static class ExtraMapPool
{
    private static readonly IntVec3 Size = new(50, 1, 50);

    private static readonly List<Map> maps = [];
    private static readonly List<Map> free = [];
    private static ITestFixture? fixture;

    /// <summary>
    /// A map without wild animals on its own world tile: a player home (a settlement named
    /// <paramref name="settlementName"/>) when that is given, otherwise a camp. It is a free map of
    /// the current fixture if there is one, otherwise a newly generated one.
    /// </summary>
    public static Map Take(string? settlementName)
    {
        Claim();
        var parent = NewParent(settlementName);
        _ = free.RemoveAll(m => !Find.Maps.Contains(m));
        if (free.Count > 0)
        {
            var map = free[^1];
            free.RemoveAt(free.Count - 1);
            MoveToParent(map, parent);
            return map;
        }

        parent.Tile = FreeTile();
        Find.WorldObjects.Add(parent);
        var generated = AnimalFreeMapGenerator.Generate(Size, parent);
        maps.Add(generated);
        return generated;
    }

    /// <summary>Whether <paramref name="map"/> is one of the pool's.</summary>
    public static bool Owns(Map map) => maps.Contains(map);

    /// <summary>Makes <paramref name="map"/> a camp that later tests of the fixture can take.</summary>
    public static void Release(Map map)
    {
        if (Find.Maps.Contains(map))
        {
            MoveToParent(map, NewParent(null));
            free.Add(map);
        }
    }

    /// <summary>Removes the current fixture's maps and their world objects from the game.</summary>
    public static void RemoveAll()
    {
        foreach (var map in maps.Where(Find.Maps.Contains))
        {
            var parent = map.Parent;
            Current.Game.DeinitAndRemoveMap(map, notifyPlayer: false);
            if (Find.WorldObjects.Contains(parent))
            {
                Find.WorldObjects.Remove(parent);
            }
        }
        maps.Clear();
        free.Clear();
        fixture = null;
    }

    /// <summary>
    /// Makes the pool the current fixture's, removing and failing on maps an earlier fixture left
    /// behind.
    /// </summary>
    public static void Claim()
    {
        var current = CurrentFixture();
        if (maps.Count > 0 && fixture != current)
        {
            var leftBy = fixture?.Name;
            RemoveAll();
            Test.Fail(
                $"{leftBy} left its extra maps behind: its [OneTimeTearDown] must call"
                    + $" {nameof(ExtraMapPool)}.{nameof(RemoveAll)}()."
            );
        }
        fixture = current;
    }

    private static ITestFixture? CurrentFixture()
    {
        for (var group = Test.Current; group != null; group = group.Parent)
        {
            if (group.TestCase is ITestFixture current)
            {
                return current;
            }
        }
        return null;
    }

    private static MapParent NewParent(string? settlementName)
    {
        MapParent parent;
        if (settlementName != null)
        {
            var settlement = (Settlement)
                WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
            settlement.Name = settlementName;
            parent = settlement;
        }
        else
        {
            parent = (MapParent)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Camp);
        }
        parent.SetFaction(Faction.OfPlayer);
        return parent;
    }

    /// <summary>Gives <paramref name="map"/> to <paramref name="parent"/>, on the map's tile.</summary>
    private static void MoveToParent(Map map, MapParent parent)
    {
        var oldParent = map.Parent;
        parent.Tile = oldParent.Tile;
        Find.WorldObjects.Add(parent);
        map.info.parent = parent;
        if (Find.WorldObjects.Contains(oldParent))
        {
            Find.WorldObjects.Remove(oldParent);
        }
    }

    /// <summary>
    /// A free tile a base can be built on that isn't mountainous: a small mountainous map can be
    /// solid rock, and generating it then logs an error.
    /// </summary>
    private static PlanetTile FreeTile()
    {
        for (var i = 0; i < Find.WorldGrid.TilesCount; i++)
        {
            var candidate = new PlanetTile(i, Find.WorldGrid.Surface);
            if (
                !Find.World.Impassable(candidate)
                && Find.WorldGrid[candidate].hilliness != Hilliness.Mountainous
                && !Find.WorldObjects.AnyWorldObjectAt(candidate)
                && Find.WorldGrid[candidate].PrimaryBiome.canBuildBase
                && !HasRoad(candidate)
            )
            {
                return candidate;
            }
        }
        Expect.IsTrue(false, "No free world tile for an extra map.");
        return default;
    }

    /// <summary>
    /// Whether a road crosses <paramref name="tile"/>. Road generation logs an error when a small
    /// map has no valid road exit.
    /// </summary>
    private static bool HasRoad(PlanetTile tile)
    {
        List<PlanetTile> neighbors = [];
        Find.WorldGrid.GetTileNeighbors(tile, neighbors);
        return neighbors.Any(n => Find.WorldGrid.GetRoadDef(tile, n) != null);
    }
}
