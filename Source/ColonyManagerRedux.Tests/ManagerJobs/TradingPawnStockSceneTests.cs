// TradingPawnStockSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Which pawns count as colony stock for trading: the colony's own animals, prisoners and slaves,
/// and nobody else on the map.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TradingPawnStockSceneTests
{
    private static PawnKindDef Muffalo => PawnKindDefOf.Muffalo;

    private static Pawn SpawnPawn(
        TradeScene scene,
        PawnKindDef kind,
        int slot,
        Faction? faction = null
    ) =>
        scene.Scene.SpawnAnimal(
            kind,
            scene.Scene.Cells(1, 1, 40 + (slot * 2), 14).First(),
            faction
        );

    private static Faction Visitors =>
        Find.FactionManager.AllFactionsListForReading.First(f =>
            f.def.humanlikeFaction && !f.IsPlayer && !f.Hidden && !f.HostileTo(Faction.OfPlayer)
        );

    /// <summary>Makes <paramref name="pawn"/> a quest guest whose home is another faction.</summary>
    private static void MakeQuestGuest(Pawn pawn)
    {
        var quest = Quest.MakeRaw();
        quest.name = "Trading test guest";
        // Ending a quest reads its root.
        quest.root = DefDatabase<QuestScriptDef>.AllDefsListForReading[0];
        quest.AddPart(
            new QuestPart_ExtraFaction
            {
                extraFaction = new ExtraFaction(Visitors, ExtraFactionType.HomeFaction),
                affectedPawns = [pawn],
            }
        );
        quest.SetInitiallyAccepted();
        Find.QuestManager.Add(quest);
        Expect.IsTrue(pawn.IsGuest(), "The animal did not become a guest.");
    }

    [Test]
    public static void OnlyTheColonysOwnAnimalsCountAsStock()
    {
        using var scene = new TradeScene();
        _ = SpawnPawn(scene, Muffalo, 0, Faction.OfPlayer);
        _ = SpawnPawn(scene, Muffalo, 1, Faction.OfPlayer);
        _ = SpawnPawn(scene, Muffalo, 2);
        _ = SpawnPawn(scene, Muffalo, 3, Visitors);
        MakeQuestGuest(SpawnPawn(scene, Muffalo, 4, Faction.OfPlayer));

        Expect.AreEqual(2, scene.Job.ComputeColonyStock(Muffalo.race));
        ManagerJobLivestockSceneTests.InvalidateCaches(scene.Scene.Manager);
        Expect.AreEqual(
            Muffalo.GetTame(scene.Map, includeGuests: false).Count(),
            scene.Job.ComputeColonyStock(Muffalo.race),
            "Trading and livestock disagree on how many animals the colony has."
        );
    }

    [Test]
    public static void AnAnimalThatLeavesTheMapStopsCountingAtOnce()
    {
        using var scene = new TradeScene();
        var sold = SpawnPawn(scene, Muffalo, 0, Faction.OfPlayer);
        _ = SpawnPawn(scene, Muffalo, 1, Faction.OfPlayer);
        Expect.AreEqual(2, scene.Job.ComputeColonyStock(Muffalo.race));

        sold.DeSpawn();

        Expect.AreEqual(1, scene.Job.ComputeColonyStock(Muffalo.race));
    }

    [Test]
    public static void WildAnimalsDoNotAddToTheSurplusSold()
    {
        using var scene = new TradeScene();
        for (var i = 0; i < 3; i++)
        {
            _ = SpawnPawn(scene, Muffalo, i, Faction.OfPlayer);
            _ = SpawnPawn(scene, Muffalo, i + 3);
        }
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        var entry = scene.WantToSell(Muffalo.race, 3);

        Expect.IsEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));

        entry.Count = 2;
        Expect.AreEqual(
            1,
            scene.Job.ComputeDesiredTrade(ship, scene.Negotiator).Sum(t => t.SignedCount)
        );
    }

    [Test]
    public static void WildAnimalsDoNotSuppressBuying()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 5000);
        _ = SpawnPawn(scene, Muffalo, 0);
        _ = SpawnPawn(scene, Muffalo, 1);
        var ship = scene.AddTradeShip(
            PawnGenerator.GeneratePawn(Muffalo),
            PawnGenerator.GeneratePawn(Muffalo)
        );
        _ = scene.WantToBuy(Muffalo.race, 2);

        Expect.AreEqual(
            -2,
            scene.Job.ComputeDesiredTrade(ship, scene.Negotiator).Sum(t => t.SignedCount)
        );
    }

    [Test]
    public static void PrisonersCountAsStockButColonistsAndVisitorsDoNot()
    {
        using var scene = new TradeScene();
        _ = SpawnPawn(scene, PawnKindDefOf.Villager, 0, Visitors);
        Expect.AreEqual(0, scene.Job.ComputeColonyStock(ThingDefOf.Human));

        var prisoner = SpawnPawn(scene, PawnKindDefOf.Villager, 1, Visitors);
        prisoner.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);

        Expect.AreEqual(1, scene.Job.ComputeColonyStock(ThingDefOf.Human));
    }

    [Test]
    [LoadIfIdeologyActive]
    public static void SlavesCountAsStock()
    {
        using var scene = new TradeScene();
        var slave = SpawnPawn(scene, PawnKindDefOf.Villager, 0, Visitors);
        slave.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Slave);

        Expect.AreEqual(1, scene.Job.ComputeColonyStock(ThingDefOf.Human));
    }
}
