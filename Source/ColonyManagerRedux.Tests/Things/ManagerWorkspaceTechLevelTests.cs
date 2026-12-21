// ManagerWorkspaceTechLevelTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The tech level of the research that unlocks each manager workspace.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ManagerWorkspaceTechLevelTests
{
    [TestCase("CMR_ManagingSpot", ExpectedResult = TechLevel.Neolithic)]
    [TestCase("CM_BasicManagerStation", ExpectedResult = TechLevel.Medieval)]
    [TestCase("CM_ManagerStation", ExpectedResult = TechLevel.Industrial)]
    [TestCase("CM_AIManager", ExpectedResult = TechLevel.Spacer)]
    public static TechLevel WorkspaceNeedsResearchOfTechLevel(string workspaceDefName) =>
        DefDatabase<ThingDef>
            .GetNamed(workspaceDefName)
            .researchPrerequisites.Max(research => research.techLevel);
}
