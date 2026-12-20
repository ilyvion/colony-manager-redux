// AreaFilter_TDEnhancementPack.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using TD_Enhancement_Pack;

namespace ColonyManagerRedux.TDEnhancementPack;

/// <summary>
/// Hides the areas TD Enhancement Pack marks as not for colonists or not for animals from the
/// selectors for that purpose, while its 'area for types' setting is on.
/// </summary>
public sealed class AreaFilter_TDEnhancementPack : AreaFilter
{
    /// <inheritdoc/>
    public override bool Allows(Area area, AreaPurpose purpose)
    {
        ArgumentNullException.ThrowIfNull(area);

        if (purpose == AreaPurpose.Any || !TD_Enhancement_Pack.Mod.settings.areaForTypes)
        {
            return true;
        }

        var comp = area.Map.GetComponent<MapComponent_AreaOrder>();
        return comp == null
            || purpose switch
            {
                AreaPurpose.Colonists => !comp.notForColonists.Contains(area),
                AreaPurpose.Animals => !comp.notForAnimals.Contains(area),
                AreaPurpose.Any => true,
                _ => true,
            };
    }
}
