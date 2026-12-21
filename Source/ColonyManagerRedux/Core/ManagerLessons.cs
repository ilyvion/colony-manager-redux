// ManagerLessons.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Tells the game's learning helper when one of the mod's lessons is relevant, and when the player
/// has shown that they know what it teaches.
/// </summary>
internal static class ManagerLessons
{
    public static void Notify_WindowOpened() =>
        Demonstrate(ManagerConceptDefOf.CMR_ManagerWindow, KnowledgeAmount.SpecificInteraction);

    /// <summary>The manager window shows <paramref name="tab"/>.</summary>
    /// <param name="tab">The tab now shown.</param>
    /// <param name="switched">
    /// Whether the player got there from another tab, rather than by opening the window.
    /// </param>
    public static void Notify_TabShown(ManagerTab tab, bool switched)
    {
        if (switched)
        {
            Demonstrate(ManagerConceptDefOf.CMR_ManagerTabs, KnowledgeAmount.SpecificInteraction);
        }
        Teach(ManagerConceptDefOf.CMR_ManagerTabs);

        if (tab.Def.managerTabConceptDef is { } tabConcept)
        {
            Teach(tabConcept, tab.Def.managerTabConceptOpportunityType);
            Demonstrate(tabConcept, KnowledgeAmount.SmallInteraction);
        }
    }

    /// <summary>
    /// The Manage button of a job that isn't managed yet is on screen. Safe to call every frame.
    /// </summary>
    public static void Notify_ManageButtonShown()
    {
        if (
            Event.current.type == EventType.Repaint
            && !Find.Tutor.learningReadout.IsActive(ManagerConceptDefOf.CMR_JobSetup)
        )
        {
            Teach(ManagerConceptDefOf.CMR_JobSetup);
        }
    }

    /// <summary>The player had their managers start managing <paramref name="job"/>.</summary>
    public static void Notify_JobManaged(ManagerJob job)
    {
        Demonstrate(ManagerConceptDefOf.CMR_JobSetup, KnowledgeAmount.SpecificInteraction);
        if (job.Def.managerTabConceptDef is { } tabConcept)
        {
            Demonstrate(tabConcept, KnowledgeAmount.SpecificInteraction);
        }

        // A managed job does nothing without a manager, so this one isn't held back when the
        // learning helper is already showing several lessons.
        Teach(ManagerConceptDefOf.CMR_ManagingWork, OpportunityType.Important);

        if (job.Trigger is Trigger_Threshold)
        {
            Teach(ManagerConceptDefOf.CMR_Thresholds);
        }
        if (job.Manager.JobTracker.JobsOfType<ManagerJob>().Skip(1).Any())
        {
            Teach(ManagerConceptDefOf.CMR_JobPriorities);
        }
    }

    /// <summary>A colonist finished a round of managing work that updated a job.</summary>
    public static void Notify_ManagingWorkDone() =>
        Demonstrate(ManagerConceptDefOf.CMR_ManagingWork, KnowledgeAmount.SpecificInteraction);

    public static void Notify_ThresholdDetailsOpened() =>
        Demonstrate(ManagerConceptDefOf.CMR_Thresholds, KnowledgeAmount.SpecificInteraction);

    public static void Notify_JobsReordered() =>
        Demonstrate(ManagerConceptDefOf.CMR_JobPriorities, KnowledgeAmount.SpecificInteraction);

    private static void Teach(
        ConceptDef concept,
        OpportunityType opportunity = OpportunityType.GoodToKnow
    ) => LessonAutoActivator.TeachOpportunity(concept, opportunity);

    private static void Demonstrate(ConceptDef concept, KnowledgeAmount amount) =>
        PlayerKnowledgeDatabase.KnowledgeDemonstrated(concept, amount);
}
