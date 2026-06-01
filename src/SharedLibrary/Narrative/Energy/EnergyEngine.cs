using System;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;
using SharedLibrary.Narrative.Vm;

namespace SharedLibrary.Narrative.Energy;

/// <summary>
/// BNOS Layer 3 — default <see cref="IEnergyEngine"/> implementation.
///
/// <para><b>Update equations (per VM step, dt in seconds):</b></para>
/// <code>
///     Δ_T, Δ_C, Δ_D := EnergyTransitionRules.DeltaFor(node)        // phase + per-node overrides
///
///     tension'    = clamp01p( T + Δ_T + κ_ct·C·dt_norm − λ_T·dt_norm )
///     conflict'   = clamp01p( C + Δ_C                  − λ_C·dt_norm )
///     dialogue'   = clamp01p( D + Δ_D                  − λ_D·dt_norm )
///
///     dt_norm     = dt / NormalisationSeconds       (default NormalisationSeconds = 60)
///     clamp01p(x) = max(0, min(SaturationCeiling, x))   // soft cap at 1.5
/// </code>
/// <para>
/// <b>κ_ct</b> is the <i>conflict→tension coupling</i>: ongoing conflict pumps tension
/// even when the current node has zero direct tension delta. <b>λ</b> are first-order decay
/// constants; without them a story trends monotonically upward and never breathes.
/// </para>
/// <para>
/// All defaults are tuned so the FishermanStorm seed (Commit 1) still satisfies its acceptance
/// proofs: peak tension at the storm node, monotone climb across the 5 conflict steps. The
/// engine is a strict superset of the bare additive Commit-1 behaviour — set every coupling and
/// decay constant to 0 and you get back the original semantics.
/// </para>
/// </summary>
/// <remarks>
/// Pure, deterministic, allocation-light. Zero I/O. Same input → same output, every time.
/// Source: "Cinematic OS Development.docx" §5–§6.
/// </remarks>
public sealed class EnergyEngine : IEnergyEngine
{
    /// <summary>Conflict→Tension coupling. Sustained conflict slowly pumps tension.</summary>
    public double ConflictTensionCoupling { get; }

    /// <summary>First-order decay applied to Tension per dt_norm.</summary>
    public double TensionDecay { get; }

    /// <summary>First-order decay applied to Conflict per dt_norm.</summary>
    public double ConflictDecay { get; }

    /// <summary>First-order decay applied to DialoguePressure per dt_norm.</summary>
    public double DialogueDecay { get; }

    /// <summary>Reference time-step for dt normalisation (seconds). All decay/coupling constants are per this many seconds.</summary>
    public double NormalisationSeconds { get; }

    /// <summary>
    /// Default-tuned engine — values verified against the FishermanStorm seed.
    /// </summary>
    public static EnergyEngine Default { get; } = new(
        conflictTensionCoupling: 0.05,
        tensionDecay: 0.02,
        conflictDecay: 0.04,
        dialogueDecay: 0.06,
        normalisationSeconds: 60.0);

    /// <summary>
    /// Construct an engine with explicit constants. Throws on negative or non-finite values.
    /// </summary>
    public EnergyEngine(
        double conflictTensionCoupling,
        double tensionDecay,
        double conflictDecay,
        double dialogueDecay,
        double normalisationSeconds)
    {
        Require(conflictTensionCoupling, nameof(conflictTensionCoupling));
        Require(tensionDecay, nameof(tensionDecay));
        Require(conflictDecay, nameof(conflictDecay));
        Require(dialogueDecay, nameof(dialogueDecay));
        if (!double.IsFinite(normalisationSeconds) || normalisationSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(normalisationSeconds),
                $"{nameof(normalisationSeconds)} must be a finite positive value.");
        }

        ConflictTensionCoupling = conflictTensionCoupling;
        TensionDecay = tensionDecay;
        ConflictDecay = conflictDecay;
        DialogueDecay = dialogueDecay;
        NormalisationSeconds = normalisationSeconds;
    }

    /// <inheritdoc />
    public EnergyState Step(EnergyState current, NarrativeNode node, int dtSeconds)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(node);
        if (dtSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dtSeconds), $"{nameof(dtSeconds)} must be non-negative.");
        }

        var (deltaT, deltaC, deltaD) = EnergyTransitionRules.DeltaFor(node);
        var dtNorm = dtSeconds / NormalisationSeconds;

        var tensionRaw  = current.Tension          + deltaT + (ConflictTensionCoupling * current.Conflict * dtNorm) - (TensionDecay  * dtNorm);
        var conflictRaw = current.Conflict         + deltaC -                                                          (ConflictDecay * dtNorm);
        var dialogueRaw = current.DialoguePressure + deltaD -                                                          (DialogueDecay * dtNorm);

        return new EnergyState(
            Tension:          Saturate(tensionRaw),
            Conflict:         Saturate(conflictRaw),
            DialoguePressure: Saturate(dialogueRaw));
    }

    private static double Saturate(double x) =>
        Math.Clamp(x, EnergyState.MinimumValue, EnergyState.SaturationCeiling);

    private static void Require(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0)
        {
            throw new ArgumentOutOfRangeException(name, $"{name} must be a finite non-negative value.");
        }
    }
}
