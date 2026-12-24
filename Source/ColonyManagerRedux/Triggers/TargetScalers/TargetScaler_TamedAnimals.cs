// TargetScaler_TamedAnimals.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Scales a target with the colony's tamed animals on the map: all of them, those of a diet (such
/// as herbivores) or those of one race.
/// </summary>
public sealed class TargetScaler_TamedAnimals : TargetScaler
{
    /// <summary>
    /// Which of the tamed animals count.
    /// </summary>
    public enum AnimalSelection
    {
        /// <summary>
        /// Every tamed animal.
        /// </summary>
        All,

        /// <summary>
        /// The tamed animals whose diet is <see cref="Diet"/>.
        /// </summary>
        Diet,

        /// <summary>
        /// The tamed animals of race <see cref="Race"/>.
        /// </summary>
        Race,
    }

    /// <summary>
    /// The diets offered in the menu.
    /// </summary>
    public static readonly IReadOnlyList<DietCategory> DietsInMenu =
    [
        DietCategory.Herbivorous,
        DietCategory.Dendrovorous,
        DietCategory.Ovivorous,
        DietCategory.Omnivorous,
        DietCategory.Carnivorous,
    ];

    private AnimalSelection selection;
    private DietCategory diet = DietCategory.Herbivorous;
    private ThingDef? race;

    // the def name the race was saved with, if it isn't loaded
    private string? missingRaceName;

    /// <summary>
    /// Gets which of the tamed animals count: all of them while the chosen race isn't loaded. Set
    /// it with <see cref="SelectAll"/>, <see cref="SelectDiet"/> or <see cref="SelectRace"/>.
    /// </summary>
    public AnimalSelection Selection =>
        selection == AnimalSelection.Race && race == null ? AnimalSelection.All : selection;

    /// <summary>
    /// Gets the diet counted when <see cref="Selection"/> is <see cref="AnimalSelection.Diet"/>.
    /// </summary>
    public DietCategory Diet => diet;

    /// <summary>
    /// Gets the race counted when <see cref="Selection"/> is <see cref="AnimalSelection.Race"/>.
    /// </summary>
    public ThingDef? Race => race;

    /// <summary>
    /// Counts every tamed animal.
    /// </summary>
    public void SelectAll()
    {
        selection = AnimalSelection.All;
        Invalidate();
    }

    /// <summary>
    /// Counts the tamed animals whose diet is <paramref name="value"/>.
    /// </summary>
    public void SelectDiet(DietCategory value)
    {
        selection = AnimalSelection.Diet;
        diet = value;
        Invalidate();
    }

    /// <summary>
    /// Counts the tamed animals of race <paramref name="value"/>.
    /// </summary>
    public void SelectRace(ThingDef value)
    {
        ArgumentNullException.ThrowIfNull(value);
        selection = AnimalSelection.Race;
        race = value;
        missingRaceName = null;
        Invalidate();
    }

    /// <summary>
    /// Gets whether <paramref name="animal"/> counts.
    /// </summary>
    public bool Counts(Pawn animal)
    {
        ArgumentNullException.ThrowIfNull(animal);
        return Selection switch
        {
            AnimalSelection.Diet => animal.RaceProps.ResolvedDietCategory == diet,
            AnimalSelection.Race => animal.def == race,
            AnimalSelection.All => true,
            _ => true,
        };
    }

    /// <inheritdoc/>
    protected override int CountNow(Manager manager)
    {
        var count = 0;
        foreach (var animal in manager.map.mapPawns.SpawnedColonyAnimals)
        {
            if (Counts(animal))
            {
                count++;
            }
        }
        return count;
    }

    /// <inheritdoc/>
    public override string UnitLabel =>
        Selection switch
        {
            AnimalSelection.Diet => LanguageData.Threshold.Scaled.Animals.DietSingular(diet),
            AnimalSelection.Race when race != null => race.label,
            AnimalSelection.All or AnimalSelection.Race => base.UnitLabel,
            _ => base.UnitLabel,
        };

