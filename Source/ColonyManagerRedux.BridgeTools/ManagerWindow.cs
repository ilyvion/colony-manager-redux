// ManagerWindow.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using RimBridgeServer.Sdk;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>Opens the Manager window on a tab, as the manager station's gizmo does.</summary>
internal static class ManagerWindow
{
    /// <param name="Tab">The tab shown, or null when it couldn't be opened.</param>
    /// <param name="DefName">The tab's <see cref="ManagerDef"/>.</param>
    /// <param name="DisabledReason">Why the tab couldn't be opened.</param>
    /// <param name="SearchApplied">Whether the tab took the search text; null when none was given.</param>
    public sealed record Shown(
        ManagerTab? Tab,
        string DefName,
        string? DisabledReason,
        bool? SearchApplied
    )
    {
        public bool Available => Tab != null;
    }

    /// <summary>
    /// Switches to <paramref name="map"/>, opens the Manager window, then shows the tab for
    /// <paramref name="def"/> (the window's current tab when null) with <paramref name="job"/>
    /// selected and its job list's search set to <paramref name="search"/> when not null.
    /// </summary>
    public static async Task<Shown> ShowAsync(
        IRimBridgeContext ctx,
        Map map,
        ManagerDef? def,
        ManagerJob? job,
        string? search,
        CancellationToken cancellationToken
    )
    {
        var manager = Manager.For(map);
        var tab = def == null ? null : manager.Tabs.FirstOrDefault(t => t.Def == def);
        if (def != null && tab == null)
        {
            return new Shown(null, def.defName, "The manager has no tab for it.", null);
        }

        _ = CameraJumper.TryHideWorld();
        if (Find.CurrentMap != map)
        {
            Current.Game.CurrentMap = map;
        }
        Find.MainTabsRoot.SetCurrentTab(ManagerMainButtonDefOf.ColonyManagerRedux_Manager);
        // PreOpen resets the window to its default tab, so the tab is chosen once it's open.
        await ctx.Game.NextFrameAsync(cancellationToken);

        tab ??= MainTabWindow_Manager.CurrentTab;
        if (!MainTabWindow_Manager.IsAvailable(tab))
        {
            return new Shown(
                null,
                tab.Def.defName,
                tab.Show ? tab.DisabledReason : "Turned off in the mod settings.",
                null
            );
        }
        MainTabWindow_Manager.GoTo(tab, job);
        bool? searchApplied = search == null ? null : TrySetJobSearch(tab, search);
        await ctx.Game.FramesAsync(2, cancellationToken);
        return new Shown(tab, tab.Def.defName, null, searchApplied);
    }

    /// <summary>
    /// Sets the search box above <paramref name="tab"/>'s job list and shows that list; false
    /// when the tab draws no such search box.
    /// </summary>
    private static bool TrySetJobSearch(ManagerTab tab, string text)
    {
        var filter = tab switch
        {
            ManagerTab_Overview overview => overview.OverviewSearchFilter,
            ManagerTab_Power or ManagerTab_Trading or ManagerTab_ImportExport => null,
            _ => tab.JobSearchFilter,
        };
        if (filter == null)
        {
            return false;
        }
        if (tab is ManagerTab_Production production)
        {
            production.ShowJobList();
        }
        else if (tab is ManagerTab_Livestock livestock)
        {
            livestock.ShowJobList();
        }
        filter.Text = text;
        return true;
    }
}
