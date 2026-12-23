// DefOf.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

[DefOf]
internal static class ManagerThingDefOf
{
    public static ThingDef CM_AIManager;
    public static ThingDef CM_BasicManagerStation;
    public static ThingDef CM_ManagerStation;
    public static ThingDef CMR_ManagingSpot;

#if !v1_5
    [MayRequireOdyssey]
    public static ThingDef CM_ManagerDatabase;
#endif

    static ManagerThingDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ManagerThingDefOf));
    }
}

[DefOf]
internal static class ManagerWorkTypeDefOf
{
    public static WorkTypeDef Managing;
    public static WorkTypeDef ManagedTrading;

    static ManagerWorkTypeDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ManagerWorkTypeDefOf));
    }
}

[DefOf]
internal static class ManagerJobDefOf
{
    public static JobDef ManagingAtManagingStation;

    static ManagerJobDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ManagerJobDefOf));
    }
}

[DefOf]
internal static class ManagerStatDefOf
{
    public static StatDef ManagingSpeed;

    static ManagerStatDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ManagerStatDefOf));
    }
}

[DefOf]
internal static class ManagerResearchProjectDefOf
{
    public static ResearchProjectDef CMR_ManagingSpot;
    public static ResearchProjectDef CMR_ManagingDesk;
    public static ResearchProjectDef ManagingSoftware;
    public static ResearchProjectDef AdvancedManagingSoftware;

    static ManagerResearchProjectDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ManagerResearchProjectDefOf));
    }
}

[DefOf]
internal static class ManagerResearchTabDefOf
{
    public static ResearchTabDef CMR_ResearchTab;

    static ManagerResearchTabDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ManagerResearchTabDefOf));
    }
}

[DefOf]
internal static class ManagerMainButtonDefOf
{
    public static MainButtonDef Work;
    public static MainButtonDef ColonyManagerRedux_Manager;

    static ManagerMainButtonDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ManagerMainButtonDefOf));
    }
}

[DefOf]
internal static class TargetScalerDefOf
{
    public static TargetScalerDef CM_TargetScaler_Colonists;
    public static TargetScalerDef CM_TargetScaler_TamedAnimals;
    public static TargetScalerDef CM_TargetScaler_Beds;

#if !v1_5
    [MayRequireOdyssey]
    public static TargetScalerDef CM_TargetScaler_GravshipCrew;
#endif

    static TargetScalerDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(TargetScalerDefOf));
    }
}

[DefOf]
internal static class ManagerConceptDefOf
{
    public static ConceptDef CMR_ManagerWindow;
    public static ConceptDef CMR_ManagerTabs;
    public static ConceptDef CMR_JobSetup;
    public static ConceptDef CMR_ManagingWork;
    public static ConceptDef CMR_Thresholds;
    public static ConceptDef CMR_JobPriorities;

    static ManagerConceptDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ManagerConceptDefOf));
    }
}
