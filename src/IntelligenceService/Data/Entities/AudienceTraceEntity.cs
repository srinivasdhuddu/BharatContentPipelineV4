using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS Commit 14 — <c>intel.AudienceTraces</c> (BNOS05).
///
/// <para>
/// One row per VM-step audience snapshot, written by NarrativeService after each
/// run as the corpus that a future ML.NET predictor (re-entry per critic-response §7,
/// at ≥ 5,000 labelled rows) will train on. Owned exclusively by IntelligenceService
/// per ADR-0010 — written via the IntelligenceService HTTP surface only.
/// </para>
/// </summary>
public class AudienceTraceEntity
{
    public Guid   Id { get; set; }

    /// <summary>The plan this trace belongs to.</summary>
    public Guid   NarrativePlanId { get; set; }

    /// <summary>The job that produced this trace (zero-Guid for ad-hoc analysis).</summary>
    public Guid   JobId { get; set; }

    /// <summary>VM-step index within the run (0-based, monotone).</summary>
    public int    StepIndex { get; set; }

    /// <summary>Wall-clock timeline second the snapshot was taken at.</summary>
    public int    CurrentTimeSeconds { get; set; }

    public double Engagement { get; set; }
    public double EmotionalResonance { get; set; }
    public double CognitiveLoad { get; set; }
    public double Fatigue { get; set; }

    /// <summary>Stable name of the simulator that produced this trace. Locked to <c>deterministic-audience-v1</c> at C14.</summary>
    public string SimulatorName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}
