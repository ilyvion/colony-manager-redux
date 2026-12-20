// NiceBillTabIntegrationStatusTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.NiceBillTab.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class NiceBillTabIntegrationStatusTests
{
    [Test]
    public static void TheIntegrationIsActiveWithoutProblems()
    {
        Expect.AreEqual(0, ModIntegrations.NiceBillTab.Problems.Count);
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.NiceBillTab.Status);
    }
}
