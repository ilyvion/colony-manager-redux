// HistoryLabelTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class HistoryLabelTests
{
    [Test]
    public static void DirectLabelIsItsString() =>
        Expect.AreEqual("Steel", new DirectHistoryLabel("Steel").Label);

    [Test]
    public static void DirectLabelConvertsImplicitlyFromString()
    {
        DirectHistoryLabel label = "Steel";

        Expect.AreEqual("Steel", label.Label);
        Expect.AreEqual("Steel", DirectHistoryLabel.FromString("Steel").Label);
    }

    [Test]
    public static void ToStringIsTheLabel() =>
        Expect.AreEqual("Steel", new DirectHistoryLabel("Steel").ToString());

    [Test]
    public static void DefLabelUsesTheCapitalizedDefLabel()
    {
        var def = new ThingDef { defName = "TestThing", label = "test thing" };

        Expect.AreEqual("Test thing", new DefHistoryLabel<ThingDef>(def).Label);
    }

    [Test]
    public static void DefLabelConvertsImplicitlyFromDef()
    {
        DefHistoryLabel<ThingDef> label = new ThingDef { defName = "X", label = "x" };

        Expect.AreEqual("X", label.Label);
    }

    [Test]
    public static void NullDefLabelIsPlaceholder() =>
        Expect.AreEqual("<null>", new DefHistoryLabel<ThingDef>(null!).Label);

    [Test]
    public static void DefWithoutALabelFallsBackToItsDefName()
    {
        var def = new ThingDef { defName = "testThing" };

        Expect.AreEqual("TestThing", new DefHistoryLabel<ThingDef>(def).Label);
    }

    [Test]
    public static void ChapterDefLabelUsesTheChapterDefsHistoryLabel()
    {
        var def = new ManagerJobHistoryChapterDef
        {
            defName = "TestChapter",
            historyLabel = new DirectHistoryLabel("Steel"),
        };

        Expect.AreEqual("Steel", new ManagerJobHistoryChapterDefLabel(def).Label);
    }

    [Test]
    public static void NullChapterDefLabelIsPlaceholder()
    {
        var label = new ManagerJobHistoryChapterDefLabel(null!);

        Expect.AreEqual("<null>", label.Label);
        Expect.AreEqual("<null>", label.ToString());
    }

    [Test]
    public static void ChapterDefWithoutAHistoryLabelIsPlaceholder()
    {
        var def = new ManagerJobHistoryChapterDef { defName = "TestChapter" };

        Expect.AreEqual("<null>", new ManagerJobHistoryChapterDefLabel(def).Label);
    }

    [Test]
    [WarningsAllowed("Could not load reference")]
    [ErrorsAllowed("Could not load reference")]
    public static void ChapterDefLabelLoadedWithAnUnknownDefIsPlaceholder()
    {
        var label = new ManagerJobHistoryChapterDefLabel();

        ScribeRoundTrip.Load(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>"
                + "<root><historyChapterDef>ColonyManagerRedux_NonexistentChapter</historyChapterDef></root>",
            label
        );

        Expect.AreEqual("<null>", label.Label);
        Expect.AreEqual("<null>", label.ToString());
    }
}
