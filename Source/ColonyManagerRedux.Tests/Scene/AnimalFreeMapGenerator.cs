// AnimalFreeMapGenerator.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimWorld.Planet;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Generates <see cref="MapGeneratorDefOf.Encounter"/> maps without <see cref="GenStep_Animals"/>,
/// which logs a warning when it finds no good spawn cell on a small map.
/// </summary>
internal static class AnimalFreeMapGenerator
{
    public static Map Generate(IntVec3 size, MapParent parent)
    {
        var generator = MapGeneratorDefOf.Encounter;
        var genSteps = generator.genSteps;
        generator.genSteps = [.. genSteps.Where(g => g.genStep is not GenStep_Animals)];
        try
        {
            return MapGenerator.GenerateMap(size, parent, generator);
        }
        finally
        {
            generator.genSteps = genSteps;
        }
    }
}
