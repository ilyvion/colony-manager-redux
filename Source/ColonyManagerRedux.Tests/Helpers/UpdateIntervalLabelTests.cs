// UpdateIntervalLabelTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UpdateIntervalLabelTests
{
    private const string Replacement = "Replaced interval label";

    // Replaces the active language's text for a Keyed translation until disposed, as switching
    // language does.
    private sealed class ReplacedTranslation : IDisposable
    {
        private readonly LoadedLanguage.KeyedReplacement? _original;
        private readonly string _key;

        public ReplacedTranslation(string key, string value)
        {
            _key = key;
            var replacements = LanguageDatabase.activeLanguage.keyedReplacements;
            _ = replacements.TryGetValue(key, out _original);
            replacements[key] = new LoadedLanguage.KeyedReplacement { key = key, value = value };
        }

        public void Dispose()
        {
            var replacements = LanguageDatabase.activeLanguage.keyedReplacements;
            if (_original == null)
            {
                _ = replacements.Remove(_key);
            }
            else
            {
                replacements[_key] = _original;
            }
        }
    }

    [Test]
    public static void BuiltInOptionLabelFollowsALanguageChange()
    {
        var hourly = Utilities.UpdateIntervalOptions.First(i => i.Ticks == GenDate.TicksPerHour);
        _ = hourly.Label;

        using var translation = new ReplacedTranslation(
            LanguageData.Keys.UpdateInterval.Hourly,
            Replacement
        );

        Expect.AreEqual(Replacement, hourly.Label);
    }

    [Test]
    public static void DailyLabelFollowsALanguageChange()
    {
        _ = UpdateInterval.Daily.Label;

        using var translation = new ReplacedTranslation(
            LanguageData.Keys.UpdateInterval.Daily,
            Replacement
        );

        Expect.AreEqual(Replacement, UpdateInterval.Daily.Label);
    }

    [Test]
    public static void CustomOptionLabelFollowsALanguageChange()
    {
        using var restorer = new StateRestorer();
        restorer.Set(
            () => ColonyManagerReduxMod.Settings.CustomUpdateIntervalTickList,
            v => ColonyManagerReduxMod.Settings.CustomUpdateIntervalTickList = v,
            [7777]
        );
        var custom = Utilities.UpdateIntervalOptions.First(i => i.Ticks == 7777);
        _ = custom.Label;

        using var translation = new ReplacedTranslation(
            LanguageData.Keys.UpdateInterval.Custom,
            Replacement + " {0}"
        );

        Expect.AreEqual(Replacement + " " + 7777.ToStringTicksToPeriodVerboseFull(), custom.Label);
    }

    [Test]
    public static void IntervalFromTicksLabelFollowsALanguageChange()
    {
        var interval = Utilities.UpdateIntervalFromTicks(GenDate.TicksPerHour * 2)!;
        _ = interval.Label;

        using var translation = new ReplacedTranslation(
            LanguageData.Keys.UpdateInterval.MultipleHourly,
            Replacement + " {0}"
        );

        Expect.AreEqual(Replacement + " 2", interval.Label);
    }

    [Test]
    public static void LabelFactoryIsCalledOnEachRead()
    {
        var label = "First";
        var interval = new UpdateInterval(12345, () => label);
        _ = interval.Label;

        label = "Second";

        Expect.AreEqual("Second", interval.Label);
    }

    [Test]
    public static void FixedLabelIsKept()
    {
        var interval = new UpdateInterval(12345, "Fixed label");

        Expect.AreEqual("Fixed label", interval.Label);
    }
}
