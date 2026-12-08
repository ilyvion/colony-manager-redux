// LivestockButcherExcessMigrationTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading livestock default settings that still hold the old <c>defaultButcherExcess</c> node,
/// for both <see cref="PawnKindSettings"/> and <see cref="LegacyPawnKindSettings_Livestock"/>.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class LivestockButcherExcessMigrationTests
{
    private const string Anchor = "<cullingStrategy>Release</cullingStrategy>";
    private const string PawnKindTarget =
        "while loading livestock default settings for pawn kind 'Muffalo'.";
    private const string GeneralTarget =
        "while loading livestock default settings for animals without an override.";

    private static (T Loaded, string Message) LoadWithButcherExcessFalse<T>(T saved)
        where T : class, IExposable
    {
        var xml = ScribeRoundTrip.Save(new ScribeRoundTrip.DeepHarness<T> { Value = saved });
        Expect.IsTrue(
            xml.Contains(Anchor, StringComparison.Ordinal),
            "The saved settings have no cullingStrategy element."
        );
        xml = xml.Replace(
            Anchor,
            $"<defaultButcherExcess>false</defaultButcherExcess>{Anchor}",
            StringComparison.Ordinal
        );

        var before = new HashSet<LogMessage>(Log.Messages);
        var loaded = new ScribeRoundTrip.DeepHarness<T>();
        ScribeRoundTrip.Load(xml, loaded);
        Expect.IsNotNull(loaded.Value);

        var message = Log
            .Messages.Where(m => !before.Contains(m))
            .Select(m => m.text)
            .Single(m => m.Contains("'defaultButcherExcess'", StringComparison.Ordinal));
        return (loaded.Value!, message);
    }

    private static void ExpectMessage(string message, string target)
    {
        Expect.IsTrue(message.Contains(target, StringComparison.Ordinal), message);
        Expect.IsFalse(message.Contains("livestock job", StringComparison.Ordinal), message);
    }

    private static PawnKindSettings NewSettings(PawnKindDef? pawnKind)
    {
        var settings = new PawnKindSettings
        {
            DefaultCullingStrategy = LivestockCullingStrategy.Release,
        };
        return pawnKind is null ? settings : new PawnKindSettings(pawnKind, settings);
    }

    private static LegacyPawnKindSettings_Livestock NewLegacySettings(PawnKindDef? pawnKind)
    {
        var settings = new LegacyPawnKindSettings_Livestock
        {
            DefaultCullingStrategy = LivestockCullingStrategy.Release,
        };
        return pawnKind is null
            ? settings
            : new LegacyPawnKindSettings_Livestock(pawnKind, settings);
    }

    [Test]
    public static void PawnKindOverrideMessageNamesDefaultSettingsAndPawnKind()
    {
        var (loaded, message) = LoadWithButcherExcessFalse(NewSettings(PawnKindDefOf.Muffalo));

        ExpectMessage(message, PawnKindTarget);
        Expect.AreEqual(LivestockCullingStrategy.None, loaded.DefaultCullingStrategy);
    }

    [Test]
    public static void GeneralDefaultsMessageNamesAnimalsWithoutAnOverride()
    {
        var (loaded, message) = LoadWithButcherExcessFalse(NewSettings(null));

        ExpectMessage(message, GeneralTarget);
        Expect.AreEqual(LivestockCullingStrategy.None, loaded.DefaultCullingStrategy);
    }

    [Test]
    public static void LegacyPawnKindOverrideMessageNamesDefaultSettingsAndPawnKind()
    {
        var (loaded, message) = LoadWithButcherExcessFalse(
            NewLegacySettings(PawnKindDefOf.Muffalo)
        );

        ExpectMessage(message, PawnKindTarget);
        Expect.AreEqual(LivestockCullingStrategy.None, loaded.DefaultCullingStrategy);
    }

    [Test]
    public static void LegacyGeneralDefaultsMessageNamesAnimalsWithoutAnOverride()
    {
        var (loaded, message) = LoadWithButcherExcessFalse(NewLegacySettings(null));

        ExpectMessage(message, GeneralTarget);
        Expect.AreEqual(LivestockCullingStrategy.None, loaded.DefaultCullingStrategy);
    }
}
