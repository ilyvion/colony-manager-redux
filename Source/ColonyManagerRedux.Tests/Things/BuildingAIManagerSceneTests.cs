// BuildingAIManagerSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>The AI manager's power draw and glow colour on a real map.</summary>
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

    [Test]
    public static void ChangingOneAIManagersColourLeavesOtherAIManagersAndTheDefAlone()
    {
        var def = DefDatabase<ThingDef>.GetNamed("CM_AIManager");
        var props = def.GetCompProperties<CompProperties_Glower>();
        var defColour = props.glowColor;
        try
        {
            using var scene = new ManagerScene();
            var changed = (Building_AIManager)
                scene.SpawnBuilding(def, scene.Cells(1, 1, offsetX: -12).First());
            var other = (Building_AIManager)
                scene.SpawnBuilding(def, scene.Cells(1, 1, offsetX: -8).First());
            changed.Powered = true;

            changed.PrimaryColour = Color.green;

            Expect.AreEqual(new ColorInt(0, 255, 0, 0), changed.Glower.GlowColor);
            Expect.AreEqual(defColour, other.Glower.GlowColor);
            Expect.AreEqual(defColour, props.glowColor);
        }
        finally
        {
            props.glowColor = defColour;
        }
    }
}
