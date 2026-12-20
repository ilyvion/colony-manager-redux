// ModIntegrationsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using System.Xml.Linq;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ModIntegrationsTests
{
    [Test]
    public static void StatusIsNotInstalledWhileTheModIsNotInstalled() =>
        Expect.AreEqual(
            ModIntegrationStatus.NotInstalled,
            ModIntegrations.StatusFor(
                modInstalled: false,
                modActive: false,
                assemblyLoaded: false,
                problemCount: 1
            )
        );

    [Test]
    public static void AnIntegrationForAModThatIsNotInstalledIsNotInstalled() =>
        Expect.AreEqual(
            ModIntegrationStatus.NotInstalled,
            new ModIntegration("Test", "test.no.such.mod", 0, null).Status
        );

    [Test]
    public static void AnIntegrationForAnInstalledInactiveModIsInactive() =>
        Expect.AreEqual(
            ModIntegrationStatus.Inactive,
            new ModIntegration("Test", InstalledInactiveMod().PackageIdNonUnique, 0, null).Status
        );

    private static ModMetaData InstalledInactiveMod() =>
        ModLister.AllInstalledMods.FirstOrDefault(m =>
            !m.Official && !ModsConfig.IsActive(m.PackageIdNonUnique)
        ) ?? throw new InvalidOperationException("No installed mod is inactive.");

    [Test]
    public static void EveryIntegrationInstalledFromTheWorkshopHasItsWorkshopId()
    {
        foreach (var integration in ModIntegrations.All)
        {
            var mod = ModLister.GetModWithIdentifier(integration.PackageId, true);
            if (mod?.OnSteamWorkshop == true)
            {
                Expect.AreEqual(
                    mod.RootDir.Name,
                    integration.WorkshopId.ToString(CultureInfo.InvariantCulture),
                    integration.PackageId
                );
            }
        }
    }

    [Test]
    public static void TheWorkshopUrlOpensTheModsWorkshopPage() =>
        Expect.AreEqual(
            "https://steamcommunity.com/sharedfiles/filedetails/?id=2830943477",
            ModIntegrations.AnimalGenetics.WorkshopUrl
        );

    [Test]
    public static void StatusIsInactiveWhileTheModIsInactive() =>
        Expect.AreEqual(
            ModIntegrationStatus.Inactive,
            ModIntegrations.StatusFor(
                modInstalled: true,
                modActive: false,
                assemblyLoaded: false,
                problemCount: 1
            )
        );

    [Test]
    public static void StatusIsNotLoadedWhenTheAssemblyDidNotLoad() =>
        Expect.AreEqual(
            ModIntegrationStatus.NotLoaded,
            ModIntegrations.StatusFor(
                modInstalled: true,
                modActive: true,
                assemblyLoaded: false,
                problemCount: 0
            )
        );

    [Test]
    public static void StatusIsFailedWhenProblemsWereReported() =>
        Expect.AreEqual(
            ModIntegrationStatus.Failed,
            ModIntegrations.StatusFor(
                modInstalled: true,
                modActive: true,
                assemblyLoaded: true,
                problemCount: 1
            )
        );

    [Test]
    public static void StatusIsActiveWhenLoadedWithoutProblems() =>
        Expect.AreEqual(
            ModIntegrationStatus.Active,
            ModIntegrations.StatusFor(
                modInstalled: true,
                modActive: true,
                assemblyLoaded: true,
                problemCount: 0
            )
        );

    [Test]
    [ErrorsAllowed("Test integration problem")]
    public static void ReportProblemListsTheProblem()
    {
        var integration = new ModIntegration("Test", "test.integration", 0, null);

        integration.ReportProblem("Test integration problem");

        Expect.AreEqual(1, integration.Problems.Count);
        Expect.AreEqual("Test integration problem", integration.Problems[0]);
    }

    [Test]
    public static void AnIntegrationWithoutAnAssemblyCountsAsLoaded() =>
        Expect.IsTrue(new ModIntegration("Test", "test.integration", 0, null).IsAssemblyLoaded);

    [Test]
    public static void AnIntegrationWhoseAssemblyIsMissingDoesNotCountAsLoaded() =>
        Expect.IsFalse(
            new ModIntegration(
                "Test",
                "test.integration",
                0,
                "ColonyManagerRedux.NoSuchIntegration"
            ).IsAssemblyLoaded
        );

    private static readonly Regex IntegrationFolder = new(@"^Integrations/([^/]+)/");

    /// <summary>
    /// Every mod <c>LoadFolders.xml</c> loads an integration folder for, mapped to the
    /// integration's folder name under <c>Integrations/</c>.
    /// </summary>
    private static Dictionary<string, string> LoadFoldersIntegrations()
    {
        var root = ColonyManagerReduxMod.Instance.Content.RootDir;
        var loadFolders = XDocument.Load(Path.Combine(root, "LoadFolders.xml"));
        var integrations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var li in loadFolders.Descendants("li"))
        {
            var packageId = (string?)li.Attribute("IfModActive");
            var match = IntegrationFolder.Match(li.Value);
            if (packageId != null && match.Success)
            {
                integrations[packageId] = match.Groups[1].Value;
            }
        }
        return integrations;
    }

    [Test]
    public static void EveryIntegrationLoadFoldersLoadsIsListed()
    {
        var expected = LoadFoldersIntegrations()
            .Keys.OrderBy(id => id, StringComparer.OrdinalIgnoreCase);
        var listed = ModIntegrations
            .All.Select(i => i.PackageId)
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase);

        Expect.AreEqual(string.Join(", ", expected), string.Join(", ", listed));
    }

    [Test]
    public static void EveryIntegrationNamesTheAssemblyItShips()
    {
        var root = ColonyManagerReduxMod.Instance.Content.RootDir;
        foreach (var (packageId, folder) in LoadFoldersIntegrations())
        {
            var assemblyName = $"ColonyManagerRedux.{folder}";
            var ships = Directory
                .EnumerateFiles(
                    Path.Combine(root, "Integrations", folder),
                    $"{assemblyName}.dll",
                    SearchOption.AllDirectories
                )
                .Any();
            var integration = ModIntegrations.All.First(i =>
                string.Equals(i.PackageId, packageId, StringComparison.OrdinalIgnoreCase)
            );

            Expect.AreEqual(ships ? assemblyName : null, integration.AssemblyName, packageId);
        }
    }
}
