// TargetScaler_Colonists.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Scales a target with the map's free colonists (slaves included), and if asked for, the
/// colony's prisoners and guests, as <see cref="Manager.Population"/> counts them.
/// </summary>
public sealed class TargetScaler_Colonists : TargetScaler
{
    /// <summary>
    /// Who the scaler counts.
    /// </summary>
    public enum CountedPeople
    {
        /// <summary>
        /// Only the colonists.
        /// </summary>
        Colonists,

        /// <summary>
        /// The colonists and the colony's prisoners.
        /// </summary>
        ColonistsAndPrisoners,

        /// <summary>
        /// The colonists and the colony's guests.
        /// </summary>
        ColonistsAndGuests,

        /// <summary>
        /// The colonists, prisoners and guests.
        /// </summary>
        Everyone,
    }

    private static readonly CountedPeople[] CountedPeopleInMenu =
    [
        CountedPeople.Colonists,
        CountedPeople.ColonistsAndPrisoners,
        CountedPeople.ColonistsAndGuests,
        CountedPeople.Everyone,
    ];

    private bool countsPrisoners;

    /// <summary>
    /// Gets or sets whether the colony's prisoners count as well.
    /// </summary>
    public bool CountsPrisoners
    {
        get => countsPrisoners;
        set => countsPrisoners = value;
    }

    private bool countsGuests;

    /// <summary>
    /// Gets or sets whether the colony's guests count as well.
    /// </summary>
    public bool CountsGuests
    {
        get => countsGuests;
        set => countsGuests = value;
    }

    /// <summary>
    /// Gets or sets <see cref="CountsPrisoners"/> and <see cref="CountsGuests"/> together.
    /// </summary>
    public CountedPeople Counted
    {
        get =>
            (countsPrisoners, countsGuests) switch
            {
                (true, true) => CountedPeople.Everyone,
                (true, false) => CountedPeople.ColonistsAndPrisoners,
                (false, true) => CountedPeople.ColonistsAndGuests,
                _ => CountedPeople.Colonists,
            };
        set
        {
            countsPrisoners =
                value is CountedPeople.ColonistsAndPrisoners or CountedPeople.Everyone;
            countsGuests = value is CountedPeople.ColonistsAndGuests or CountedPeople.Everyone;
        }
    }

    /// <summary>
    /// Gets the count from <see cref="Manager.Population"/>, which caches it.
    /// </summary>
    public override int Count(Manager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return CountNow(manager);
    }

    /// <inheritdoc/>
    protected override int CountNow(Manager manager) =>
        manager.Population.Count(countsPrisoners, countsGuests);

    /// <inheritdoc/>
    public override void Invalidate() { }

    /// <summary>
    /// Describes the count as colonists, or as people if anyone else counts, such as "10 people".
    /// </summary>
    public override string CountLabel(Manager manager, int count) =>
        FormatCount(count, countsPrisoners || countsGuests);

    /// <summary>
    /// Describes the count with who it's made of, such as "10 (7 colonists, 2 prisoners, 1 guest)".
    /// </summary>
    public override string FormulaCountLabel(Manager manager, int count)
    {
        ArgumentNullException.ThrowIfNull(manager);
        var population = manager.Population;
        return FormatBreakdown(
            population.Colonists,
            countsPrisoners ? population.Prisoners : null,
            countsGuests ? population.Guests : null
        );
    }

    // the count as colonists, or summed up as people if anyone besides colonists is counted
    internal static string FormatCount(int count, bool countsOthers) =>
        countsOthers
            ? CountOf(
                count,
                n => LanguageData.Threshold.Scaled.People.Person(n),
                n => LanguageData.Threshold.Scaled.People.Persons(n)
            )
            : CountOf(
                count,
                n => LanguageData.Threshold.Scaled.People.Colonist(n),
                n => LanguageData.Threshold.Scaled.People.Colonists(n)
            );

    // the colonists, and the prisoners and guests if they're counted, with their total
    internal static string FormatBreakdown(int colonists, int? prisoners, int? guests)
    {
        var people = FormatCount(colonists, false);
        if (prisoners == null && guests == null)
        {
            return people;
        }
        List<string> parts = [people];
        if (prisoners != null)
        {
            parts.Add(
                CountOf(
                    prisoners.Value,
                    n => LanguageData.Threshold.Scaled.People.Prisoner(n),
                    n => LanguageData.Threshold.Scaled.People.Prisoners(n)
                )
            );
        }
        if (guests != null)
        {
            parts.Add(
                CountOf(
                    guests.Value,
                    n => LanguageData.Threshold.Scaled.People.Guest(n),
                    n => LanguageData.Threshold.Scaled.People.Guests(n)
                )
            );
        }
        return LanguageData.Threshold.Scaled.Breakdown(
            colonists + (prisoners ?? 0) + (guests ?? 0),
            parts.ToCommaList()
        );
    }

    private static string CountOf(int count, Func<int, string> one, Func<int, string> many) =>
        count == 1 ? one(count) : many(count);

    /// <inheritdoc/>
    public override int ConfigRows => 1;

    /// <inheritdoc/>
    public override IEnumerable<string> ConfigLabels =>
        [LanguageData.Threshold.Scaled.People.Count.Self];

    /// <inheritdoc/>
    public override IEnumerable<string> ConfigMenuChoices(Manager? manager) =>
        CountedPeopleInMenu.Select(people =>
            (string)LanguageData.Threshold.Scaled.People.Count.Of(people)
        );

    /// <summary>
    /// Draws a menu to choose <see cref="Counted"/>.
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
        if (
            DrawMenuRow(
                new Rect(pos.x, pos.y, width, entryHeight),
                labelWidth,
                LanguageData.Threshold.Scaled.People.Count.Self,
                LanguageData.Threshold.Scaled.People.Count.Of(Counted),
                LanguageData.Threshold.Scaled.People.Count.Tip
            )
        )
        {
            Find.WindowStack.Add(
                new FloatMenu([
                    .. CountedPeopleInMenu.Select(people => new FloatMenuOption(
                        LanguageData.Threshold.Scaled.People.Count.Of(people),
                        () => Counted = people
                    )),
                ])
            );
        }
        pos.y += entryHeight + rowGap;
    }

    /// <inheritdoc/>
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref countsPrisoners, "countsPrisoners");
        Scribe_Values.Look(ref countsGuests, "countsGuests");
    }
}