    /// <inheritdoc/>
    public override string UnitLabelPlural =>
        Selection switch
        {
            AnimalSelection.Diet => LanguageData.Threshold.Scaled.Animals.DietPlural(diet),
            AnimalSelection.Race when race != null => Find.ActiveLanguageWorker.Pluralize(
                race.label
            ),
            AnimalSelection.All or AnimalSelection.Race => base.UnitLabelPlural,
            _ => base.UnitLabelPlural,
        };

    private string SelectionLabel => GenText.CapitalizeFirst(UnitLabelPlural);

    /// <inheritdoc/>
    public override int ConfigRows => 1;

    /// <inheritdoc/>
    public override IEnumerable<string> ConfigLabels =>
        [LanguageData.Threshold.Scaled.Animals.Count.Self];

    // the races of the map's tamed animals, or without a map every animal race, and the counted
    // race, by label
    internal IEnumerable<ThingDef> RacesInMenu(Manager? manager)
    {
        var races = new HashSet<ThingDef>();
        if (manager != null)
        {
            foreach (var animal in manager.map.mapPawns.SpawnedColonyAnimals)
            {
                _ = races.Add(animal.def);
            }
        }
        else
        {
            races.UnionWith(
                DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.race?.Animal == true)
            );
        }
        if (race != null)
        {
            _ = races.Add(race);
        }
        return races.OrderBy(r => r.label);
    }

    /// <inheritdoc/>
    public override IEnumerable<string> ConfigMenuChoices(Manager? manager)
    {
        yield return GenText.CapitalizeFirst(def.PluralLabel);
        foreach (var menuDiet in DietsInMenu)
        {
            yield return LanguageData
                .Threshold.Scaled.Animals.DietPlural(menuDiet)
                .CapitalizeFirst();
        }
        foreach (var menuRace in RacesInMenu(manager))
        {
            yield return menuRace.LabelCap;
        }
    }

    /// <summary>
    /// Draws a menu to choose which tamed animals count: all of them, a diet, or the race of one
    /// of the map's tamed animals (without a map, any animal race).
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
                LanguageData.Threshold.Scaled.Animals.Count.Self,
                SelectionLabel,
                LanguageData.Threshold.Scaled.Animals.Count.Tip
            )
        )
        {
            List<FloatMenuOption> options =
            [
                new(GenText.CapitalizeFirst(def.PluralLabel), SelectAll),
                .. DietsInMenu.Select(menuDiet => new FloatMenuOption(
                    LanguageData.Threshold.Scaled.Animals.DietPlural(menuDiet).CapitalizeFirst(),
                    () => SelectDiet(menuDiet)
                )),
                .. RacesInMenu(manager)
                    .Select(menuRace => new FloatMenuOption(
                        menuRace.LabelCap,
                        () => SelectRace(menuRace),
                        menuRace
                    )),
            ];
            Find.WindowStack.Add(new FloatMenu(options));
        }
        pos.y += entryHeight + rowGap;
    }

    /// <inheritdoc/>
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref selection, "selection");
        Scribe_Values.Look(ref diet, "diet", DietCategory.Herbivorous);
        if (Scribe.mode == LoadSaveMode.Saving && race == null && missingRaceName != null)
        {
            // Saved the way the def would be, so the race counts again once it is loaded again.
            Scribe_Values.Look(ref missingRaceName, "race");
            return;
        }

        var missingName = ScribeMissingUtility.LookDefOrMissingName(ref race, "race");
        if (Scribe.mode != LoadSaveMode.LoadingVars)
        {
            return;
        }
        missingRaceName = missingName;
        if (missingRaceName != null && selection == AnimalSelection.Race)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"The race {missingRaceName} that a target scales with is no longer loaded; "
                    + "scaling the target with all tamed animals until it is loaded again."
            );
        }
    }
}
