// CompGlowerAIManagerSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>The AI manager's glower following and saving its lit state.</summary>
[TestFixture(TestType.Playing)]
internal sealed class CompGlowerAIManagerSceneTests
{
    [Test]
    public static void GlowFollowsIsLit()
    {
        using var scene = new ManagerScene();
        var glower = SpawnAIManager(scene).Glower;
        Expect.IsFalse(glower.Glows, "A freshly spawned AI manager doesn't glow.");

        glower.IsLit = true;
        Expect.IsTrue(glower.Glows, "Setting IsLit lights the glower.");

        glower.IsLit = false;
        Expect.IsFalse(glower.Glows, "Clearing IsLit turns the glower off.");
    }

    [Test]
    public static void IsLitSurvivesASaveRoundTrip()
    {
        using var scene = new ManagerScene();
        var glower = SpawnAIManager(scene).Glower;
        glower.IsLit = true;
        var loaded = new CompGlowerAIManager();

        ScribeRoundTrip.Run(new CompHarness(glower), new CompHarness(loaded));

        Expect.IsTrue(loaded.IsLit);
    }

    private static Building_AIManager SpawnAIManager(ManagerScene scene) =>
        (Building_AIManager)
            scene.SpawnBuilding(
                DefDatabase<ThingDef>.GetNamed("CM_AIManager"),
                scene.Cells(2, 2, offsetX: -12).First()
            );

    private sealed class CompHarness(ThingComp comp) : IExposable
    {
        public void ExposeData() => comp.PostExposeData();
    }
}
