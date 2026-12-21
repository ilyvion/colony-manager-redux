// ModIntegrations.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// The state of one of the mod's integrations with another mod.
/// </summary>
internal enum ModIntegrationStatus
{
    /// <summary>
    /// The other mod isn't installed.
    /// </summary>
    NotInstalled,

    /// <summary>
    /// The other mod is installed but isn't active, so the integration isn't loaded.
    /// </summary>
    Inactive,

    /// <summary>
    /// The other mod is active and the integration loaded without problems.
    /// </summary>
    Active,

    /// <summary>
    /// The other mod is active, but the integration's assembly didn't load.
    /// </summary>
    NotLoaded,

    /// <summary>
    /// The integration loaded, but reported problems, such as a patch that couldn't be applied.
    /// </summary>
    Failed,
}

/// <summary>
/// One of the mod's integrations with another mod, loaded through <c>LoadFolders.xml</c> while
/// that mod is active.
/// </summary>
/// <param name="label">The other mod's name.</param>
/// <param name="packageId">The other mod's package id.</param>
/// <param name="workshopId">The other mod's Steam Workshop id.</param>
/// <param name="assemblyName">
/// The name of the integration's assembly, or <see langword="null"/> for an integration without
/// one.
/// </param>
internal sealed class ModIntegration(
    string label,
    string packageId,
    ulong workshopId,
    string? assemblyName
)
{
    private readonly List<string> _problems = [];

    internal string Label { get; } = label;

    internal string PackageId { get; } = packageId;

    internal ulong WorkshopId { get; } = workshopId;

    internal string? AssemblyName { get; } = assemblyName;

    internal IReadOnlyList<string> Problems => _problems;

    internal string WorkshopUrl =>
        $"https://steamcommunity.com/sharedfiles/filedetails/?id={WorkshopId}";

    internal bool IsModInstalled => ModLister.GetModWithIdentifier(PackageId, true) != null;

    internal bool IsModActive => ModsConfig.IsActive(PackageId);

    internal bool IsAssemblyLoaded =>
        AssemblyName == null
        || ColonyManagerReduxMod.Instance.Content.assemblies.loadedAssemblies.Any(a =>
            a.GetName().Name == AssemblyName
        );

    internal ModIntegrationStatus Status =>
        ModIntegrations.StatusFor(IsModInstalled, IsModActive, IsAssemblyLoaded, _problems.Count);

    /// <summary>
    /// Logs <paramref name="problem"/> as an error and lists it in the settings' integration
    /// status.
    /// </summary>
    internal void ReportProblem(string problem)
    {
        _problems.Add(problem);
        ColonyManagerReduxMod.Instance.LogError(problem);
    }

    /// <summary>
    /// Applies <paramref name="assembly"/>'s Harmony patches, reporting a failure as a problem.
    /// </summary>
    internal void PatchAll(Harmony harmony, Assembly assembly)
    {
        try
        {
            harmony.PatchAll(assembly);
        }
        catch (Exception e)
        {
            ReportProblem($"Could not apply the {Label} integration's patches: {e}");
        }
    }
}

/// <summary>
/// The mod's integrations with other mods.
/// </summary>
internal static class ModIntegrations
{
    internal static readonly ModIntegration AAAA = new(
        "AAAA (Allowed Area Automatic Adapter)",
        "seekiworksmod.no17",
        3264193512,
        "ColonyManagerRedux.AAAA"
    );

    internal static readonly ModIntegration AnimalGenetics = new(
        "Animal Genetics",
        "Mlie.AnimalGenetics",
        2830943477,
        "ColonyManagerRedux.AnimalGenetics"
    );

    internal static readonly ModIntegration EasyUpgrades = new(
        "Easy Upgrades",
        "Mlie.EasyUpgrades",
        2904429048,
        null
    );

    internal static readonly ModIntegration EndlessGrowth = new(
        "EndlessGrowth",
        "SlimeSenpai.EndlessGrowth",
        2894401734,
        "ColonyManagerRedux.EndlessGrowth"
    );

    internal static readonly ModIntegration KillForMe = new(
        "Kill For Me",
        "aRandomKiwi.KillForMe",
        1629854111,
        null
    );

    internal static readonly ModIntegration NiceBillTab = new(
        "Nice Bill Tab",
        "Andromeda.NiceBillTab",
        3520130671,
        "ColonyManagerRedux.NiceBillTab"
    );

    internal static readonly ModIntegration RealisticOrbitalTrade = new(
        "Realistic Orbital Trade",
        "ilyvion.RealisticOrbitalTrade",
        3236257897,
        "ColonyManagerRedux.RealisticOrbitalTrade"
    );

    internal static readonly ModIntegration TDEnhancementPack = new(
        "TD Enhancement Pack",
        "MemeGoddess.TDPack",
        3525414162,
        "ColonyManagerRedux.TDEnhancementPack"
    );

    internal static readonly IReadOnlyList<ModIntegration> All =
    [
        AAAA,
        AnimalGenetics,
        EasyUpgrades,
        EndlessGrowth,
        KillForMe,
        NiceBillTab,
        RealisticOrbitalTrade,
        TDEnhancementPack,
    ];

    internal static ModIntegrationStatus StatusFor(
        bool modInstalled,
        bool modActive,
        bool assemblyLoaded,
        int problemCount
    ) =>
        !modInstalled ? ModIntegrationStatus.NotInstalled
        : !modActive ? ModIntegrationStatus.Inactive
        : !assemblyLoaded ? ModIntegrationStatus.NotLoaded
        : problemCount > 0 ? ModIntegrationStatus.Failed
        : ModIntegrationStatus.Active;
}
