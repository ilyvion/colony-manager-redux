// HistoryCsvTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class HistoryCsvTests
{
    private static string Entry => LanguageData.History.CopyAsCsv.EntryHeader;

    private static string Target(string label) =>
        LanguageData.History.CopyAsCsv.TargetHeader(label);

    private static History HistoryOf(params string[] labels) =>
        new([.. labels.Select(l => (HistoryLabel)new DirectHistoryLabel(l))]);

    private static void AddDays(
        History.Chapter chapter,
        int[] counts,
        int[]? targets = null,
        int startEntry = 1
    )
    {
        var interval = History.PeriodTickInterval(Period.Day);
        for (var i = 0; i < counts.Length; i++)
        {
            chapter.Add(counts[i], targets?[i] ?? 0, (startEntry + i) * interval);
        }
    }

    [Test]
    public static void OneRowPerEntryOldestFirstWithAColumnPerChapter()
    {
        var history = HistoryOf("Wood", "Steel");
        AddDays(history._chapters[0], [5, 7]);
        AddDays(history._chapters[1], [-2, 3]);

        Expect.AreEqual(
            $"{Entry},Wood,Steel\r\n1,0,0\r\n2,5,-2\r\n3,7,3\r\n",
            history.ToCsv(Period.Day)
        );
    }

    [Test]
    public static void ChapterWithTargetsGetsATargetColumnAfterIt()
    {
        var history = HistoryOf("Wood", "Steel");
        AddDays(history._chapters[0], [5, 7], [10, 20]);
        AddDays(history._chapters[1], [1, 2]);

        Expect.AreEqual(
            $"{Entry},Wood,{Target("Wood")},Steel\r\n1,0,0,0\r\n2,5,10,1\r\n3,7,20,2\r\n",
            history.ToCsv(Period.Day)
        );
    }

    [Test]
    public static void ExportsOnlyTheRequestedPeriod()
    {
        var history = HistoryOf("Wood");
        var monthInterval = History.PeriodTickInterval(Period.Month);
        // A month boundary is also a day boundary, so this lands in both periods.
        history._chapters[0].Add(4, 0, monthInterval);
        AddDays(history._chapters[0], [9], startEntry: 1);

        Expect.AreEqual($"{Entry},Wood\r\n1,0\r\n2,4\r\n", history.ToCsv(Period.Month));
        Expect.AreEqual($"{Entry},Wood\r\n1,0\r\n2,4\r\n3,9\r\n", history.ToCsv(Period.Day));
    }

    [Test]
    public static void ShorterChapterIsAlignedOnItsNewestEntry()
    {
        var history = HistoryOf("Long", "Short");
        AddDays(history._chapters[0], [1, 2, 3]);
        AddDays(history._chapters[1], [8]);

        Expect.AreEqual(
            $"{Entry},Long,Short\r\n1,0,\r\n2,1,\r\n3,2,0\r\n4,3,8\r\n",
            history.ToCsv(Period.Day)
        );
    }

    [Test]
    public static void HeadersWithSeparatorsOrQuotesAreQuoted()
    {
        var history = HistoryOf("Meat, raw", "The \"good\" stuff");

        Expect.AreEqual(
            $"{Entry},\"Meat, raw\",\"The \"\"good\"\" stuff\"\r\n1,0,0\r\n",
            history.ToCsv(Period.Day)
        );
    }

    [Test]
    public static void PositiveOnlyExportsOnlyChaptersWithAPositiveValue()
    {
        var history = HistoryOf("Generator", "Lamp", "Battery");
        AddDays(history._chapters[0], [100, 200]);
        AddDays(history._chapters[1], [-50, -60]);
        AddDays(history._chapters[2], [-10, 30]);

        Expect.AreEqual(
            $"{Entry},Generator,Battery\r\n1,0,0\r\n2,100,-10\r\n3,200,30\r\n",
            history.ToCsv(Period.Day, positiveOnly: true)
        );
    }

    [Test]
    public static void NegativeOnlyExportsOnlyChaptersWithANegativeValueWithTheirSignFlipped()
    {
        var history = HistoryOf("Generator", "Lamp", "Battery");
        AddDays(history._chapters[0], [100, 200], [150, 150]);
        AddDays(history._chapters[1], [-50, -60], [-70, -70]);
        AddDays(history._chapters[2], [-10, 30]);

        Expect.AreEqual(
            $"{Entry},Lamp,{Target("Lamp")},Battery\r\n1,0,0,0\r\n2,50,70,10\r\n3,60,70,-30\r\n",
            history.ToCsv(Period.Day, negativeOnly: true)
        );
    }

    [Test]
    public static void OptionsMenuOffersCopyAsCsvAmongItsOptions()
    {
        var history = HistoryOf("Wood", "Steel");

        var labels = history.OptionsMenuOptions(false, false).Select(o => o.Label).ToList();

        Expect.IsTrue(labels.Contains(LanguageData.History.CopyAsCsv.Self));
        Expect.IsTrue(labels.Contains(LanguageData.History.ClearThisJob.Self));
        Expect.IsTrue(labels.Count > 2);
    }

    [Test]
    public static void CopyOnlyOptionsMenuOffersOnlyCopyAsCsv()
    {
        var history = HistoryOf("Wood", "Steel");
        history.CopyOnlyOptions = true;

        var labels = history.OptionsMenuOptions(false, true).Select(o => o.Label).ToList();

        Expect.AreEqual((string)LanguageData.History.CopyAsCsv.Self, string.Join("|", labels));
    }

    [Test]
    public static void PlainFieldIsLeftUnquoted()
    {
        Expect.AreEqual("Wood", History.CsvField("Wood"));
        Expect.AreEqual("\"a\nb\"", History.CsvField("a\nb"));
    }
}
