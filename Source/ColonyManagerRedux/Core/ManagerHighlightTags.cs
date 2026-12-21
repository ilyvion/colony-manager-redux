// ManagerHighlightTags.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// The tags a <see cref="ConceptDef"/>'s <see cref="ConceptDef.highlightTags"/> can name to have a
/// part of the manager window highlighted.
/// </summary>
internal static class ManagerHighlightTags
{
    public const string LeftTabs = "ColonyManagerRedux-Tabs-Left";
    public const string MiddleTabs = "ColonyManagerRedux-Tabs-Middle";
    public const string RightTabs = "ColonyManagerRedux-Tabs-Right";

    public const string JobList = "ColonyManagerRedux-JobList";
    public const string NewJobButton = "ColonyManagerRedux-NewJobButton";
    public const string ManageButton = "ColonyManagerRedux-ManageButton";
    public const string UpdateInterval = "ColonyManagerRedux-UpdateInterval";
    public const string JobOrder = "ColonyManagerRedux-JobOrder";

    private static readonly Dictionary<ManagerDef, string> _tabNotCurrentTags = [];
    private static readonly Dictionary<string, string> _sectionTags = [];

    /// <summary>The tag of the icon of <paramref name="def"/>'s tab while another tab is open.</summary>
    public static string TabNotCurrent(ManagerDef def)
    {
        if (!_tabNotCurrentTags.TryGetValue(def, out var tag))
        {
            _tabNotCurrentTags[def] = tag = $"ColonyManagerRedux-Tab-{def.defName}-NotCurrent";
        }
        return tag;
    }

    /// <summary>The tag of the sections named <paramref name="section"/>.</summary>
    public static string Section(string section)
    {
        if (!_sectionTags.TryGetValue(section, out var tag))
        {
            _sectionTags[section] = tag = $"ColonyManagerRedux-Section-{section}";
        }
        return tag;
    }
}
