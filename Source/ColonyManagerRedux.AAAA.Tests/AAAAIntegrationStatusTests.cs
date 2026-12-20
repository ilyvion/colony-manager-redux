// AAAAIntegrationStatusTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.AAAA.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class AAAAIntegrationStatusTests
{
    [Test]
    public static void TheIntegrationIsActiveWithoutProblems()
    {
        Expect.AreEqual(0, ModIntegrations.AAAA.Problems.Count);
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.AAAA.Status);
    }
}
