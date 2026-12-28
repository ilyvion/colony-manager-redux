// JobDriverTradingSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using Verse.AI;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="JobDriver_Trading"/>'s trade set-up, commit and logging against a real trade
/// session with an orbital trader.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class JobDriverTradingSceneTests
{
    private static JobDriver_Trading DriverFor(TradeScene scene)
    {
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, scene.Console);
        return (JobDriver_Trading)job.MakeDriver(scene.Negotiator);
    }

    private static int Held(TradeShip ship, ThingDef def) =>
        ship.Goods.Where(t => t.def == def).Sum(t => t.stackCount);

    private static int OnMap(TradeScene scene, ThingDef def) =>
        scene.Map.listerThings.ThingsOfDef(def).Sum(t => t.stackCount);

    private static Tradeable TradeableFor(ThingDef def) =>
        TradeSession.deal.AllTradeables.First(t => t.ThingDef == def);

    private static bool MentionsDef(ManagerLog log, ThingDef def) =>
        log.Details.Any(d => d.Text.Contains(def.LabelCap, StringComparison.Ordinal));

    // What a translation reads before the argument that follows the given ones, e.g. a price.
    private static string TextBefore(string key, params NamedArgument[] args)
    {
        const char Sentinel = '\u0001';
        return key.Translate([.. args, Sentinel.ToString()]).ToString().Split(Sentinel)[0];
    }

    private static bool EndsWith(ManagerLog log, string key) =>
        log.Details.Last().Text.StartsWith(TextBefore(key), StringComparison.Ordinal);

    private static Toil NegotiationToil(List<Toil> toils) => toils[^2];

    private static bool AnyEndConditionFails(Toil toil) =>
        toil.endConditions.Any(c => c() == JobCondition.Incompletable);

    // Negotiation

    [Test]
    public static void TradingAtAConsoleNegotiatesForAWhileBeforeTrading()
    {
        using var scene = new TradeScene();

        var toils = DriverFor(scene).MakeNewToils().ToList();

        Expect.AreEqual(3, toils.Count);
        var negotiate = NegotiationToil(toils);
        Expect.AreEqual(ToilCompleteMode.Delay, negotiate.defaultCompleteMode);
        Expect.AreEqual(JobDriver_Trading.NegotiationTicks, negotiate.defaultDuration);
        Expect.AreEqual(ToilCompleteMode.Instant, toils[^1].defaultCompleteMode);
        negotiate.actor = scene.Negotiator;
        Expect.IsFalse(
            AnyEndConditionFails(negotiate),
            "Negotiating at a console requires being next to it."
        );
    }

    [Test]
    public static void TradingWithAVisitorNegotiatesForAWhileAndStopsIfTheyWalkAway()
    {
        using var scene = new TradeScene();
        var trader = scene.AddCaravanTrader(false);
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, trader);
        var driver = (JobDriver_Trading)job.MakeDriver(scene.Negotiator);

        var toils = driver.MakeNewToils().ToList();

        Expect.AreEqual(3, toils.Count);
        var negotiate = NegotiationToil(toils);
        Expect.AreEqual(ToilCompleteMode.Delay, negotiate.defaultCompleteMode);
        Expect.AreEqual(JobDriver_Trading.NegotiationTicks, negotiate.defaultDuration);
        Expect.IsFalse(
            scene.Negotiator.CanReachImmediate(trader, PathEndMode.Touch),
            "The scene placed the negotiator next to the trader."
        );
        // Fail conditions read the toil's actor and its current job, as set by a running job.
        negotiate.actor = scene.Negotiator;
        scene.Negotiator.jobs.curJob = job;
        try
        {
            Expect.IsTrue(
                AnyEndConditionFails(negotiate),
                "Negotiation carries on with a trader who is no longer next to the negotiator."
            );
        }
        finally
        {
            scene.Negotiator.jobs.curJob = null;
        }
    }

    [Test]
    public static void TradingWithAVisitorHoldsThemStillWhileNegotiating()
    {
        using var scene = new TradeScene();
        var trader = scene.AddCaravanTrader(false);
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, trader);
        var driver = (JobDriver_Trading)job.MakeDriver(scene.Negotiator);
        var negotiate = NegotiationToil([.. driver.MakeNewToils()]);
        negotiate.actor = scene.Negotiator;
        scene.Negotiator.jobs.curJob = job;
        try
        {
            negotiate.initAction();

            Expect.IsTrue(
                trader.CurJob?.def == JobDefOf.Wait_MaintainPosture,
                $"The trader is doing {trader.CurJob?.def?.defName ?? "nothing"} instead of waiting."
            );
            Expect.AreEqual(JobDriver_Trading.NegotiationTicks, trader.CurJob!.expiryInterval);
        }
        finally
        {
            scene.Negotiator.jobs.curJob = null;
        }
    }

    [Test]
    public static void NegotiationThatStopsEarlyLetsTheVisitorGoBackToWhatTheyWereDoing()
    {
        using var scene = new TradeScene();
        var trader = scene.AddCaravanTrader(false);
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, trader);
        var driver = (JobDriver_Trading)job.MakeDriver(scene.Negotiator);
        var negotiate = NegotiationToil([.. driver.MakeNewToils()]);
        negotiate.actor = scene.Negotiator;
        scene.Negotiator.jobs.curJob = job;
        try
        {
            negotiate.initAction();
            foreach (var finishAction in negotiate.finishActions)
            {
                finishAction();
            }

            Expect.IsFalse(
                trader.CurJob?.def == JobDefOf.Wait_MaintainPosture,
                "The trader is still waiting after the negotiation stopped."
            );
        }
        finally
        {
            scene.Negotiator.jobs.curJob = null;
        }
    }

    // Auto-trade

    [Test]
    public static void AutoTradeBuysWhatTheJobWantsAndLogsIt()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(200, Held(ship, ThingDefOf.Steel));
        Expect.IsTrue(OnMap(scene, ThingDefOf.Silver) < 2000, "The colony paid nothing.");
        Expect.IsTrue(scene.Job.IsSuppressed(ship));
        Expect.IsFalse(TradeSession.Active);

        var log = scene.Scene.NewLogs.Single();
        Expect.IsTrue(
            MentionsDef(log, ThingDefOf.Steel),
            "The log does not mention the steel bought."
        );
        Expect.IsFalse(
            MentionsDef(log, ThingDefOf.Silver),
            "The log lists the silver paid as if it were a bought item."
        );
        Expect.IsTrue(log.IsForJob(scene.Job));
        Expect.IsTrue(
            EndsWith(log, "ColonyManagerRedux.Trading.Logs.TotalSpent"),
            "The log does not end with the silver spent."
        );
    }

    [Test]
    public static void AutoTradeThatEarnsMoreThanItSpendsLogsTheSilverEarned()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.StockColony(ThingDefOf.Steel, 500);
        _ = scene.AddTradeShip((ThingDefOf.ComponentIndustrial, 30), (ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 0);
        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 1);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Messages.Clear();
        var log = scene.Scene.NewLogs.Single();
        Expect.IsTrue(
            MentionsDef(log, ThingDefOf.ComponentIndustrial),
            "The log does not mention the component bought."
        );
        Expect.IsTrue(
            EndsWith(log, "ColonyManagerRedux.Trading.Logs.TotalEarned"),
            "The log does not end with the silver earned."
        );
    }

    [Test]
    public static void AutoTradeAnnouncesItsTotalsInASingleLineMessage()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.AutoTrade;
        var messagesBefore = Messages.liveMessages.Count;

        DriverFor(scene).DoTrade();

        try
        {
            Expect.AreEqual(messagesBefore + 1, Messages.liveMessages.Count);
            var message = Messages.liveMessages[^1];
            Expect.IsFalse(
                message.text.Contains('\n', StringComparison.Ordinal),
                "The message spans several lines."
            );
            Expect.IsTrue(
                message.text.Contains("100", StringComparison.Ordinal),
                "The message does not mention how many items were bought."
            );
            Expect.IsFalse(
                message.text.Contains(ThingDefOf.Silver.LabelCap, StringComparison.Ordinal),
                "The message lists the silver paid as if it were a bought item."
            );
        }
        finally
        {
            Messages.Clear();
        }
    }

    [Test]
    public static void AutoTradeSendsNoLetterWhenTheLetterOptionIsOff()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.AutoTrade;
        scene.Job.SendAutoTradeLetter = false;
        var lettersBefore = Find.LetterStack.LettersListForReading.Count;

        DriverFor(scene).DoTrade();

        Messages.Clear();
        Expect.AreEqual(lettersBefore, Find.LetterStack.LettersListForReading.Count);
    }

    [Test]
    public static void AutoTradeSendsAnItemizedLetterWhenTheLetterOptionIsOn()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.StockColony(ThingDefOf.Steel, 500);
        _ = scene.AddTradeShip((ThingDefOf.ComponentIndustrial, 30), (ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 0);
        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 10);
        scene.Job.Mode = TradeMode.AutoTrade;
        scene.Job.SendAutoTradeLetter = true;
        var lettersBefore = Find.LetterStack.LettersListForReading.Count;

        DriverFor(scene).DoTrade();

        Messages.Clear();
        var letters = Find.LetterStack.LettersListForReading;
        Expect.AreEqual(lettersBefore + 1, letters.Count);
        var letter = (ChoiceLetter)letters[^1];
        try
        {
            string text = letter.Text;
            Expect.IsTrue(
                text.Contains(ThingDefOf.Steel.LabelCap, StringComparison.Ordinal),
                "The letter does not list the steel sold."
            );
            Expect.IsTrue(
                text.Contains(ThingDefOf.ComponentIndustrial.LabelCap, StringComparison.Ordinal),
                "The letter does not list the components bought."
            );
            Expect.IsFalse(
                text.Contains(ThingDefOf.Silver.LabelCap, StringComparison.Ordinal),
                "The letter lists the silver exchanged as if it were a traded item."
            );
        }
        finally
        {
            Find.LetterStack.RemoveLetter(letter);
        }
    }

    [Test]
    public static void AutoTradeWithAnOrbitalTraderIsWrappedByTheOrbitalTradeIntegration()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Messages.Clear();
        Expect.AreEqual(2, integration.Calls.Count);
        Expect.AreEqual(("Begin", 300), integration.Calls.FirstOrDefault());
        Expect.AreEqual(("End", 200), integration.Calls.LastOrDefault());
    }

    [Test]
    public static void AutoTradeWhoseGoodsAreDeliveredLaterIsReportedAsAgreed()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration { DeliversLater = true };
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.AutoTrade;
        scene.Job.SendAutoTradeLetter = true;
        // Only so many messages are kept, so earlier ones could hide the new one.
        Messages.Clear();
        var lettersBefore = Find.LetterStack.LettersListForReading.Count;

        DriverFor(scene).DoTrade();

        var letters = Find.LetterStack.LettersListForReading;
        var letter = letters.Count > lettersBefore ? (ChoiceLetter)letters[^1] : null;
        try
        {
            var log = scene.Scene.NewLogs.Single();
            Expect.AreEqual(
                "ColonyManagerRedux.Trading.Logs.TradeAgreedWith"
                    .Translate(ship.TraderName)
                    .ToString(),
                log.LogLabel
            );
            var agreedToBuy = TextBefore(
                "ColonyManagerRedux.Trading.Logs.AgreedToBuy",
                100,
                ThingDefOf.Steel.LabelCap
            );
            Expect.IsTrue(
                log.Details.Any(d => d.Text.StartsWith(agreedToBuy, StringComparison.Ordinal)),
                "The log does not say the steel was agreed to be bought."
            );
            Expect.IsTrue(
                EndsWith(log, "ColonyManagerRedux.Trading.Logs.AgreedTotalSpent"),
                "The log does not end with the silver that will be spent."
            );

            Expect.AreEqual(1, Messages.liveMessages.Count);
            var agreedMessage = TextBefore(
                "ColonyManagerRedux.Trading.Messages.AutoTradeAgreedBought",
                scene.Negotiator.LabelShortCap,
                ship.TraderName,
                100
            );
            Expect.IsTrue(
                Messages.liveMessages[^1].text.StartsWith(agreedMessage, StringComparison.Ordinal),
                "The message does not say the trade was agreed."
            );

            Expect.IsNotNull(letter);
            Expect.IsTrue(
                letter
                    ?.Text.ToString()
                    .Contains(
                        "ColonyManagerRedux.Trading.Letters.AutoTradeAgreed.Bought".Translate(),
                        StringComparison.Ordinal
                    )
                    ?? false,
                "The letter does not list the steel as being bought."
            );
        }
        finally
        {
            Messages.Clear();
            if (letter != null)
            {
                Find.LetterStack.RemoveLetter(letter);
            }
        }
    }

    [Test]
    public static void AutoTradeSellsTheSurplusToTheTrader()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 200);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 50);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(150, Held(ship, ThingDefOf.Steel));
        Expect.AreEqual(50, OnMap(scene, ThingDefOf.Steel));
        Expect.IsTrue(Held(ship, ThingDefOf.Silver) < 5000, "The trader paid nothing.");
        Expect.IsTrue(
            MentionsDef(scene.Scene.NewLogs.Single(), ThingDefOf.Steel),
            "The log does not mention the steel sold."
        );
    }

    [Test]
    public static void AutoTradeOnlySellsTheSurplusWithinTradeBeaconRange()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 100);
        _ = scene.Scene.SpawnThing(ThingDefOf.Steel, scene.Scene.Cells(1, 1, 45, 20).First(), 75);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 0);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(100, Held(ship, ThingDefOf.Steel));
        Expect.AreEqual(75, OnMap(scene, ThingDefOf.Steel));
    }

    // Things are claimed for sale in the order they were made, so each test makes the things that
    // must not be sold first.

    [Test]
    public static void AutoTradeOnlySellsThingsInTheStockArea()
    {
        using var scene = new TradeScene();
        var outside = scene.StockColony(ThingDefOf.Steel, 75);
        var inside = scene.StockColony(ThingDefOf.Steel, 60);
        scene.Job.StockArea = scene.Scene.AddArea("CMRTest-stock", [inside.Position]);
        var firstShip = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 20);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(40, Held(firstShip, ThingDefOf.Steel));
        Expect.AreEqual(75, outside.stackCount);
        Expect.AreEqual(20, scene.Job.ComputeColonyStock(ThingDefOf.Steel));

        var secondShip = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        DriverFor(scene).DoTrade();

        Expect.AreEqual(
            0,
            Held(secondShip, ThingDefOf.Steel),
            "The surplus already sold was sold again."
        );
    }

    [Test]
    public static void AutoTradeDoesNotSellForbiddenThings()
    {
        using var scene = new TradeScene();
        var forbidden = scene.StockColony(ThingDefOf.Steel, 75);
        forbidden.SetForbidden(true, warnOnFail: false);
        _ = scene.StockColony(ThingDefOf.Steel, 60);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 20);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(40, Held(ship, ThingDefOf.Steel));
        Expect.AreEqual(75, forbidden.stackCount);
        Expect.AreEqual(20, scene.Job.ComputeColonyStock(ThingDefOf.Steel));
    }

    [Test]
    public static void AutoTradeDoesNotSpendForbiddenSilver()
    {
        using var scene = new TradeScene();
        List<Thing> forbidden = [];
        for (var i = 0; i < 4; i++)
        {
            var stack = scene.StockColony(ThingDefOf.Silver, 500);
            stack.SetForbidden(true, warnOnFail: false);
            forbidden.Add(stack);
        }
        _ = scene.StockColony(ThingDefOf.Silver, 100);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 1000));
        _ = scene.WantToBuy(ThingDefOf.Steel, 1000);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.IsTrue(Held(ship, ThingDefOf.Steel) < 1000, "Nothing was bought.");
        Expect.IsTrue(OnMap(scene, ThingDefOf.Silver) < 2100, "The colony paid nothing.");
        Expect.IsTrue(
            forbidden.All(s => s.Spawned && s.stackCount == 500),
            "Forbidden silver was spent."
        );
    }

    [Test]
    public static void ThereIsNoTradeWhenAllATraderCanReachIsOutsideTheStockArea()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 75);
        var outOfBeaconRange = scene.Scene.SpawnThing(
            ThingDefOf.Steel,
            scene.Scene.Cells(1, 1, 45, 20).First(),
            60
        );
        scene.Job.StockArea = scene.Scene.AddArea("CMRTest-stock", [outOfBeaconRange.Position]);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 20);

        Expect.IsEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));
    }

    // Nothing to trade

    private static void Trade(TradeScene scene, Thing target)
    {
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, target);
        ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();
    }

    // Trades with the target and expects nothing to come of it but a message saying so.
    private static void ExpectOnlyToldThereWasNothingToTrade(
        TradeScene scene,
        Thing target,
        string traderName
    )
    {
        // Only so many messages are kept, so earlier ones could hide the new one.
        Messages.Clear();
        var lettersBefore = Find.LetterStack.LettersListForReading.Count;
        try
        {
            Trade(scene, target);

            Expect.AreEqual(1, Messages.liveMessages.Count);
            Expect.AreEqual(
                "ColonyManagerRedux.Trading.Messages.NothingToTrade"
                    .Translate(scene.Negotiator.LabelShortCap, traderName)
                    .ToString(),
                Messages.liveMessages[^1].text
            );
        }
        finally
        {
            Messages.Clear();
        }
        Expect.IsFalse(TradeSession.Active);
        Expect.IsNull(Find.WindowStack.WindowOfType<Dialog_Trade>());
        Expect.IsEmpty(scene.Scene.NewLogs);
        Expect.AreEqual(lettersBefore, Find.LetterStack.LettersListForReading.Count);
    }

    [TestCase(TradeMode.AutoTrade)]
    [TestCase(TradeMode.PreTrade)]
    public static void OrbitalTraderWithNothingToTradeIsReportedAndNotCalledAgain(TradeMode mode)
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var ship = scene.AddTradeShip((ThingDefOf.WoodLog, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = mode;
        scene.Job.SendAutoTradeLetter = true;

        ExpectOnlyToldThereWasNothingToTrade(scene, scene.Console, ship.TraderName);

        Expect.IsTrue(scene.Job.IsSuppressed(ship));
        Expect.IsEmpty(integration.Calls);
    }

    [TestCase(TradeMode.AutoTrade)]
    [TestCase(TradeMode.PreTrade)]
    public static void VisitingTraderWithNothingToTradeIsReportedAndNotApproachedAgain(
        TradeMode mode
    )
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var trader = scene.AddCaravanTrader(travelling: false, (ThingDefOf.Cloth, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = mode;
        scene.Job.SendAutoTradeLetter = true;

        ExpectOnlyToldThereWasNothingToTrade(scene, trader, trader.TraderName);

        Expect.IsTrue(scene.Job.IsSuppressed(trader));
    }

    [Test]
    public static void AutoTradeTheColonyCannotAffordAnyOfIsReportedAsNothingToTrade()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1);
        var ship = scene.AddTradeShip((ThingDefOf.ComponentIndustrial, 10));
        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 10);
        scene.Job.Mode = TradeMode.AutoTrade;
        Expect.IsNotEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));

        ExpectOnlyToldThereWasNothingToTrade(scene, scene.Console, ship.TraderName);

        Expect.IsTrue(scene.Job.IsSuppressed(ship));
    }

    [Test]
    public static void OrbitalTradersAreCalledInTurnEvenWhenOnlyALaterOneHasATrade()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var first = scene.AddTradeShip((ThingDefOf.WoodLog, 300));
        var second = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.AutoTrade;

        Trade(scene, scene.Console);

        Expect.IsTrue(scene.Job.IsSuppressed(first));
        Expect.IsFalse(scene.Job.IsSuppressed(second));

        Trade(scene, scene.Console);

        Messages.Clear();
        Expect.IsTrue(scene.Job.IsSuppressed(second));
        Expect.AreEqual(200, Held(second, ThingDefOf.Steel));
    }

    [Test]
    public static void OrbitalTraderOfAKindThatNeverSellsWhatIsWantedIsPassedOver()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var pirate = scene.AddTradeShipOfKind("Orbital_PirateMerchant", (ThingDefOf.Chemfuel, 50));
        var bulk = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.AutoTrade;

        Trade(scene, scene.Console);

        Messages.Clear();
        Expect.IsFalse(scene.Job.IsSuppressed(pirate));
        Expect.IsTrue(scene.Job.IsSuppressed(bulk));
        Expect.AreEqual(200, Held(bulk, ThingDefOf.Steel));
    }

    [Test]
    public static void JobWithoutEntriesEngagesNoTrader()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        var trader = scene.AddCaravanTrader(travelling: false, (ThingDefOf.Steel, 300));
        Messages.Clear();

        Trade(scene, scene.Console);
        Trade(scene, trader);

        Expect.IsEmpty(Messages.liveMessages);
        Expect.IsEmpty(scene.Scene.NewLogs);
        Expect.IsFalse(scene.Job.IsSuppressed(ship));
        Expect.IsFalse(scene.Job.IsSuppressed(trader));
    }

    // Pre-trade

    [Test]
    public static void PreTradeOpensTheDialogWithTheDesiredTradeFilledIn()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.PreTrade;

        DriverFor(scene).DoTrade();

        Expect.IsTrue(TradeSession.Active);
        Expect.ReferencesAreEqual(ship, TradeSession.trader);
        Expect.IsNotNull(Find.WindowStack.WindowOfType<Dialog_Trade>());
        // Buying is a positive transfer count.
        Expect.AreEqual(100, TradeableFor(ThingDefOf.Steel).CountToTransfer);
        Expect.IsTrue(scene.Job.IsSuppressed(ship));
        Expect.AreEqual(
            300,
            Held(ship, ThingDefOf.Steel),
            "Nothing should execute until the player accepts."
        );
        Expect.IsEmpty(scene.Scene.NewLogs);
    }

    [Test]
    public static void PreTradeOpensCommsWithoutTheAutoTradeIntegration()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.PreTrade;

        DriverFor(scene).DoTrade();

        Expect.ReferencesAreEqual(ship, TradeSession.trader);
        Expect.IsEmpty(integration.Calls);
    }

    // Stands in for another mod's patch that makes the given orbital traders refuse comms.
    private sealed class RefusedComms : IDisposable
    {
        private static readonly HashSet<TradeShip> Refusing = [];
        private readonly Harmony _harmony = new("ColonyManagerRedux.Tests.RefusedComms");

        public RefusedComms(params TradeShip[] ships)
        {
            Refusing.UnionWith(ships);
            _ = _harmony.Patch(
                AccessTools.Method(typeof(TradeShip), nameof(TradeShip.TryOpenComms))!,
                prefix: new HarmonyMethod(typeof(RefusedComms), nameof(Prefix))
            );
        }

        private static bool Prefix(TradeShip __instance) => !Refusing.Contains(__instance);

        public void Dispose()
        {
            _harmony.UnpatchAll(_harmony.Id);
            Refusing.Clear();
        }
    }

    [Test]
    public static void PreTradeWithATraderThatRefusesCommsWaitsTheRetryTimeBeforeCallingItAgain()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.PreTrade;
        scene.SetRefusedCommsRetryHours(3);

        using (new RefusedComms(ship))
        {
            DriverFor(scene).DoTrade();
        }

        Expect.IsNull(Find.WindowStack.WindowOfType<Dialog_Trade>());
        Expect.IsFalse(scene.Job.IsSuppressed(ship), "The refusal may be temporary.");
        Expect.IsTrue(scene.Job.IsRefusingComms(ship));
        Expect.IsFalse(scene.Job.CandidateTradeShips().Contains(ship));

        scene.SkipTicks((3 * GenDate.TicksPerHour) - 1);
        Expect.IsFalse(scene.Job.CandidateTradeShips().Contains(ship));

        scene.SkipTicks(1);
        Expect.IsTrue(scene.Job.CandidateTradeShips().Contains(ship));
        DriverFor(scene).DoTrade();
        Expect.ReferencesAreEqual(ship, TradeSession.trader);
        Expect.IsTrue(scene.Job.IsSuppressed(ship));
    }

    [Test]
    public static void PreTradeCallsTheNextTraderWhileAnEarlierOneRefusesComms()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var refusing = scene.AddTradeShip((ThingDefOf.Steel, 300));
        var next = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.PreTrade;
        scene.SetRefusedCommsRetryHours(1);
        using var refusal = new RefusedComms(refusing);

        DriverFor(scene).DoTrade();

        Expect.IsTrue(scene.Job.IsRefusingComms(refusing));
        Expect.IsFalse(scene.Job.IsRefusingComms(next));

        DriverFor(scene).DoTrade();

        Expect.ReferencesAreEqual(next, TradeSession.trader);
        Expect.IsTrue(scene.Job.IsSuppressed(next));
        Expect.IsFalse(scene.Job.IsSuppressed(refusing));
    }

    [Test]
    public static void PreTradeFillsSellsInAsNegativeTransferCounts()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 200);
        _ = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 50);
        scene.Job.Mode = TradeMode.PreTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(-150, TradeableFor(ThingDefOf.Steel).CountToTransfer);
    }

    [Test]
    public static void PreTradeWithADepartedTraderEngagesNothingAndDoesNotSuppress()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.PreTrade;
        ship.Depart();

        DriverFor(scene).DoTrade();

        Expect.IsFalse(TradeSession.Active);
        Expect.IsNull(Find.WindowStack.WindowOfType<Dialog_Trade>());
        Expect.IsFalse(scene.Job.IsSuppressed(ship));
    }

    [Test]
    public static void AcceptingThePreTradeDealExecutesItAndKeepsTheTraderSuppressed()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.PreTrade;

        DriverFor(scene).DoTrade();
        // The dialog's Accept button executes the deal and closes the session.
        Expect.IsTrue(TradeSession.deal.TryExecute(out var actuallyTraded));
        TradeSession.Close();

        Expect.IsTrue(actuallyTraded);
        Expect.AreEqual(200, Held(ship, ThingDefOf.Steel));
        Expect.IsTrue(OnMap(scene, ThingDefOf.Silver) < 2000, "The colony paid nothing.");
        Expect.IsTrue(scene.Job.IsSuppressed(ship));
    }

    // Overlapping entries

    [TestCase(100, 100, 100)]
    [TestCase(100, 120, 100)]
    [TestCase(120, 100, 100)]
    public static void OverlappingSellEntriesSellDownToTheLowestThreshold(
        int firstKeep,
        int secondKeep,
        int expectedLeft
    )
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 150);
        _ = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, firstKeep);
        _ = scene.WantToSell(ThingDefOf.Steel, secondKeep);

        scene.Job.Mode = TradeMode.AutoTrade;
        DriverFor(scene).DoTrade();

        Expect.AreEqual(expectedLeft, OnMap(scene, ThingDefOf.Steel));
    }

    [Test]
    public static void ACategorySellEntryDeductsWhatAnItemEntryAlreadySells()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 150);
        _ = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 100);
        scene.Job.SellEntries.Add(
            new TradeEntry(ThingCategoryDefOf.ResourcesRaw, TradeDirection.Sell) { Count = 100 }
        );
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(100, OnMap(scene, ThingDefOf.Steel));
    }

    [TestCase(100, 100, 100)]
    [TestCase(100, 80, 100)]
    [TestCase(80, 100, 100)]
    public static void OverlappingBuyEntriesBuyUpToTheHighestThreshold(
        int firstTarget,
        int secondTarget,
        int expectedBought
    )
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, firstTarget);
        _ = scene.WantToBuy(ThingDefOf.Steel, secondTarget);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(300 - expectedBought, Held(ship, ThingDefOf.Steel));
    }

    // Silver is what trades are paid with, so entries never cover it

    private static void WantToSellRawResources(TradeScene scene, int keep)
    {
        var category = ThingCategoryDefOf.ResourcesRaw;
        Expect.IsTrue(
            category.DescendantThingDefs.Contains(ThingDefOf.Silver),
            "Raw resources doesn't contain silver, so this test covers nothing."
        );
        scene.Job.SellEntries.Add(new(category, TradeDirection.Sell) { Count = keep });
    }

    [Test]
    public static void SellingACategoryWithSilverDoesNotLetBuyingGoBelowTheReserve()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var ship = scene.AddTradeShip(
            (ThingDefOf.ComponentIndustrial, 30),
            (ThingDefOf.Silver, 5000)
        );
        WantToSellRawResources(scene, 0);
        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 30);
        scene.Job.ReserveSilver = 800;
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.IsTrue(Held(ship, ThingDefOf.ComponentIndustrial) < 30, "Nothing was bought.");
        var silver = OnMap(scene, ThingDefOf.Silver);
        Expect.IsTrue(silver >= 800, $"Buying left {silver} silver, below the reserve of 800.");
    }

    [Test]
    public static void SilverDoesNotCountTowardTheSurplusOfACategory()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.StockColony(ThingDefOf.Steel, 150);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        WantToSellRawResources(scene, 100);
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(50, Held(ship, ThingDefOf.Steel));
    }

    [Test]
    public static void AnEntryForSilverItselfTradesNothing()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Silver, 0);
        _ = scene.WantToBuy(ThingDefOf.Silver, 2000);

        Expect.IsEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));
    }

    // Applying quantities and committing

    [Test]
    public static void GiftModeAppliesTheDesiredQuantitiesWithoutTraderFundCaps()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 200);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5));
        _ = scene.WantToSell(ThingDefOf.Steel, 50);
        var desired = scene.Job.ComputeDesiredTrade(ship, scene.Negotiator);
        TradeSession.SetupWith(ship, scene.Negotiator, true);

        JobDriver_Trading.ApplyDesiredQuantities(scene.Job, TradeSession.deal, desired);

        // Outside gift mode the trader's 5 silver would trim this down (see
        // SellQuantityIsTrimmedUntilTheTraderCanAffordIt).
        Expect.AreEqual(150, Math.Abs(TradeableFor(ThingDefOf.Steel).CountToTransfer));
    }

    [Test]
    public static void BuyQuantityIsCappedByTheSilverTheColonyMaySpend()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 30);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.PreTrade;

        DriverFor(scene).DoTrade();

        var steel = TradeableFor(ThingDefOf.Steel);
        Expect.IsTrue(steel.CountToTransfer is > 0 and < 100, $"Bought {steel.CountToTransfer}.");
        Expect.IsTrue(
            steel.CountToTransfer * steel.GetPriceFor(TradeAction.PlayerBuys) <= 30f,
            "The buy costs more than the colony can spend."
        );
    }

    [Test]
    public static void SilverOutsideTradeBeaconRangeIsNotSpent()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 30);
        _ = scene.Scene.SpawnThing(ThingDefOf.Silver, scene.Scene.Cells(1, 1, 45, 20).First(), 500);
        scene.Map.resourceCounter.UpdateResourceCounts();
        _ = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.PreTrade;

        DriverFor(scene).DoTrade();

        var steel = TradeableFor(ThingDefOf.Steel);
        Expect.IsTrue(steel.CountToTransfer > 0, "Nothing was bought.");
        Expect.IsTrue(
            steel.CountToTransfer * steel.GetPriceFor(TradeAction.PlayerBuys) <= 30f,
            "The buy costs more than the silver within trade beacon range."
        );
    }

    [Test]
    public static void SalesPayForPurchasesAndPurchasesPayForSales()
    {
        using var scene = new TradeScene();
        // No colony silver, and the trader only has what the trade nets: neither side could pay
        // on its own, but together everything goes through.
        _ = scene.StockColony(ThingDefOf.Steel, 300);
        var ship = scene.AddTradeShip((ThingDefOf.ComponentIndustrial, 30));
        _ = scene.WantToSell(ThingDefOf.Steel, 0);
        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 3);
        TradeSession.SetupWith(ship, scene.Negotiator, false);
        var sellValue = 300 * TradeableFor(ThingDefOf.Steel).GetPriceFor(TradeAction.PlayerSells);
        var buyCost =
            3 * TradeableFor(ThingDefOf.ComponentIndustrial).GetPriceFor(TradeAction.PlayerBuys);
        TradeSession.Close();
        Expect.IsTrue(sellValue > buyCost, $"Selling {sellValue} can't pay for buying {buyCost}.");
        var traderSilver = ThingMaker.MakeThing(ThingDefOf.Silver);
        traderSilver.stackCount = Mathf.CeilToInt(sellValue - buyCost) + 2;
        _ = ship.GetDirectlyHeldThings().TryAdd(traderSilver);
        scene.Job.Mode = TradeMode.PreTrade;

        DriverFor(scene).DoTrade();

        Expect.AreEqual(-300, TradeableFor(ThingDefOf.Steel).CountToTransfer);
        Expect.AreEqual(3, TradeableFor(ThingDefOf.ComponentIndustrial).CountToTransfer);
        Expect.IsTrue(TradeSession.deal.DoesTraderHaveEnoughSilver());
        Expect.IsTrue(
            TradeSession.deal.CurrencyTradeable.CountPostDealFor(Transactor.Colony) >= 0,
            "The colony can't pay for the deal."
        );
    }

    // Commits the set-up deal and expects it to fall through for the reason the keys name, with
    // the player told so in a message and in the job's log.
    private static void ExpectCommitToFallThrough(
        TradeScene scene,
        string traderName,
        string messageKey,
        string logDetailKey
    )
    {
        // Only so many messages are kept, so earlier ones could hide the new one.
        Messages.Clear();
        var lettersBefore = Find.LetterStack.LettersListForReading.Count;
        scene.Job.SendAutoTradeLetter = true;
        try
        {
            JobDriver_Trading.TryCommitTrade(
                scene.Job,
                traderName,
                scene.Negotiator,
                deliversGoodsLater: false
            );

            Expect.AreEqual(1, Messages.liveMessages.Count);
            Expect.AreEqual(
                messageKey.Translate(scene.Negotiator.LabelShortCap, traderName).ToString(),
                Messages.liveMessages[^1].text
            );
        }
        finally
        {
            Messages.Clear();
        }
        Expect.IsFalse(TradeSession.Active);
        Expect.AreEqual(lettersBefore, Find.LetterStack.LettersListForReading.Count);

        var log = scene.Scene.NewLogs.Single();
        Expect.IsTrue(log.IsForJob(scene.Job));
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.Logs.TradeFailedWith".Translate(traderName).ToString(),
            log.LogLabel
        );
        Expect.AreEqual(logDetailKey.Translate().ToString(), log.Details.Single().Text);
    }

    [Test]
    public static void ADealTheColonyCannotAffordFallsThroughWithoutExecuting()
    {
        using var scene = new TradeScene();
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300), (ThingDefOf.Silver, 500));
        TradeSession.SetupWith(ship, scene.Negotiator, false);
        TradeableFor(ThingDefOf.Steel).ForceTo(50);
        TradeSession.deal.UpdateCurrencyCount();

        ExpectCommitToFallThrough(
            scene,
            ship.TraderName,
            "ColonyManagerRedux.Trading.Messages.TradeFailed.ColonyCannotPay",
            "ColonyManagerRedux.Trading.Logs.TradeFailed.ColonyCannotPay"
        );

        Expect.AreEqual(300, Held(ship, ThingDefOf.Steel));
        Expect.AreEqual(500, Held(ship, ThingDefOf.Silver));
    }

    [Test]
    public static void ADealTheTraderCannotPayForFallsThroughWithoutExecuting()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 500);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5));
        TradeSession.SetupWith(ship, scene.Negotiator, false);
        TradeableFor(ThingDefOf.Steel).ForceTo(-500);
        TradeSession.deal.UpdateCurrencyCount();

        ExpectCommitToFallThrough(
            scene,
            ship.TraderName,
            "ColonyManagerRedux.Trading.Messages.TradeFailed.TraderCannotPay",
            "ColonyManagerRedux.Trading.Logs.TradeFailed.TraderCannotPay"
        );

        Expect.AreEqual(500, OnMap(scene, ThingDefOf.Steel));
        Expect.AreEqual(0, Held(ship, ThingDefOf.Steel));
    }

    // Stands in for vanilla refusing to execute a deal it could afford, as it does when the
    // negotiator's ideoligion forbids a trade in organs.
    private sealed class RefusedTradeDeal : IDisposable
    {
        private readonly Harmony _harmony = new("ColonyManagerRedux.Tests.RefusedTradeDeal");

        public RefusedTradeDeal()
        {
            _ = _harmony.Patch(
                AccessTools.Method(typeof(TradeDeal), nameof(TradeDeal.TryExecute))!,
                prefix: new HarmonyMethod(typeof(RefusedTradeDeal), nameof(Prefix))
            );
        }

        private static bool Prefix(ref bool __result, out bool actuallyTraded)
        {
            actuallyTraded = false;
            __result = false;
            return false;
        }

        public void Dispose() => _harmony.UnpatchAll(_harmony.Id);
    }

    [Test]
    public static void ADealThatIsRefusedFallsThrough()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        TradeSession.SetupWith(ship, scene.Negotiator, false);
        TradeableFor(ThingDefOf.Steel).ForceTo(50);
        TradeSession.deal.UpdateCurrencyCount();

        using (new RefusedTradeDeal())
        {
            ExpectCommitToFallThrough(
                scene,
                ship.TraderName,
                "ColonyManagerRedux.Trading.Messages.TradeFailed.Refused",
                "ColonyManagerRedux.Trading.Logs.TradeFailed.Refused"
            );
        }

        Expect.AreEqual(300, Held(ship, ThingDefOf.Steel));
    }

    [Test]
    public static void AnAutoTradeWithAVisitingTraderThatFallsThroughIsReportedAndNotApproachedAgain()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var trader = scene.AddCaravanTrader(travelling: false, (ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = TradeMode.AutoTrade;
        Messages.Clear();

        using (new RefusedTradeDeal())
        {
            Trade(scene, trader);
        }

        Expect.AreEqual(
            "ColonyManagerRedux.Trading.Messages.TradeFailed.Refused"
                .Translate(scene.Negotiator.LabelShortCap, trader.TraderName)
                .ToString(),
            Messages.liveMessages.Single().text
        );
        Messages.Clear();
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.Logs.TradeFailedWith"
                .Translate(trader.TraderName)
                .ToString(),
            scene.Scene.NewLogs.Single().LogLabel
        );
        Expect.IsFalse(TradeSession.Active);
        Expect.IsTrue(scene.Job.IsSuppressed(trader));
    }

    [Test]
    public static void SellQuantityIsTrimmedUntilTheTraderCanAffordIt()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 500);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 40));
        _ = scene.WantToSell(ThingDefOf.Steel, 0);
        scene.Job.Mode = TradeMode.PreTrade;

        DriverFor(scene).DoTrade();

        var steel = TradeableFor(ThingDefOf.Steel);
        Expect.IsTrue(steel.CountToTransfer is < 0 and > -500, $"Sold {-steel.CountToTransfer}.");
        Expect.IsTrue(
            -steel.CountToTransfer * steel.GetPriceFor(TradeAction.PlayerSells) <= 40f,
            "The sells cost the trader more than it holds."
        );
        Expect.IsTrue(TradeSession.deal.DoesTraderHaveEnoughSilver());
    }
}
