// ManagerTab_Hunting.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Text;
using static ColonyManagerRedux.Constants;
using static ColonyManagerRedux.Managers.ManagerJob_Hunting;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerTab_Hunting(Manager manager) : ManagerTab<ManagerJob_Hunting>(manager)
{
    public ManagerJob_Hunting SelectedHuntingJob => SelectedJob!;

    private const string HuntingOptions = "Hunting.Options";

    private readonly QuickSearchWidget _animalSearch = new();

    protected override void DoMainContent(Rect rect)
    {
        // layout: settings | animals
        // draw background
        Widgets.DrawMenuSection(rect);

        // rects
        var optionsColumnRect = new Rect(
            rect.xMin,
            rect.yMin,
            rect.width * 3 / 5f,
            rect.height - Margin - ButtonSize.y
        );
        var animalsColumnRect = new Rect(
            optionsColumnRect.xMax,
            rect.yMin,
            rect.width * 2 / 5f,
            rect.height - Margin - ButtonSize.y
        );
        var buttonRect = new Rect(
            rect.xMax - ButtonSize.x,
            rect.yMax - ButtonSize.y,
            ButtonSize.x - Margin,
            ButtonSize.y - Margin
        );

        // options
        Widgets_Section.BeginSectionColumn(
            optionsColumnRect,
            HuntingOptions,
            out var position,
            out var width
        );
        DrawSection(
            HuntingOptions,
            "TargetResource",
            ref position,
            width,
            DrawTargetResource,
            LanguageData.Hunting.TargetResource.Self
        );
        DrawSection(
            HuntingOptions,
            "Threshold",
            ref position,
            width,
            DrawThresholdSettings,
            LanguageData.Threshold.Self
        );
        if (KillForMeAvailable)
        {
            DrawSection(HuntingOptions, "UseKillForMe", ref position, width, DrawUseKillForMe);
        }
        DrawSection(HuntingOptions, "UnforbidCorpses", ref position, width, DrawUnforbidCorpses);
        DrawSection(
            HuntingOptions,
            "HuntingGrounds",
            ref position,
            width,
            DrawHuntingGrounds,
            LanguageData.Hunting.AreaRestriction
        );
        Widgets_Section.EndSectionColumn(HuntingOptions, position);

        // animals
        Widgets_Section.BeginSectionColumn(
            animalsColumnRect,
            "Hunting.Animals",
            out position,
            out width
        );
        var (refresh, toggleLock) = Utilities_TargetList.DrawHeaderButtons(
            position,
            width,
            SelectedHuntingJob.AnimalsLockedToMap
        );
        if (refresh)
        {
            SelectedHuntingJob.RefreshAllAnimals();
        }
        if (toggleLock)
        {
            SelectedHuntingJob.AnimalsLockedToMap = !SelectedHuntingJob.AnimalsLockedToMap;
        }

        Widgets_Section.Section(
            ref position,
            width,
            DrawAnimalShortcuts,
            LanguageData.Hunting.Animals
        );
        Widgets_Section.Section(ref position, width, DrawAnimalList);
        Widgets_Section.EndSectionColumn("Hunting.Animals", position);

        DrawManageDeleteButton(buttonRect);
    }

    public float DrawAnimalList(Vector2 pos, float width)
    {
        var allowedAnimals = SelectedHuntingJob.AllowedAnimals;

        return Utilities.DrawToggleDefList(
            pos,
            width,
            SelectedHuntingJob.AllAnimals,
            allowedAnimals.Contains,
            (animalDef, allow) => SelectedHuntingJob.SetAnimalAllowed(animalDef, allow),
            animalDef => animalDef.LabelCap,
            animalDef => GetAnimalKindTipSignal(animalDef, SelectedHuntingJob.TargetResource),
            (rect, animalDef) => Widgets.InfoCardButton(rect, animalDef.race),
            DrawAnimalListExtraIcons,
            _animalSearch
        );
    }

    private float DrawAnimalListExtraIcons(Rect toggleRect, PawnKindDef animalDef, bool allowed)
    {
        var iconsXMin = toggleRect.xMax;
        var iconRect = new Rect(
            toggleRect.xMax - (2 * (SmallIconSize + Margin)) - Margin,
            toggleRect.yMin + ((toggleRect.height - SmallIconSize) / 2),
            SmallIconSize,
            SmallIconSize
        );

        var targetResource = SelectedHuntingJob.TargetResource;
        if (LacksTargetResource(animalDef, targetResource))
        {
            var resourceIcon =
                targetResource == HuntingTargetResource.Meat
                    ? ThingCategoryDefOf.MeatRaw.icon
                    : ThingCategoryDefOf.Leathers.icon;
            var color = GUI.color;
            GUI.color = allowed ? Color.white : Color.grey;
            GUI.DrawTexture(iconRect, resourceIcon);
            GUI.color = color;
            Widgets.DrawLine(
                new Vector2(iconRect.xMin, iconRect.yMax),
                new Vector2(iconRect.xMax, iconRect.yMin),
                allowed ? Color.red : Color.grey,
                2f
            );

            TooltipHandler.TipRegion(
                iconRect,
                LanguageData.Hunting.NoTargetResource.Tip(
                    LanguageData
                        .Hunting.TargetResource.Of(targetResource)
                        .RawText.ToLower(CultureInfo.CurrentCulture)
                )
            );

            iconsXMin = iconRect.xMin;
            iconRect.x -= Margin + SmallIconSize;
        }

        // if aggressive, draw warning icon
        if (animalDef.RaceProps.manhunterOnDamageChance >= 0.1)
        {
            var color = GUI.color;
            GUI.color = Utilities_Hunting.GetManhunterIconColor(
                allowed,
                animalDef.RaceProps.manhunterOnDamageChance
            );
            GUI.DrawTexture(iconRect, Resources.ClawIcon);
            GUI.color = color;

            iconsXMin = iconRect.xMin;
            iconRect.x -= Margin + SmallIconSize;
        }

        if (ModsConfig.IdeologyActive)
        {
            _venerationCoverage.GetCoverage(
                animalDef.race,
                out var atLeastOneVenerated,
                out var allVenerated
            );

            if (atLeastOneVenerated)
            {
                var color = GUI.color;
                GUI.color = Utilities_Hunting.GetVeneratedIconColor(allowed, allVenerated);
                GUI.DrawTexture(iconRect, Resources.Venerated);
                GUI.color = color;

                TooltipHandler.TipRegion(
                    iconRect,
                    LanguageData.Hunting.VeneratedAnimal.Tip(
                        allVenerated ? LanguageData.Misc.All : LanguageData.Misc.Some
                    )
                );

                iconsXMin = iconRect.xMin;
                iconRect.x -= Margin + SmallIconSize;
            }
        }

        return iconsXMin;
    }

    private readonly VenerationCoverageCache _venerationCoverage =
        VenerationCoverageCache.ForFreeColonistsOf(manager.map);

    private bool IsVenerated(PawnKindDef animalDef)
    {
        if (!ModsConfig.IdeologyActive)
        {
            return false;
        }

        _venerationCoverage.GetCoverage(animalDef.race, out var atLeastOneVenerated, out _);
        return atLeastOneVenerated;
    }

    /// <summary>
    /// A tooltip for an animal list row that builds <see cref="GetAnimalKindTooltip"/> only when
    /// shown, with an id that differs per target resource.
    /// </summary>
    internal static TipSignal GetAnimalKindTipSignal(
        PawnKindDef kind,
        HuntingTargetResource targetResource
    ) =>
        new(
            () => GetAnimalKindTooltip(kind, targetResource),
            Gen.HashCombineInt(kind.GetHashCode(), (int)targetResource)
        );

    private static readonly List<string> _tmpAnimalKindTooltipYields = [];

    public static string GetAnimalKindTooltip(
        PawnKindDef kind,
        HuntingTargetResource targetResource
    )
    {
        var sb = new StringBuilder();
        _ = sb.Append(kind.race.description);

        if (kind?.race?.race != null)
        {
            _ = sb.Append("\n\n");

            _tmpAnimalKindTooltipYields.Clear();

            var resourceDef =
                targetResource == HuntingTargetResource.Meat
                    ? kind.race.race.meatDef
                    : kind.race.race.leatherDef;
            if (resourceDef != null)
            {
                _tmpAnimalKindTooltipYields.Add(
                    YieldLine(kind.EstimatedYield(targetResource), resourceDef.label)
                );
            }

            // butcherProducts (only used for buildings in vanilla)
            if (!kind.race.butcherProducts.NullOrEmpty())
            {
                foreach (var product in kind.race.butcherProducts)
                {
                    _tmpAnimalKindTooltipYields.Add(
                        YieldLine(product.count, product.thingDef.label)
                    );
                }
            }

            // killedLeavings (only used for buildings in vanilla)
            if (!kind.race.killedLeavings.NullOrEmpty())
            {
                foreach (var leaving in kind.race.killedLeavings)
                {
                    _tmpAnimalKindTooltipYields.Add(
                        YieldLine(leaving.count, leaving.thingDef.label)
                    );
                }
            }

            // butcherBodyPart(s)
            if (!kind.lifeStages.NullOrEmpty())
            {
                for (var i = 0; i < kind.lifeStages.Count; i++)
                {
                    var stage = kind.lifeStages[i];
                    var part = stage?.butcherBodyPart;
                    if (part == null || stage == null || part.thing == null)
                    {
                        continue;
                    }

                    var label = stage.label;
                    if (label.NullOrEmpty())
                    {
                        label = kind.race.race.lifeStageAges[i].def.label;
                    }

                    if (part.allowFemale && !part.allowMale)
                    {
                        label += ", ";
                        label += kind.labelFemale.NullOrEmpty()
                            ? LanguageData.Info.Gender.Female
                            : kind.labelFemale;
                    }
                    else if (part.allowMale && !part.allowFemale)
                    {
                        label += ", ";
                        label += kind.labelMale.NullOrEmpty()
                            ? LanguageData.Info.Gender.Male
                            : kind.labelMale;
                    }

                    _tmpAnimalKindTooltipYields.Add($"{part.thing.label} ({label})");
                }
            }

            if (_tmpAnimalKindTooltipYields.Count == 1)
            {
                _ = sb.AppendLine(I18n.YieldOne(_tmpAnimalKindTooltipYields.First()));
                _ = sb.AppendLine();
            }
            else if (_tmpAnimalKindTooltipYields.Count > 1)
            {
                _ = sb.AppendLine(I18n.YieldMany(_tmpAnimalKindTooltipYields));
                _ = sb.AppendLine();
            }

            _ = sb.Append(I18n.Aggressiveness(kind.race.race.manhunterOnDamageChance));
        }

        return sb.ToString();
    }

    public static string YieldLine(int count, string label) =>
        count > 1 ? $"{count}x {label}" : label;

    internal static bool IsPredator(PawnKindDef kind) => kind.RaceProps.predator;

    internal static bool IsAggressive(PawnKindDef kind) =>
        kind.RaceProps.manhunterOnDamageChance >= 0.05;

    internal static bool IsInsect(PawnKindDef kind) => kind.RaceProps.Insect;

    internal static bool IsFlesh(PawnKindDef kind) => kind.RaceProps.IsFlesh;

    internal static bool HasMeat(PawnKindDef kind) => kind.RaceProps.meatDef != null;

    internal static bool HasLeather(PawnKindDef kind) => kind.RaceProps.leatherDef != null;

    internal static bool LacksTargetResource(PawnKindDef kind, HuntingTargetResource resource) =>
        SelectResourceDef(resource, kind.RaceProps.meatDef, kind.RaceProps.leatherDef) == null;

    internal static bool IsHerdAnimal(PawnKindDef kind) => kind.RaceProps.herdAnimal;

    internal static bool IsExploding(PawnKindDef kind) =>
        kind.RaceProps.deathAction?.workerClass == typeof(DeathActionWorker_SmallExplosion)
        || kind.RaceProps.deathAction?.workerClass == typeof(DeathActionWorker_BigExplosion);

    internal static readonly ShortcutCategory<PawnKindDef>[] _animalShortcuts =
    [
        new(
            LanguageData.Keys.Hunting.Predators.Self,
            LanguageData.Keys.Hunting.Predators.Tip,
            IsPredator
        ),
        new(
            LanguageData.Keys.Hunting.Aggressive.Self,
            LanguageData.Keys.Hunting.Aggressive.Tip,
            IsAggressive
        ),
        new(
            LanguageData.Keys.Hunting.HerdAnimals.Self,
            LanguageData.Keys.Hunting.HerdAnimals.Tip,
            IsHerdAnimal
        ),
        new(
            LanguageData.Keys.Hunting.Exploding.Self,
            LanguageData.Keys.Hunting.Exploding.Tip,
            IsExploding
        ),
        new(
            LanguageData.Keys.Hunting.Insects.Self,
            LanguageData.Keys.Hunting.Insects.Tip,
            IsInsect
        ),
        new(LanguageData.Keys.Hunting.HasMeat.Self, LanguageData.Keys.Hunting.HasMeat.Tip, HasMeat),
        new(
            LanguageData.Keys.Hunting.HasLeather.Self,
            LanguageData.Keys.Hunting.HasLeather.Tip,
            HasLeather
        ),
        new(
            LanguageData.Keys.Hunting.NonFlesh.Self,
            LanguageData.Keys.Hunting.NonFlesh.Tip,
            kind => !IsFlesh(kind)
        ),
    ];

    public float DrawAnimalShortcuts(Vector2 pos, float width) =>
        DrawShortcutRows(
            pos,
            width,
            SelectedHuntingJob.AllAnimals,
            SelectedHuntingJob.AllowedAnimals,
            (a, v) => SelectedHuntingJob.SetAnimalAllowed(a, v),
            _animalShortcuts.Append(
                new ShortcutCategory<PawnKindDef>(
                    LanguageData.Keys.Hunting.Venerated.Self,
                    LanguageData.Keys.Hunting.Venerated.Tip,
                    IsVenerated
                )
            )
        );

    public float DrawHuntingGrounds(ManagerJob_Hunting job, Vector2 pos, float width) =>
        AreaAllowedGUI.DoAllowedAreaSelectorsWithInvert(
            ref pos,
            width,
            ref job.HuntingGrounds,
            ref job.InvertHuntingGrounds,
            AreaPurpose.Colonists,
            5,
            Manager
        );

    public float DrawTargetResource(ManagerJob_Hunting job, Vector2 pos, float width)
    {
        var targetResource = Enum.GetValues<HuntingTargetResource>();

        var cellWidth = width / targetResource.Length;

        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var type in targetResource)
        {
            Utilities.DrawToggle(
                cellRect,
                LanguageData.Hunting.TargetResource.Of(type),
                LanguageData.Hunting.TargetResource.Tip(type),
                job.TargetResource == type,
                () => job.TargetResource = type,
                () => { },
                wrap: false
            );
            cellRect.x += cellWidth;
        }

        return ListEntryHeight;
    }

    public float DrawThresholdSettings(ManagerJob_Hunting job, Vector2 pos, float width)
    {
        var start = pos;

        // target count (1)
        var currentCount = job.TriggerThreshold.CurrentCountLabel;
        var corpsesCache = job.GetYieldInCorpsesCache();
        _ = corpsesCache.DoUpdateIfNeeded();
        var corpseCount = corpsesCache.CountLabel();
        var designationsCache = job.GetYieldInDesignationsCache();
        _ = designationsCache.DoUpdateIfNeeded();
        var designatedCount = designationsCache.CountLabel();
        var targetLabel = job.TriggerThreshold.TargetLabel;
        var shortTargetLabel = job.TriggerThreshold.ShortTargetLabel;

        job.TriggerThreshold.DrawTriggerConfig(
            ref pos,
            width,
            ListEntryHeight,
            LanguageData.Hunting.TargetCount(
                currentCount,
                corpseCount,
                designatedCount,
                targetLabel
            ),
            LanguageData.Hunting.TargetCountTooltip(
                currentCount,
                corpseCount,
                designatedCount,
                shortTargetLabel
            ),
            job.Designations,
            delegate
            {
                job.Sync = Utilities.SyncDirection.FilterToAllowed;
            },
            job.DesignationLabel
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.SyncFilterAndAllowed,
            LanguageData.Hunting.SyncFilterAndAllowed.Tip,
            ref job.SyncFilterAndAllowed
        );
        Utilities.DrawReachabilityToggle(ref pos, width, ref job.ShouldCheckReachable);
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Threshold.PathBasedDistance.Self,
            LanguageData.Threshold.PathBasedDistance.Tip,
            ref job.UsePathBasedDistance,
            true
        );

        if (job.TargetResource == HuntingTargetResource.Meat)
        {
            // allow human & insect meat (2)
            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.Hunting.AllowHumanMeat.Self,
                LanguageData.Hunting.AllowHumanMeat.Tip,
                job.AllowAllHumanLikeMeat,
                job.AllowNoneHumanLikeMeat,
                () => job.AllowHumanLikeMeat = true,
                () => job.AllowHumanLikeMeat = false
            );

            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.Hunting.AllowInsectMeat.Self,
                LanguageData.Hunting.AllowInsectMeat.Tip,
                job.TriggerThreshold.ThresholdFilter.Allows(ManagerThingDefOf.Meat_Megaspider),
                () => job.AllowInsectMeat = true,
                () => job.AllowInsectMeat = false
            );

            if (ModsConfig.AnomalyActive)
            {
                Utilities.DrawToggle(
                    ref pos,
                    width,
                    LanguageData.Hunting.AllowTwistedMeat.Self,
                    LanguageData.Hunting.AllowTwistedMeat.Tip,
                    job.TriggerThreshold.ThresholdFilter.Allows(ManagerThingDefOf.Meat_Twisted),
                    () => job.AllowTwistedMeat = true,
                    () => job.AllowTwistedMeat = false
                );
            }
        }

        return pos.y - start.y;
    }

    public float DrawUseKillForMe(ManagerJob_Hunting job, Vector2 pos, float width)
    {
        var start = pos;
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Hunting.UseKillForMe.Self,
            LanguageData.Hunting.UseKillForMe.Tip,
            job.UseKillForMe,
            () => job.UseKillForMe = true,
            () => job.UseKillForMe = false
        );
        return pos.y - start.y;
    }

    public float DrawUnforbidCorpses(ManagerJob_Hunting job, Vector2 pos, float width)
    {
        var start = pos;

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Hunting.UnforbidCorpses.Self,
            LanguageData.Hunting.UnforbidCorpses.Tip,
            ref job.UnforbidCorpses
        );

        if (job.UnforbidCorpses)
        {
            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.Hunting.UnforbidAllCorpses.Self,
                LanguageData.Hunting.UnforbidAllCorpses.Tip,
                ref job.UnforbidAllCorpses
            );

            if (job.UnforbidAllCorpses)
            {
                Utilities.DrawToggle(
                    ref pos,
                    width,
                    LanguageData.Hunting.UnforbidHumanCorpses.Self,
                    LanguageData.Hunting.UnforbidHumanCorpses.Tip,
                    ref job.UnforbidHumanCorpses
                );
            }
        }

        return pos.y - start.y;
    }

    public override void PreOpen() => Refresh();

    protected override void Refresh()
    {
        // update pawnkind options
        foreach (var job in Manager.JobTracker.JobsOfType<ManagerJob_Hunting>())
        {
            job.RefreshAllAnimals();
        }

        SelectedHuntingJob?.RefreshAllAnimals();
    }
}
