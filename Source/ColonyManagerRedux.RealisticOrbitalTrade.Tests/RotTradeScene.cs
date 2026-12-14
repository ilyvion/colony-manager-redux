// RotTradeScene.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using ColonyManagerRedux.Tests;
using DevTools.Testing;
using RealisticOrbitalTrade.Quests;
using RotComponent = RealisticOrbitalTrade.RealisticOrbitalTradeGameComponent;
using RotQuestScriptDefOf = RealisticOrbitalTrade.QuestScriptDefOf;
using RotSettings = RealisticOrbitalTrade.Settings;
using RotStanding = RealisticOrbitalTrade.Standing;
using TradeAgreement = RealisticOrbitalTrade.TradeAgreement;
using TradeShipData = RealisticOrbitalTrade.TradeShipData;
using TradeShipExtensions = RealisticOrbitalTrade.TradeShipExtensions;

namespace ColonyManagerRedux.RealisticOrbitalTrade.Tests;

/// <summary>
/// A <see cref="TradeScene"/> with Realistic Orbital Trade active: its settings are pinned to
/// known values, and the trade agreements, quests, transport ships, letters and messages a test
/// leaves behind are undone in <see cref="Dispose"/>.
/// </summary>
internal sealed class RotTradeScene : IDisposable
{
    private readonly bool _useMinimumTradeThreshold = RotSettings._useMinimumTradeThreshold;
    private readonly bool _activeTradePausesDepartureTimer =
        RotSettings._activeTradePausesDepartureTimer;
    private readonly bool _deliverItemsViaDropPod = RotSettings._deliverItemsViaDropPod;
    private readonly RotStanding _standing = RotComponent.Current.Standing;
    private readonly HashSet<TradeAgreement> _agreementsBefore =
    [
        .. RotComponent.Current.ActiveTradeAgreements,
    ];
    private readonly HashSet<TransportShip> _transportShipsBefore =
    [
        .. Find.TransportShipManager.AllTransportShips,
    ];
    private readonly HashSet<Letter> _lettersBefore = [.. Find.LetterStack.LettersListForReading];

    public TradeScene Trade { get; }
    public ManagerJob_Trading Job => Trade.Job;

    public RotTradeScene()
    {
        Expect.IsNull(FindTradeQuest(), "An earlier test leaked a trade quest.");
        RotSettings._useMinimumTradeThreshold = false;
        RotSettings._activeTradePausesDepartureTimer = false;
        RotSettings._deliverItemsViaDropPod = false;
        Trade = new TradeScene();
    }

    public static TradeShipData DataOf(TradeShip ship) => TradeShipExtensions.GetData(ship);

    public static Quest? FindTradeQuest() =>
        Find.QuestManager.QuestsListForReading.FirstOrDefault(q =>
            q.root == RotQuestScriptDefOf.ROT_TradeShipTransportShip
        );

    public static void SetStanding(RotStanding standing) =>
        RotComponent.Current.Standing = standing;

    public static void RequireMinimumTradeValue(TradeShip ship, int value)
    {
        RotSettings._useMinimumTradeThreshold = true;
        DataOf(ship).minimumTradeThreshold = value;
    }

    public static TradeAgreement StartAgreement(TradeShip ship, Pawn negotiator) =>
        DataOf(ship).activeTradeAgreement = RotComponent.Current.StartTradeAgreement(
            ship,
            negotiator
        );

    public static void EndAgreement(TradeShip ship)
    {
        var agreement = DataOf(ship).activeTradeAgreement;
        Expect.IsNotNull(agreement, "The trade ship has no trade agreement.");
        RotComponent.Current.EndTradeAgreement(agreement!);
    }

    /// <summary>Loads what the colony bought onto a delivery shuttle and sends it.</summary>
    public static void SendDeliveryShuttle()
    {
        var delivery = FindTradeQuest()
            ?.PartsListForReading.OfType<QuestPart_DeliverBoughtItemsByShuttles>()
            .FirstOrDefault();
        Expect.IsNotNull(delivery, "The trade quest delivers nothing by shuttle.");
        delivery!.SendNextShuttle();
    }

    /// <summary>How much the job wants to sell to <paramref name="ship"/>; negative when buying.</summary>
    public int DesiredCount(TradeShip ship) =>
        Job.ComputeDesiredTrade(ship, Trade.Negotiator).Sum(t => t.SignedCount);

    public void DoTrade(TradeMode mode)
    {
        Job.Mode = mode;
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, Trade.Console);
        ((JobDriver_Trading)job.MakeDriver(Trade.Negotiator)).DoTrade();
    }

    public int OnMap(ThingDef def) =>
        Trade.Map.listerThings.ThingsOfDef(def).Sum(t => t.stackCount);

    public void Dispose()
    {
        try
        {
            TradeShipData.tradeAgreementForQuest = null;
            foreach (var quest in Find.QuestManager.QuestsListForReading.ToList())
            {
                if (quest.root != RotQuestScriptDefOf.ROT_TradeShipTransportShip)
                {
                    continue;
                }
                if (quest.State == QuestState.Ongoing)
                {
                    quest.End(QuestEndOutcome.Unknown, sendLetter: false);
                }
                Find.QuestManager.Remove(quest);
            }
            foreach (
                var agreement in RotComponent
                    .Current.ActiveTradeAgreements.Where(a => !_agreementsBefore.Contains(a))
                    .ToList()
            )
            {
                RotComponent.Current.EndTradeAgreement(agreement);
            }
            foreach (
                var ship in Find
                    .TransportShipManager.AllTransportShips.Where(s =>
                        !_transportShipsBefore.Contains(s)
                    )
                    .ToList()
            )
            {
                if (!ship.Disposed)
                {
                    ship.Dispose();
                }
            }
            foreach (
                var letter in Find
                    .LetterStack.LettersListForReading.Where(l => !_lettersBefore.Contains(l))
                    .ToList()
            )
            {
                Find.LetterStack.RemoveLetter(letter);
            }
            Messages.Clear();
            RotSettings._useMinimumTradeThreshold = _useMinimumTradeThreshold;
            RotSettings._activeTradePausesDepartureTimer = _activeTradePausesDepartureTimer;
            RotSettings._deliverItemsViaDropPod = _deliverItemsViaDropPod;
            RotComponent.Current.Standing = _standing;
        }
        finally
        {
            Trade.Dispose();
        }
    }
}
