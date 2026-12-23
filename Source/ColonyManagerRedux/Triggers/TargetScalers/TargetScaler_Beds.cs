// TargetScaler_Beds.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Scales a target with the colony's beds on the map, of the kinds asked for. Each bed counts as
/// many times as it has sleeping places, so a double bed counts twice.
/// </summary>
public sealed class TargetScaler_Beds : TargetScaler
{
    /// <summary>
    /// The kinds of bed that can count. Each bed is of exactly one kind.
    /// </summary>
    [Flags]
    public enum BedKinds
    {
        /// <summary>
        /// No kind.
        /// </summary>
        None = 0,

        /// <summary>
        /// Colonists' beds that aren't medical beds or cribs.
        /// </summary>
        Colonist = 1,

        /// <summary>
        /// Prisoners' beds that aren't medical beds.
        /// </summary>
        Prisoner = 2,

        /// <summary>
        /// Slaves' beds that aren't medical beds.
        /// </summary>
        Slave = 4,

        /// <summary>
        /// Medical beds, whoever they're for.
        /// </summary>
        Medical = 8,

        /// <summary>
        /// Animal beds that aren't medical beds.
        /// </summary>
        Animal = 16,

        /// <summary>
        /// Colonists' cribs that aren't medical beds.
        /// </summary>
        Crib = 32,
    }

    /// <summary>
    /// Every bed kind, in the order their toggles are drawn.
    /// </summary>
    public static readonly IReadOnlyList<BedKinds> AllKinds =
    [
        BedKinds.Colonist,
        BedKinds.Prisoner,
        BedKinds.Slave,
        BedKinds.Medical,
        BedKinds.Animal,
        BedKinds.Crib,
    ];

    private BedKinds counted = BedKinds.Colonist;

    /// <summary>
    /// Gets or sets the kinds of bed that count.
    /// </summary>
    public BedKinds Counted
    {
        get => counted;
        set
        {
            if (counted != value)
            {
                counted = value;
                Invalidate();
            }
        }
    }

    /// <summary>
    /// Gets the kind of <paramref name="bed"/>.
    /// </summary>
    public static BedKinds KindOf(Building_Bed bed)
    {
        ArgumentNullException.ThrowIfNull(bed);
        return KindOf(
            bed.Medical,
            bed.def.building.bed_humanlike,
            bed.ForHumanBabies,
            bed.ForOwnerType
        );
    }

    internal static BedKinds KindOf(
        bool medical,
        bool humanlike,
        bool forHumanBabies,
        BedOwnerType ownerType
    ) =>
        medical ? BedKinds.Medical
        : !humanlike ? BedKinds.Animal
        : ownerType == BedOwnerType.Prisoner ? BedKinds.Prisoner
        : ownerType == BedOwnerType.Slave ? BedKinds.Slave
        : forHumanBabies ? BedKinds.Crib
        : BedKinds.Colonist;

    /// <inheritdoc/>
    protected override int CountNow(Manager manager)
    {
        var count = 0;
        foreach (var bed in manager.map.listerBuildings.AllBuildingsColonistOfClass<Building_Bed>())
        {
            if ((counted & KindOf(bed)) != 0)
            {
                count += bed.SleepingSlotsCount;
            }
        }
        return count;
    }

    // the kinds whose toggles are drawn: those of a DLC only while it's active, and any that count
    private IEnumerable<BedKinds> KindsShown =>
        AllKinds.Where(kind =>
            (counted & kind) != 0
            || (
                (kind != BedKinds.Slave || ModsConfig.IdeologyActive)
                && (kind != BedKinds.Crib || ModsConfig.BiotechActive)
            )
        );

    /// <inheritdoc/>
    public override int ConfigRows => KindsShown.Count();

    /// <summary>
    /// Draws a toggle for each kind of bed.
    /// </summary>
    public override void DrawConfig(
        ref Vector2 pos,
        float width,
        float entryHeight,
        float rowGap,
        float labelWidth,
        Manager? manager
    )
    {
        foreach (var kind in KindsShown.ToList())
        {
            var on = (counted & kind) != 0;
            var rect = new Rect(pos.x, pos.y, width, entryHeight);
            Utilities.DrawToggle(
                rect,
                LanguageData.Threshold.Scaled.Beds.KindLabel(kind),
                LanguageData.Threshold.Scaled.Beds.KindTip(kind),
                ref on
            );
            Counted = on ? counted | kind : counted & ~kind;
            pos.y += entryHeight + rowGap;
        }
    }

    /// <inheritdoc/>
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref counted, "counted", BedKinds.Colonist);
    }
}
