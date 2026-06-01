using System;

namespace NarrativeService.Services.Audience;

/// <summary>
/// BNOS Phase I §H-4 — single audience-trace row, ready to POST to
/// IntelligenceService's <c>/api/intel/audience-traces</c>.
///
/// <para>
/// Pure value record. Indices + scalars only — no graph references, no
/// simulator references, no IO.
/// </para>
/// </summary>
/// <param name="NarrativePlanId">Plan this trace row belongs to. Required.</param>
/// <param name="JobId">Job that produced this trace (zero-Guid for ad-hoc).</param>
/// <param name="StepIndex">VM step index (0-based, monotone).</param>
/// <param name="CurrentTimeSeconds">Wall-clock second on the story timeline.</param>
/// <param name="Engagement">Audience engagement scalar in [0, 1].</param>
/// <param name="EmotionalResonance">Audience resonance scalar in [0, 1].</param>
/// <param name="CognitiveLoad">Audience cognitive-load scalar in [0, 1].</param>
/// <param name="Fatigue">Audience fatigue scalar in [0, 1].</param>
/// <param name="SimulatorName">Simulator that produced the row (e.g. "deterministic-audience-v1").</param>
public sealed record AudienceTraceItem(
    Guid   NarrativePlanId,
    Guid   JobId,
    int    StepIndex,
    int    CurrentTimeSeconds,
    double Engagement,
    double EmotionalResonance,
    double CognitiveLoad,
    double Fatigue,
    string SimulatorName);
