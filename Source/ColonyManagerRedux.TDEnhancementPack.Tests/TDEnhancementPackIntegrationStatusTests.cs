// TDEnhancementPackIntegrationStatusTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.TDEnhancementPack.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class TDEnhancementPackIntegrationStatusTests
{
    [Test]
    public static void TheIntegrationIsActiveWithoutProblems()
    {
        Expect.AreEqual(0, ModIntegrations.TDEnhancementPack.Problems.Count);
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.TDEnhancementPack.Status);
    }
}
