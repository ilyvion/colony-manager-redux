// LanguageDataTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class LanguageDataTests
{
    [Test]
    public static void KeyConstHoldsTheFullKey() =>
        Expect.AreEqual(
            "ColonyManagerRedux.Common.Manage.Tip",
            LanguageData.Keys.Common.Manage.Tip
        );

    [Test]
    public static void ParameterlessPropertyTranslatesItsKey()
    {
        Expect.IsTrue(LanguageData.Keys.Common.Manage.Self.CanTranslate());
        Expect.AreEqual(
            "ColonyManagerRedux.Common.Manage".Translate().RawText,
            LanguageData.Common.Manage.Self.RawText
        );
    }

    [Test]
    public static void MethodPassesItsArgumentToTheTranslation()
    {
        var text = LanguageData.Common.GoToJob("hunting").RawText;

        Expect.AreEqual("ColonyManagerRedux.Common.GoToJob".Translate("hunting").RawText, text);
        Expect.AreNotEqual(LanguageData.Common.GoToJob("mining").RawText, text);
    }

    [Test]
    public static void KeyGroupMethodTranslatesTheKeyOfEachEnumMember()
    {
        foreach (var period in Enum.GetValues<Period>())
        {
            var key = $"ColonyManagerRedux.History.PeriodShown.{period}";
            Expect.IsTrue(key.CanTranslate(), key);
            Expect.AreEqual(
                key.Translate().RawText,
                LanguageData.History.PeriodShown(period).RawText
            );
        }
    }

    [Test]
    public static void NamedPlaceholderArgumentIsLabelled()
    {
        var pawnKind = PawnKindDefOf.Colonist;

        Expect.AreEqual(
            "ColonyManagerRedux.Livestock.ListEntryTooltip"
                .Translate(pawnKind.Named("PAWNKIND"), "a", "b", "c", "d", "e")
                .RawText,
            LanguageData.Livestock.ListEntryTooltip(pawnKind, "a", "b", "c", "d", "e").RawText
        );
    }
}
