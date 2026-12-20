// RealisticOrbitalTradeIntegrationStatusTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.RealisticOrbitalTrade.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class RealisticOrbitalTradeIntegrationStatusTests
{
    [Test]
    public static void TheIntegrationIsActiveWithoutProblems()
    {
        Expect.AreEqual(0, ModIntegrations.RealisticOrbitalTrade.Problems.Count);
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.RealisticOrbitalTrade.Status);
    }
}
