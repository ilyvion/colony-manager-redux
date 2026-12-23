// DefaultSeedsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Each job's <see cref="DefaultSeeds{TSettings, TJob}"/> lists every public instance field of its
/// default settings exactly once, so a new default can't be added without saying how it seeds a
/// new job.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class DefaultSeedsTests
{
    private static void ExpectCoversEveryField<TSettings>(IReadOnlyList<string> listed)
    {
        var fields = typeof(TSettings)
            .GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Select(f => f.Name)
            .ToList();

        foreach (var missing in fields.Except(listed))
        {
            Test.Fail(
                $"{typeof(TSettings).Name}.{missing} is not listed in the job's DefaultSeeds"
            );
        }
        foreach (var duplicate in listed.GroupBy(f => f).Where(g => g.Count() > 1))
        {
            Test.Fail($"{typeof(TSettings).Name}.{duplicate.Key} is listed more than once");
        }
        Expect.IsNotEmpty(fields, $"{typeof(TSettings).Name} has public fields");
    }

    [Test]
    public static void LivestockSeedsEveryDefault() =>
        ExpectCoversEveryField<PawnKindSettings>(ManagerJob_Livestock.DefaultSeeds.Fields);

    [Test]
    public static void HuntingSeedsEveryDefault() =>
        ExpectCoversEveryField<ManagerDefaultSettings_Hunting>(
            ManagerJob_Hunting.DefaultSeeds.Fields
        );

    [Test]
    public static void MiningSeedsEveryDefault() =>
        ExpectCoversEveryField<ManagerDefaultSettings_Mining>(
            ManagerJob_Mining.DefaultSeeds.Fields
        );

    [Test]
    public static void ForestrySeedsEveryDefault() =>
        ExpectCoversEveryField<ManagerDefaultSettings_Forestry>(
            ManagerJob_Forestry.DefaultSeeds.Fields
        );

    [Test]
    public static void ForagingSeedsEveryDefault() =>
        ExpectCoversEveryField<ManagerDefaultSettings_Foraging>(
            ManagerJob_Foraging.DefaultSeeds.Fields
        );

    [Test]
    public static void TradingSeedsEveryDefault() =>
        ExpectCoversEveryField<ManagerDefaultSettings_Trading>(
            ManagerJob_Trading.DefaultSeeds.Fields
        );

    [Test]
    public static void ProductionSeedsEveryDefault() =>
        ExpectCoversEveryField<ManagerDefaultSettings_Production>(
            ManagerJob_Production.DefaultSeeds.Fields
        );

    // DefaultSeeds itself

    private sealed class Settings
    {
        public int First = 1;
        public int Second = 2;
        public int Handled = 3;
        public int[] Counts = [];
        public int Property => First;
    }

    [Test]
    public static void ApplyRunsTheSeedsInOrderAndSkipsCustomFields()
    {
        var applied = new List<string>();
        var seeds = new DefaultSeeds<Settings, List<string>>()
            .Seed(s => s.Second, (j, v) => j.Add($"Second={v}"))
            .Custom(s => s.Handled)
            .Seed(s => s.First, (j, v) => j.Add($"First={v}"));

        seeds.Apply(applied, new Settings());

        Expect.AreEqual("Second=2,First=1", string.Join(",", applied));
        Expect.AreEqual("Second,Handled,First", string.Join(",", seeds.Fields));
    }

    [Test]
    public static void ListingAnythingButAFieldOfTheSettingsThrows()
    {
        var seeds = new DefaultSeeds<Settings, List<string>>();

        _ = Expect.Throws<ArgumentException>(() => seeds.Custom(s => s.Property), "A property");
        _ = Expect.Throws<ArgumentException>(
            () => seeds.Custom(s => s.Counts.Length),
            "A member of a field"
        );
        _ = Expect.Throws<ArgumentException>(() => seeds.Custom(s => s.First + 1), "An expression");
        Expect.IsEmpty(seeds.Fields);
    }
}
