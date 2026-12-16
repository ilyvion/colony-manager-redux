// BuildingAIManagerSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>The AI manager's power draw when it ticks on a real map.</summary>
[TestFixture(TestType.Playing)]
internal sealed class BuildingAIManagerSceneTests
{
    [Test]
    public static void OffTicksLeaveTheLastDecidedPowerDraw()
    {
        using var scene = new ManagerScene();
        var tickManager = Find.TickManager;
        scene.Set(
            () => tickManager.TicksGame,
            tickManager.DebugSetTicksGame,
            (tickManager.TicksGame / 250 * 250) + 251
        );
        var aiManager = (Building_AIManager)
            scene.SpawnBuilding(
                DefDatabase<ThingDef>.GetNamed("CM_AIManager"),
                scene.Cells(2, 2, offsetX: -12).First()
            );
        aiManager.PowerTrader.PowerOn = true;
        var fullPower = -aiManager.PowerTrader.Props.PowerConsumption;
        aiManager.PowerTrader.PowerOutput = fullPower;

        aiManager.DoTick();

        Expect.AreEqual(fullPower, aiManager.PowerTrader.PowerOutput);
    }
}
