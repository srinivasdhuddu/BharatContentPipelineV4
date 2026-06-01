using System;
using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Commit 13 — Intent Primitives Layer (closes critic-response gap G1).
///
/// <para>
/// Plan-level VM validator: compares the configured <see cref="NarrativeIntent"/>
/// (StakesLevel / Urgency) against the just-emitted state's measured energy and
/// raises <see cref="ValidatorLabelMapper.LabelIntentStakesMismatch"/> when they
/// diverge by more than a configured tolerance.
/// </para>
/// <para>
/// <b>Convergence rules</b> (deterministic, no clock / no random):
/// </para>
/// <list type="bullet">
///   <item><c>StakesLevel</c> ↔ <c>EnergyState.Tension</c></item>
///   <item><c>Urgency</c> ↔ <c>EnergyState.Conflict</c> (sustained conflict ≈ ticking-clock proxy)</item>
/// </list>
/// <para>
/// <c>EmotionalWeight</c> is captured in the <see cref="NarrativeIntent"/> record but is
/// not pinned to a single energy axis at this commit; downstream commits may use it once
/// the audience model lands.
/// </para>
/// <para>
/// <b>Activation gating</b>: only fires after <see cref="AfterSeconds"/> wall-clock seconds
/// (default 600) so the opening setup of the plan is not punished for being calm.
/// </para>
/// <para>
/// <b>HardFail</b>: false. When constructed with no intent, the validator is a silent no-op
/// (so plans pre-Commit-13 keep working unchanged). Mismatches surface as soft warnings the
/// self-correction loop can act on via the <c>intent-stakes-mismatch</c> label.
/// </para>
/// </summary>
public sealed class IntentValidator : INarrativeValidator
{
    private readonly NarrativeIntent? _intent;
    private readonly double _tolerance;
    private readonly int _afterSeconds;

    /// <summary>No-intent constructor: the validator becomes a silent no-op.</summary>
    public IntentValidator() : this(intent: null) { }

    public IntentValidator(NarrativeIntent? intent, double tolerance = 0.30, int afterSeconds = 600)
    {
        if (double.IsNaN(tolerance) || tolerance < 0d || tolerance > 1d)
            throw new ArgumentOutOfRangeException(nameof(tolerance), tolerance, "Tolerance must lie in [0, 1].");
        if (afterSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(afterSeconds), afterSeconds, "afterSeconds must be non-negative.");
        _intent = intent;
        _tolerance = tolerance;
        _afterSeconds = afterSeconds;
    }

    public string Label => ValidatorLabelMapper.LabelIntentStakesMismatch;
    public bool HardFail => false;
    public NarrativeIntent? Intent => _intent;
    public double Tolerance => _tolerance;
    public int AfterSeconds => _afterSeconds;

    public string? Inspect(NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory, NarrativeState latest)
    {
        if (_intent is null) return null;
        if (latest.CurrentTimeSeconds <= _afterSeconds) return null;

        var stakesGap = _intent.StakesLevel - latest.Energy.Tension;
        if (stakesGap > _tolerance)
        {
            return Diagnostic("stakes", _intent.StakesLevel, latest.Energy.Tension, stakesGap, latest.CurrentTimeSeconds);
        }

        var urgencyGap = _intent.Urgency - latest.Energy.Conflict;
        if (urgencyGap > _tolerance)
        {
            return Diagnostic("urgency", _intent.Urgency, latest.Energy.Conflict, urgencyGap, latest.CurrentTimeSeconds);
        }
        return null;
    }

    private string Diagnostic(string axis, double intentVal, double measured, double gap, int t) =>
        $"Intent {axis} mismatch at {t}s: " +
        $"plan {axis}={intentVal:F2} but measured={measured:F3} " +
        $"(gap={gap:F2} > tolerance={_tolerance:F2}). " +
        $"Theme='{_intent!.Theme}', conflict='{_intent.CoreConflict}'.";
}
