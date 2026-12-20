// AAAAManagerJobComp.cs
// Copyright (c) 2025–2026 Alexander Krivács Schrøder

using System.Linq.Expressions;
using System.Text.RegularExpressions;
using seekiworks_AllowedAreaAutomaticAdapter;

namespace ColonyManagerRedux.AAAA.Core;

[HotSwappable]
internal sealed class AAAAManagerJobComp : ManagerJobComp
{
    private new CompProperties_AAAAManagerJob Props => (CompProperties_AAAAManagerJob)base.Props;
    private readonly List<AAAAManagerJobCompField> Fields = [];

    protected internal override void Initialize()
    {
        foreach (var fieldProps in Props.fields)
        {
            var field = new AAAAManagerJobCompField(Parent, fieldProps);
            field.Initialize();
            Fields.Add(field);
        }
    }

    protected internal override void PostMake()
    {
        if (DefaultSettings is not AAAAManagerJobCompDefaultSettings defaultSettings)
        {
            return;
        }
        foreach (var field in Fields)
        {
            field.UseAAAAEvacuation = defaultSettings.UseEvacuationFor(field.Props);
        }
    }

    // The "all areas" toggle covers only the fields whose toggles the job shows.
    private IEnumerable<AAAAManagerJobCompField> ShownFields => Fields.Where(f => !f.IsHidden());

    internal bool AnyFieldShown => ShownFields.Any();

    internal bool AllShownFieldsUseEvacuation => ShownFields.All(f => f.UseAAAAEvacuation);

    internal bool NoShownFieldUsesEvacuation => !ShownFields.Any(f => f.UseAAAAEvacuation);

    internal void SetAllShownFieldsUseEvacuation(bool value)
    {
        foreach (var field in ShownFields)
        {
            field.UseAAAAEvacuation = value;
        }
    }

    protected internal override void PostRenderSection(
        string sectionColumn,
        string section,
        ref Vector2 position,
        float width
    )
    {
        if (
            sectionColumn != Props.allAreasSectionColumn
            || section != Props.allAreasAfterSection
            || !AnyFieldShown
        )
        {
            return;
        }

        Widgets_Section.Section(
            this,
            ref position,
            width,
            DrawAllAreasToggle,
            LanguageData.AAAA.Evacuation,
            HashCode.Combine(nameof(DrawAllAreasToggle), Parent.Def)
        );
    }

    private static float DrawAllAreasToggle(AAAAManagerJobComp comp, Vector2 position, float width)
    {
        Utilities.DrawToggle(
            new Rect(position.x, position.y, width, Constants.ListEntryHeight),
            LanguageData.AAAA.UseEvacuation.AllAreas.Self,
            LanguageData.AAAA.UseEvacuation.AllAreas.Tip,
            comp.AllShownFieldsUseEvacuation,
            comp.NoShownFieldUsesEvacuation,
            () => comp.SetAllShownFieldsUseEvacuation(true),
            () => comp.SetAllShownFieldsUseEvacuation(false)
        );
        return Constants.ListEntryHeight;
    }

    protected internal override float RenderSectionPostfix(
        string sectionColumn,
        string section,
        ManagerJob job,
        Vector2 pos,
        float width
    )
    {
        var start = pos;
        foreach (var field in Fields)
        {
            field.RenderSectionPostfix(sectionColumn, section, ref pos, width);
        }
        return pos.y - start.y;
    }

    protected internal override void PostExposeData()
    {
        foreach (var field in Fields)
        {
            field.PostExposeData();
        }
    }

    public void AllowedAreaChangeDangerMode()
    {
        List<string> logDetails = [];
        foreach (var field in Fields)
        {
            field.AllowedAreaChangeDangerMode(logDetails);
        }
        AddJobLog(LanguageData.AAAA.Logs.DangerMode(Parent.Label), logDetails);
    }

    public void AllowedAreaChangeNormalMode()
    {
        List<string> logDetails = [];
        foreach (var field in Fields)
        {
            field.AllowedAreaChangeNormalMode(logDetails);
        }
        AddJobLog(LanguageData.AAAA.Logs.NormalMode(Parent.Label), logDetails);
    }

