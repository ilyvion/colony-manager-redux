// TargetScaler_GravshipCrew.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_5
namespace ColonyManagerRedux;

/// <summary>
/// Scales a target with the free colonists on board the colony's gravship on the map: those
/// standing on its grav engine's substructure. Counts nobody on a map without a player grav
/// engine.
/// </summary>
public sealed class TargetScaler_GravshipCrew : TargetScaler
{
    /// <inheritdoc/>
    protected override int CountNow(Manager manager)
    {
        if (!ModsConfig.OdysseyActive)
        {
            return 0;
        }
        var engine = GravshipUtility.GetPlayerGravEngine_NewTemp(manager.map);
        if (engine == null)
        {
            return 0;
        }
        var substructure = engine.ValidSubstructure;
        var count = 0;
        foreach (var pawn in manager.map.mapPawns.FreeColonistsSpawned)
        {
            if (substructure.Contains(pawn.Position))
            {
                count++;
            }
        }
        return count;
    }
}
#endif // !v1_5
