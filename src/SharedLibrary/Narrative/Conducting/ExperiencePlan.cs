using System.Collections.Generic;
using SharedLibrary.Narrative.Conversation;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Vm;

namespace SharedLibrary.Narrative.Conducting;

/// <summary>
/// BNOS — output of <see cref="ICinematicConductor.ConductAsync"/>.
///
/// <para>
/// The single artifact downstream services consume per ADR-0012. Bundles:
/// </para>
/// <list type="bullet">
///   <item><see cref="ExecutionSlots"/> — topo-scheduled ENG nodes (Layer 2).</item>
///   <item><see cref="Shots"/> — beats → shots compiled against the style profile (Layer 6).</item>
///   <item><see cref="ConversationSchedule"/> — phoneme-true wall-clock turn schedule (Layer 7+8). <c>null</c> for silent plans.</item>
///   <item><see cref="TotalDurationSeconds"/> — sum of beat durations after alignment.</item>
///   <item><see cref="StyleProfileName"/> — provenance.</item>
/// </list>
/// </summary>
/// <param name="PlanId">FK to the source <see cref="Script.NarrativePlan.Id"/>.</param>
/// <param name="StyleProfileName">Style profile used to compile shots.</param>
/// <param name="ExecutionSlots">Layer 2 — schedule of ENG nodes.</param>
/// <param name="Shots">Layer 6 — one shot per beat (today; multi-shot beats reserved).</param>
/// <param name="ConversationSchedule">Layer 7+8 — turn schedule; <c>null</c> if no conversation.</param>
/// <param name="TotalDurationSeconds">Sum of beat durations after any alignment overrides.</param>
public sealed record ExperiencePlan(
    string PlanId,
    string StyleProfileName,
    IReadOnlyList<ExecutionSlot> ExecutionSlots,
    IReadOnlyList<Shot> Shots,
    ConversationSchedule? ConversationSchedule,
    int TotalDurationSeconds);
