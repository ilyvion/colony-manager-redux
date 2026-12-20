// AnimalGeneticsIntegrationStatusTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.AnimalGenetics.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class AnimalGeneticsIntegrationStatusTests
{
    [Test]
    public static void TheIntegrationIsActiveWithoutProblems()
    {
        Expect.AreEqual(0, ModIntegrations.AnimalGenetics.Problems.Count);
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.AnimalGenetics.Status);
    }
}
