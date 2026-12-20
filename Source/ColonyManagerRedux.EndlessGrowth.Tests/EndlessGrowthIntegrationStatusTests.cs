// EndlessGrowthIntegrationStatusTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.EndlessGrowth.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class EndlessGrowthIntegrationStatusTests
{
    [Test]
    public static void TheIntegrationIsActiveWithoutProblems()
    {
        Expect.AreEqual(0, ModIntegrations.EndlessGrowth.Problems.Count);
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.EndlessGrowth.Status);
    }
}