    // One entry per mode change, and none when no field changed or missed an area.
    private void AddJobLog(string label, List<string> logDetails)
    {
        if (logDetails.Count == 0)
        {
            return;
        }

        var log = new ManagerLog(Parent) { LogLabel = label };
        foreach (var detail in logDetails.Distinct())
        {
            log.AddDetail(detail);
        }
        foreach (var jobLogger in Parent.Manager.CompsOfType<IJobLogger>())
        {
            jobLogger.AddLog(log);
        }
    }

    protected internal override void Notify_AreaRemoved(Area area)
    {
        foreach (var field in Fields)
        {
            field.Notify_AreaRemoved(area);
        }
    }
}

[HotSwappable]
internal sealed class AAAAManagerJobCompField(
    ManagerJob parent,
    AAAAManagerJobCompFieldProperties props
)
{
    private bool _useAAAAEvacuation;

    internal bool UseAAAAEvacuation
    {
        get => _useAAAAEvacuation;
        set => _useAAAAEvacuation = value;
    }

    internal AAAAManagerJobCompFieldProperties Props => props;

    private List<Area?> _previousAreas = [];
    private bool _hasWarnedAboutNullAreas;
    private bool _hasWarnedAboutSnapshotLength;

    private FieldInfo? _jobAreaField;
    private Func<object, bool>? _hideIfFalseField;
    private Func<object, bool>? _hideIfTrueField;
    private FieldInfo? _showIfField;

    public void Initialize()
    {
        _useAAAAEvacuation = props.defaultValue;

        _jobAreaField = ResolveJobAreaField();
        if (!string.IsNullOrEmpty(props.hideIfFieldWithNameIsFalse))
        {
            _hideIfFalseField = ResolveJobBooleanMember(props.hideIfFieldWithNameIsFalse);
        }
        if (!string.IsNullOrEmpty(props.hideIfFieldWithNameIsTrue))
        {
            _hideIfTrueField = ResolveJobBooleanMember(props.hideIfFieldWithNameIsTrue);
        }
        if (!string.IsNullOrEmpty(props.showIfFieldWithName))
        {
            _showIfField = AccessTools.Field(parent.GetType(), props.showIfFieldWithName);
            if (_showIfField == null)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    $"[AAAAManagerJobComp] Could not find field '{props.showIfFieldWithName}' on job '{parent.Def.defName}'"
                );
            }
        }
    }

    public void RenderSectionPostfix(
        string sectionColumn,
        string section,
        ref Vector2 pos,
        float width
    )
    {
        if (IsHidden())
        {
            return;
        }
        if (props.sectionColumn == sectionColumn && props.section == section)
        {
            DrawUseAAAAEvacuation(ref pos, width);
        }
    }

    internal bool IsHidden() =>
        (_hideIfFalseField != null && !_hideIfFalseField(parent))
        || (_hideIfTrueField != null && _hideIfTrueField(parent))
        || (
            _showIfField != null
            && _showIfField.GetValue(parent)?.ToString() != props.showIfFieldValue
        );

    private void DrawUseAAAAEvacuation(ref Vector2 pos, float width) =>
        Utilities.DrawToggle(
            ref pos,
            width,
            props.toggleLabelKey.Translate(),
            props.toggleTooltipKey.Translate(),
            ref _useAAAAEvacuation
        );

    private const string ScribeLabelInfix = "AAAAEvacuation";

    public void PostExposeData()
    {
        Scribe_Values.Look(
            ref _useAAAAEvacuation,
            props.scribeLabelPrefix + ScribeLabelInfix + "Enabled",
            defaultValue: props.defaultValue
        );
        Scribe_Collections.Look(
            ref _previousAreas,
            props.scribeLabelPrefix + ScribeLabelInfix + "PreviousAreas",
            LookMode.Reference
        );

        if (Scribe.mode == LoadSaveMode.PostLoadInit && _previousAreas == null)
        {
            _previousAreas = [];
        }
    }

    private static string AreaLabel(Area? area) =>
        area?.Label ?? "NoAreaAllowed".Translate().ToString();

    /// <param name="logDetails">Receives a job-log line for each area moved or left without a
    /// safe counterpart.</param>
    public void AllowedAreaChangeDangerMode(List<string>? logDetails = null)
    {
        // A hidden toggle's area isn't one the job currently uses.
        if (!_useAAAAEvacuation || IsHidden())
        {
            return;
        }

        // A snapshot means the areas are already swapped and not yet restored.
        if (_previousAreas.Count > 0)
        {
            ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                $"[AAAAManagerJobComp] Job '{parent.Def.defName}' is already in danger mode, keeping its area snapshot"
            );
            return;
        }

        var jobAreaField = _jobAreaField;
        if (jobAreaField == null)
        {
            return;
        }

        if (jobAreaField.FieldType == typeof(Area))
        {
            var previousArea = (Area?)jobAreaField.GetValue(parent);
            var safeArea = GetSafeAreaFor(previousArea);
            if (safeArea != null)
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                    $"[AAAAManagerJobComp] Setting job '{parent.Def.defName}' area from '{previousArea?.Label ?? "null"}' to '{safeArea.Label}'"
                );
                jobAreaField.SetValue(parent, safeArea);
            }
            else
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                    $"[AAAAManagerJobComp] Could not find safe area for job '{parent.Def.defName}'"
                );
            }
            logDetails?.Add(SafeAreaLogDetail(previousArea, safeArea));

            _previousAreas.Add(previousArea);
        }
        else if (typeof(ICollection<Area>).IsAssignableFrom(jobAreaField.FieldType))
        {
            var jobAreaCollection = (ICollection<Area?>?)jobAreaField.GetValue(parent);
            if (jobAreaCollection == null)
            {
                ColonyManagerReduxMod.Instance.LogWarningOnce(
                    $"[AAAAManagerJobComp] Job '{parent.Def.defName}''s {jobAreaField.Name} had a null previous areas value, we can't change the job area",
                    ref _hasWarnedAboutNullAreas
                );
                return;
            }

            _previousAreas.AddRange(jobAreaCollection);

            var swaps = jobAreaCollection
                .Select(originalArea => (originalArea, safeArea: GetSafeAreaFor(originalArea)))
                .ToList();
            // if we can't find a safe area, use the original area
            var safeAreas = swaps.Select(swap => swap.safeArea ?? swap.originalArea).ToList();

            bool swapped;
            if (jobAreaCollection is Area?[] array)
            {
                // We can't clear an array, so we have to special-case it
                for (var i = 0; i < array.Length; i++)
                {
                    array[i] = safeAreas[i];
                }
                swapped = true;
            }
            else
            {
                swapped = TrySwapCollectionContents(
                    jobAreaCollection,
                    safeAreas,
                    ex =>
                        ColonyManagerReduxMod.Instance.LogException(
                            $"[AAAAManagerJobComp] Error while changing job area for '{parent.Def.defName}' using field {jobAreaField.Name}",
                            ex
                        ),
                    restoreEx =>
                        ColonyManagerReduxMod.Instance.LogException(
                            $"[AAAAManagerJobComp] Error while restoring job area for '{parent.Def.defName}' using field {jobAreaField.Name} after a failed change",
                            restoreEx
                        )
                );
            }

            if (swapped && logDetails != null)
            {
                logDetails.AddRange(
                    swaps.Select(swap => SafeAreaLogDetail(swap.originalArea, swap.safeArea))
                );
            }
        }
    }

    private static string SafeAreaLogDetail(Area? area, Area? safeArea) =>
        safeArea == null
            ? LanguageData.AAAA.Logs.NoSafeArea(AreaLabel(area))
            : LanguageData.AAAA.Logs.MovedToSafeArea(AreaLabel(area), safeArea.Label);

    // Restores regardless of the toggle, so turning it off during danger mode can't strand the
    // job on its safe areas.
    /// <param name="logDetails">Receives a job-log line for each area moved back.</param>
    public void AllowedAreaChangeNormalMode(List<string>? logDetails = null)
    {
        if (_previousAreas.Count == 0)
        {
            return;
        }

        var jobAreaField = _jobAreaField;
        if (jobAreaField == null)
        {
            return;
        }

        if (jobAreaField.FieldType == typeof(Area))
        {
            var currentArea = (Area?)jobAreaField.GetValue(parent);
            var previousArea = _previousAreas[0];
            jobAreaField.SetValue(parent, previousArea);
            _previousAreas.Clear();
            if (currentArea != previousArea)
            {
                logDetails?.Add(
                    LanguageData.AAAA.Logs.MovedBack(
                        AreaLabel(currentArea),
                        AreaLabel(previousArea)
                    )
                );
            }
        }
        else if (typeof(ICollection<Area>).IsAssignableFrom(jobAreaField.FieldType))
        {
            var jobAreaCollection = (ICollection<Area?>?)jobAreaField.GetValue(parent);
            if (jobAreaCollection == null)
            {
                ColonyManagerReduxMod.Instance.LogWarningOnce(
                    $"[AAAAManagerJobComp] Job '{parent.Def.defName}''s {jobAreaField.Name} had a null previous areas value, we can't change the job area",
                    ref _hasWarnedAboutNullAreas
                );
                return;
            }

            if (jobAreaCollection is Area?[] array)
            {
                // The array can change length after the snapshot (a save made during danger mode
                // loaded with a different job version); positions only one of them has are skipped.
                if (_previousAreas.Count != array.Length)
                {
                    ColonyManagerReduxMod.Instance.LogWarningOnce(
                        $"[AAAAManagerJobComp] Job '{parent.Def.defName}' has a danger mode snapshot of {_previousAreas.Count} areas, but the array now has {array.Length} areas in its {jobAreaField.Name}; restoring only the positions both have",
                        ref _hasWarnedAboutSnapshotLength
                    );
                }

                // We can't clear an array, so we have to special-case it
                var sharedLength = Math.Min(array.Length, _previousAreas.Count);
                for (var i = 0; i < sharedLength; i++)
                {
                    if (array[i] != _previousAreas[i])
                    {
                        logDetails?.Add(
                            LanguageData.AAAA.Logs.MovedBack(
                                AreaLabel(array[i]),
                                AreaLabel(_previousAreas[i])
                            )
                        );
                    }
                    array[i] = _previousAreas[i];
                }
            }
            else
            {
                var currentAreas = jobAreaCollection.ToList();
                var restored = TrySwapCollectionContents(
                    jobAreaCollection,
                    [.. _previousAreas.Where(area => area != null)],
                    ex =>
                        ColonyManagerReduxMod.Instance.LogException(
                            $"[AAAAManagerJobComp] Error while restoring job area for '{parent.Def.defName}' using field {jobAreaField.Name}",
                            ex
                        ),
                    revertEx =>
                        ColonyManagerReduxMod.Instance.LogException(
                            $"[AAAAManagerJobComp] Error while reverting job area for '{parent.Def.defName}' using field {jobAreaField.Name} to its safe areas after a failed restore",
                            revertEx
                        )
                );
                // A kept snapshot lets the next normal-mode event retry the restore.
                if (!restored)
                {
                    return;
                }
                logDetails?.AddRange(
                    _previousAreas
                        .Where(area => area != null && !currentAreas.Contains(area))
                        .Select(area => LanguageData.AAAA.Logs.Restored(AreaLabel(area)).ToString())
                );
            }
            _previousAreas.Clear();
        }
    }

    // The entry becomes null rather than being removed, so array positions stay aligned and a
    // snapshot whose areas were all deleted still restores the job off its safe areas.
    public void Notify_AreaRemoved(Area area)
    {
        for (var i = 0; i < _previousAreas.Count; i++)
        {
            if (_previousAreas[i] == area)
            {
                _previousAreas[i] = null;
            }
        }
    }

    private FieldInfo? ResolveJobAreaField()
    {
        var field = AccessTools.Field(parent.GetType(), props.jobAreaFieldName);

        if (field == null)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"[AAAAManagerJobComp] Could not find field '{props.jobAreaFieldName}' on job '{parent.Def.defName}'"
            );
            return null;
        }

        if (AAAAManagerJobCompFieldProperties.IsSupportedJobAreaFieldType(field.FieldType))
        {
            return field;
        }

        ColonyManagerReduxMod.Instance.LogError(
            $"[AAAAManagerJobComp] Field '{props.jobAreaFieldName}' on job '{parent.Def.defName}' "
                + $"is of type {field.FieldType.Name}, which is not a supported type. "
                + "Supported types are: Area, ICollection<Area>"
        );

        return null;
    }

    private static readonly Dictionary<
        FieldInfo,
        AccessTools.FieldRef<object, bool>
    > BooleanFieldRefs = [];

    // Shared by every job instance, so each field's accessor is compiled once.
    internal static AccessTools.FieldRef<object, bool> GetBooleanFieldRef(FieldInfo field)
    {
        if (!BooleanFieldRefs.TryGetValue(field, out var fieldRef))
        {
            fieldRef = AccessTools.FieldRefAccess<object, bool>(field);
            BooleanFieldRefs.Add(field, fieldRef);
        }
        return fieldRef;
    }

    private static readonly Dictionary<MethodInfo, Func<object, bool>> BooleanPropertyGetters = [];

    // Shared by every job instance, so each property's getter is compiled once.
    internal static Func<object, bool> GetBooleanPropertyGetter(MethodInfo getter)
    {
        if (!BooleanPropertyGetters.TryGetValue(getter, out var getValue))
        {
            var declaringType =
                getter.DeclaringType
                ?? throw new ArgumentException("The getter has no declaring type.", nameof(getter));
            var job = Expression.Parameter(typeof(object), "job");
            getValue = Expression
                .Lambda<Func<object, bool>>(
                    Expression.Call(Expression.Convert(job, declaringType), getter),
                    job
                )
                .Compile();
            BooleanPropertyGetters.Add(getter, getValue);
        }
        return getValue;
    }

    private Func<object, bool>? ResolveJobBooleanMember(string memberName)
    {
        var jobType = parent.GetType();
        var field = AccessTools.Field(jobType, memberName);
        var getter =
            field == null
                ? AAAAManagerJobCompFieldProperties.JobPropertyGetter(jobType, memberName)
                : null;
        var memberType = field?.FieldType ?? getter?.ReturnType;

        if (memberType == null)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"[AAAAManagerJobComp] Could not find field or property '{memberName}' on job '{parent.Def.defName}'"
            );
            return null;
        }

        if (AAAAManagerJobCompFieldProperties.IsSupportedJobBooleanFieldType(memberType))
        {
            if (field != null)
            {
                var fieldRef = GetBooleanFieldRef(field);
                return job => fieldRef(job);
            }
            return GetBooleanPropertyGetter(getter!);
        }

        ColonyManagerReduxMod.Instance.LogError(
            $"[AAAAManagerJobComp] '{memberName}' on job '{parent.Def.defName}' "
                + $"is of type {memberType.Name}, but this setting expects a boolean value."
        );

        return null;
    }

    /// <summary>
    /// Replaces the contents of <paramref name="collection"/> with <paramref name="newContents"/>.
    /// If the swap throws partway through, <paramref name="collection"/> is restored to its
    /// original contents instead of being left partially cleared/filled. Generic over the item
    /// type so this failure-recovery logic (the fix for a past regression where a failed area
    /// swap could leave a job with a corrupted, partially-swapped allowed-areas collection) is
    /// unit-testable without live RimWorld <see cref="Area"/> collections.
    /// </summary>
    /// <returns>Whether the swap succeeded.</returns>
    internal static bool TrySwapCollectionContents<T>(
        ICollection<T> collection,
        IReadOnlyList<T> newContents,
        Action<Exception> onSwapFailed,
        Action<Exception> onRestoreFailed
    )
    {
        var originalContents = collection.ToList();
        try
        {
            collection.Clear();
            foreach (var item in newContents)
            {
                collection.Add(item);
            }
            return true;
        }
        catch (Exception ex)
        {
            onSwapFailed(ex);

            try
            {
                collection.Clear();
                foreach (var item in originalContents)
                {
                    collection.Add(item);
                }
            }
            catch (Exception restoreEx)
            {
                onRestoreFailed(restoreEx);
            }
            return false;
        }
    }

    private Area_Allowed? GetSafeAreaFor(Area? previousArea) =>
        parent
            .Manager.map.areaManager.AllAreas.OfType<Area_Allowed>()
            .FirstOrDefault(area =>
                MatchesSafeAreaLabel(
                    area.Label,
                    previousArea == null
                        ? "NoAreaAllowed".Translate().ToString()
                        : previousArea.Label,
                    Utility.GetSuffix
                )
            );

    // The area label may contain regex metacharacters (e.g. "Home (1)"), so it must be escaped
    // before being used to build the match pattern. Regressed once in commit 3466824.
    internal static string BuildSafeAreaPattern(string areaLabel, string suffixPattern) =>
        Regex.Escape(areaLabel) + suffixPattern;

    internal static bool MatchesSafeAreaLabel(
        string candidateLabel,
        string areaLabel,
        string suffixPattern
    ) =>
        Regex.IsMatch(
            candidateLabel,
            BuildSafeAreaPattern(areaLabel, suffixPattern),
            RegexOptions.IgnoreCase | RegexOptions.ECMAScript
        );
}
