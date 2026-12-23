// ManagerJobTradingMissingDefsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Trading jobs with entries whose item or category isn't loaded, such as those of a mod that was
/// removed mid-save.
/// </summary>
[TestFixture(TestType.Playing)]
[WarningsAllowed(NotLoadedWarning)]
internal sealed class ManagerJobTradingMissingDefsSceneTests
{
    private const string NotLoadedWarning = "can't trade .* no longer loaded";
    private const string MissingDef = "RemovedMod_Def";

    private static readonly ThingDef Removed = ThingDefOf.WoodLog;
    private static readonly ThingCategoryDef RemovedCategory =
        DefDatabase<ThingCategoryDef>.GetNamed("Leathers");

    private static string SaveJobs(TradeScene scene)
    {
        var manager = scene.Scene.Manager;
        return ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(manager, manager.JobTracker)
        );
    }

    /// <summary>
    /// Loads the manager's jobs from <paramref name="xml"/>, in place. Returns the warnings and
    /// errors logged while loading.
    /// </summary>
    private static List<(string Message, LogType Type)> LoadJobs(TradeScene scene, string xml)
    {
        var manager = scene.Scene.Manager;
        return
        [
            .. LogCapture
                .Run(() =>
                    ScribeRoundTrip.Load(
                        xml,
                        new ScribeRoundTrip.ManagerHarness(manager, manager.JobTracker)
                    )
                )
                .Where(m => m.Type != LogType.Log),
        ];
    }

    /// <summary>Replaces the saved def <paramref name="from"/> everywhere in the jobs.</summary>
    private static string RenameDef(string xml, string from, string to)
    {
        var saved = $">{from}<";
        Expect.IsTrue(xml.Contains(saved, StringComparison.Ordinal), $"Saved {from}");
        return xml.Replace(saved, $">{to}<", StringComparison.Ordinal);
    }

    /// <summary>Saves the jobs and loads them without the def <paramref name="removed"/>.</summary>
    private static List<(string Message, LogType Type)> ReloadWithout(
        TradeScene scene,
        Def removed,
        string savedAs = MissingDef
    ) => LoadJobs(scene, RenameDef(SaveJobs(scene), removed.defName, savedAs));

    private static ManagerJob_Trading SingleJob(TradeScene scene) =>
        scene.Scene.Manager.JobTracker.JobsOfType<ManagerJob_Trading>().Single();

    private static string Join(IEnumerable<(string Message, LogType Type)> problems) =>
        string.Join(" | ", problems.Select(p => p.Message));

    private static void ExpectNamesTheMissingDef(string label) =>
        Expect.IsTrue(label.Contains(MissingDef, StringComparison.Ordinal), label);

    private static Def AddRemovedEntry(TradeScene scene, bool category)
    {
        scene.Job.SellEntries.Add(
            category
                ? new TradeEntry(RemovedCategory, TradeDirection.Sell) { Count = 17 }
                : new TradeEntry(Removed, TradeDirection.Sell) { Count = 17 }
        );
        return category ? RemovedCategory : Removed;
    }

    [TestCase(false)]
    [TestCase(true)]
    public static void LoadedEntryNamesItsMissingTargetAndIsWarnedAboutOnce(bool category)
    {
        using var scene = new TradeScene();
        var removed = AddRemovedEntry(scene, category);
        _ = scene.WantToBuy(ThingDefOf.Steel, 5);
        var id = scene.Job.GetUniqueLoadID();

        var problems = ReloadWithout(scene, removed);

        var job = SingleJob(scene);
        Expect.AreEqual(1, job.SellEntries.Count);
        Expect.AreEqual(17, job.SellEntries[0].Count);
        ExpectNamesTheMissingDef(job.SellEntries[0].Label);
        Expect.ReferencesAreEqual(ThingDefOf.Steel, job.BuyEntries.Single().Thing);
        Expect.AreEqual(1, problems.Count, Join(problems));
        Expect.AreEqual(LogType.Warning, problems[0].Type);
        ExpectNamesTheMissingDef(problems[0].Message);
        Expect.IsTrue(
            problems[0].Message.Contains(id, StringComparison.Ordinal),
            problems[0].Message
        );
    }

    [TestCase(false, 1)]
    [TestCase(false, 3)]
    [TestCase(true, 1)]
    [TestCase(true, 3)]
    public static void EntryTradesAgainOnceItsTargetIsBack(bool category, int savesWithoutIt)
    {
        using var scene = new TradeScene();
        var removed = AddRemovedEntry(scene, category);
        var filter = new TradeItemFilter(QualityRange.All, new FloatRange(0.25f, 0.75f));
        scene.Job.SellEntries[0].Filter = filter;
        _ = ReloadWithout(scene, removed);
        for (var i = 1; i < savesWithoutIt; i++)
        {
            _ = LoadJobs(scene, SaveJobs(scene));
        }

        var problems = LoadJobs(scene, RenameDef(SaveJobs(scene), MissingDef, removed.defName));

        Expect.IsEmpty(problems, Join(problems));
        var entry = SingleJob(scene).SellEntries.Single();
        Expect.ReferencesAreEqual(category ? null : Removed, entry.Thing);
        Expect.ReferencesAreEqual(category ? RemovedCategory : null, entry.Category);
        Expect.AreEqual(17, entry.Count);
        Expect.AreEqual(filter, entry.Filter);
        Expect.IsFalse(entry.Label.Contains(MissingDef, StringComparison.Ordinal), entry.Label);
    }

    [TestCase(false)]
    [TestCase(true)]
    public static void TheOtherEntriesStillTrade(bool category)
    {
        using var scene = new TradeScene();
        var removed = AddRemovedEntry(scene, category);
        _ = scene.WantToSell(ThingDefOf.Steel, 50);
        scene.Job.BuyEntries.Add(
            category
                ? new TradeEntry(RemovedCategory, TradeDirection.Buy) { Count = 100 }
                : new TradeEntry(Removed, TradeDirection.Buy) { Count = 100 }
        );
        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 10);
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.StockColony(ThingDefOf.Steel, 200);
        var ship = scene.AddTradeShip(
            (ThingDefOf.ComponentIndustrial, 30),
            (ThingDefOf.Silver, 5000)
        );
        _ = ReloadWithout(scene, removed);
        var job = SingleJob(scene);

        var trade = job.ComputeDesiredTrade(ship, scene.Negotiator);

        Expect.IsTrue(
            trade
                .Select(t => (t.Good.Def, t.SignedCount))
                .SequenceEqual([(ThingDefOf.Steel, 150), (ThingDefOf.ComponentIndustrial, -10)]),
            string.Join(", ", trade.Select(t => $"{t.Good.Def} {t.SignedCount}"))
        );
        Expect.IsTrue(job.HasAnyCurrentTradeOpportunity());
        Expect.IsTrue(job.DealsInWantedGoods(ship.TraderKind));
    }

    [Test]
    public static void OnlyTheHistoryOfTheMissingItemIsDropped()
    {
        using var scene = new TradeScene();
        _ = AddRemovedEntry(scene, category: false);
        _ = scene.WantToSell(ThingDefOf.Steel, 50);
        var saved = scene.Job.tradeVolumeHistory;
        saved.UpdateThingDefs([Removed, ThingDefOf.Steel], removalsExpected: true);
        saved.UpdateThingCountAndMax([(Removed, 11, 0), (ThingDefOf.Steel, 75, 0)]);

        var problems = ReloadWithout(scene, Removed);

        Expect.AreEqual(1, problems.Count, Join(problems));
        Expect.IsTrue(problems.All(p => p.Type == LogType.Warning), Join(problems));
        var job = SingleJob(scene);
        var chapter = job.tradeVolumeHistory._chapters.Single();
        Expect.ReferencesAreEqual(ThingDefOf.Steel, chapter.ThingDefCount.thingDef);
        Expect.AreEqual(75, chapter.ThingDefCount.count);

        scene.Scene.RunJob(job);
        Expect.IsNull(job.CausedException, $"{job.CausedException}");
    }

    [Test]
    public static void MissingTargetsCauseNoOverlapsOrConflicts()
    {
        using var scene = new TradeScene();
        _ = scene.WantToSell(Removed, 5);
        _ = scene.WantToSell(Removed, 10);
        _ = scene.WantToBuy(Removed, 50);
        scene.Job.SellEntries.Add(new TradeEntry(RemovedCategory, TradeDirection.Sell));
        var xml = RenameDef(SaveJobs(scene), Removed.defName, MissingDef);
        _ = LoadJobs(scene, RenameDef(xml, RemovedCategory.defName, MissingDef));

        var entries = SingleJob(scene).AllEntries.ToList();

        Expect.AreEqual(4, entries.Count);
        Expect.IsEmpty(TradeEntry.FindOverlaps(entries));
        Expect.IsEmpty(TradeEntry.FindCategoryOverlaps(entries));
        Expect.IsEmpty(TradeEntry.FindSameTargetOverlaps(entries));
        Expect.IsFalse(entries.Any(e => e.ConflictingEntriesAmong(entries).Any()));
    }

    [Test]
    public static void ADuplicatedEntryKeepsTheMissingTarget()
    {
        using var scene = new TradeScene();
        _ = ReloadWithout(scene, AddRemovedEntry(scene, category: true));

        ExpectNamesTheMissingDef(SingleJob(scene).SellEntries[0].Copy().Label);
    }

    [TestCase(false)]
    [TestCase(true)]
    public static void ImportedEntriesWithMissingTargetsAreAddedOnlyOnce(bool category)
    {
        using var scene = new TradeScene();
        _ = scene.WantToSell(ThingDefOf.Steel, 50);
        _ = ReloadWithout(scene, AddRemovedEntry(scene, category));
        var manager = scene.Scene.Manager;
        var job = SingleJob(scene);
        var copies = Enumerable.Range(0, 2).Select(_ => ManagerJobCopy.Copy(job)).ToList();
        _ = job.SellEntries.RemoveAll(e => !e.HasTarget);

        foreach (var copy in copies)
        {
            manager.JobTracker.Add(copy);
            copy.PostImportInt();
        }

        var entries = SingleJob(scene).SellEntries;
        Expect.AreEqual(2, entries.Count, string.Join(", ", entries.Select(e => e.Label)));
        Expect.ReferencesAreEqual(ThingDefOf.Steel, entries[0].Thing);
        ExpectNamesTheMissingDef(entries[^1].Label);
    }

    // Before missing targets were kept, saving the game again left a null in their place.
    [Test]
    public static void AnEntryWhoseTargetWasSavedAsNullLoadsWithoutProblems()
    {
        using var scene = new TradeScene();
        var removed = AddRemovedEntry(scene, category: false);

        var problems = ReloadWithout(scene, removed, savedAs: "null");

        Expect.IsEmpty(problems, Join(problems));
        var entry = SingleJob(scene).SellEntries.Single();
        Expect.IsFalse(entry.HasTarget);
        Expect.AreEqual("?", entry.Label);
        Expect.AreEqual(
            (string)LanguageData.Trading.UnknownTargetWarning,
            ManagerTab_Trading.EntryWarning(entry, false, false)
        );
    }

    [TestCase(false)]
    [TestCase(true)]
    public static void TheTabWarnsAboutAnEntryUntilItsTargetIsBack(bool category)
    {
        using var scene = new TradeScene();
        var removed = AddRemovedEntry(scene, category);

        _ = ReloadWithout(scene, removed);
        Expect.AreEqual(
            (string)LanguageData.Trading.MissingTargetWarning,
            ManagerTab_Trading.EntryWarning(SingleJob(scene).SellEntries[0], false, false)
        );

        _ = LoadJobs(scene, RenameDef(SaveJobs(scene), MissingDef, removed.defName));
        Expect.IsNull(
            ManagerTab_Trading.EntryWarning(SingleJob(scene).SellEntries[0], false, false)
        );
    }

    [TestCase(MissingDef)]
    [TestCase("null")]
    public static IEnumerator TabsDraw(string savedAs)
    {
        using var scene = new TradeScene();
        _ = scene.WantToSell(Removed, 5);
        _ = scene.WantToSell(ThingDefOf.Steel, 5);
        _ = scene.WantToBuy(Removed, 50);
        _ = ReloadWithout(scene, Removed, savedAs);
        var job = SingleJob(scene);
        var tab = (ManagerTab_Trading)job.Tab;

        foreach (var record in tab.TabList)
        {
            var previous = record.CurrentTab();
            scene.Scene.OnDispose(() => record.CurrentTab() = previous);
            record.CurrentTab() = record.Tab;
            yield return UiSmoke.DrawManagerTab(
                scene.Scene,
                tab,
                job,
                $"the Trading tab ({record.Tab.Title})"
            );
        }
        yield return UiSmoke.DrawManagerTab(
            scene.Scene,
            scene.Scene.Manager.Tabs.OfType<ManagerTab_Overview>().Single(),
            job,
            "the Overview tab"
        );
    }
}
