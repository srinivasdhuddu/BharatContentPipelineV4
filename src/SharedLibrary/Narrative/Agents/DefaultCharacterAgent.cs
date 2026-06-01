using System;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Agents;

/// <summary>
/// BNOS Layer 4 — default deterministic <see cref="ICharacterAgent"/>.
///
/// <para><b>Stress accumulation (per step, dt_norm = dt / NormalisationSeconds):</b></para>
/// <code>
///     stress' = clamp01( stress
///                        + α_T·tension·dt_norm           // narrative tension grinds the character
///                        + α_C·conflict·dt_norm          // conflict adds extra pressure
///                        + α_D·dialoguePressure·dt_norm  // dialogue load when speaking this step
///                        − β·dt_norm )                   // baseline relaxation
/// </code>
/// <para><b>Energy update (per step):</b></para>
/// <code>
///     energy' = clamp01( energy
///                        + γ_T·tension·dt_norm           // hot scenes draw the character forward
///                        − γ_R·dt_norm )                 // baseline regression to mean
/// </code>
/// <para><b>Emotion transitions</b> (evaluated on stress' / energy' / context, in priority order):</para>
/// <list type="number">
///   <item>stress' &gt;= <c>CharacterState.DesperationThreshold</c> (0.8) → <c>"desperation"</c> · <c>IntentCollapse</c></item>
///   <item>conflict &gt;= 0.6 AND stress' &gt;= 0.5 → <c>"fear"</c> · <c>IntentEscalate</c></item>
///   <item>conflict &gt;= 0.4 → <c>"unease"</c> · <c>IntentEscalate</c></item>
///   <item>previous emotion was <c>"desperation"</c> AND stress' has dropped below the threshold → <c>"resolve"</c> · <c>IntentRelease</c></item>
///   <item>stress' &lt;= 0.1 AND energy' &lt;= 0.5 → <c>"calm"</c> · <c>IntentRelease</c></item>
///   <item>otherwise → keep prior emotion · <c>IntentHold</c></item>
/// </list>
/// <para>
/// All constants are tunable via the constructor; <see cref="Default"/> ships with values verified
/// against the FishermanStorm seed (Commit 1).
/// </para>
/// <para>Pure, deterministic, allocation-light. Zero I/O.</para>
/// </summary>
public sealed class DefaultCharacterAgent : ICharacterAgent
{
    /// <summary>Stress contribution from narrative tension per dt_norm.</summary>
    public double StressFromTension { get; }

    /// <summary>Stress contribution from narrative conflict per dt_norm.</summary>
    public double StressFromConflict { get; }

    /// <summary>Stress contribution from dialogue pressure (only when <c>HasDialogue</c>).</summary>
    public double StressFromDialogue { get; }

    /// <summary>Baseline stress relaxation per dt_norm.</summary>
    public double StressRelaxation { get; }

    /// <summary>Energy contribution from narrative tension per dt_norm.</summary>
    public double EnergyFromTension { get; }

    /// <summary>Baseline energy regression per dt_norm.</summary>
    public double EnergyRegression { get; }

    /// <summary>Reference time-step for dt normalisation (seconds).</summary>
    public double NormalisationSeconds { get; }

    /// <summary>Default-tuned agent — values verified against the Commit-1 seeds.</summary>
    public static DefaultCharacterAgent Default { get; } = new(
        stressFromTension: 0.20,
        stressFromConflict: 0.15,
        stressFromDialogue: 0.05,
        stressRelaxation: 0.05,
        energyFromTension: 0.10,
        energyRegression: 0.03,
        normalisationSeconds: 60.0);

    public DefaultCharacterAgent(
        double stressFromTension,
        double stressFromConflict,
        double stressFromDialogue,
        double stressRelaxation,
        double energyFromTension,
        double energyRegression,
        double normalisationSeconds)
    {
        Require(stressFromTension, nameof(stressFromTension));
        Require(stressFromConflict, nameof(stressFromConflict));
        Require(stressFromDialogue, nameof(stressFromDialogue));
        Require(stressRelaxation, nameof(stressRelaxation));
        Require(energyFromTension, nameof(energyFromTension));
        Require(energyRegression, nameof(energyRegression));
        if (!double.IsFinite(normalisationSeconds) || normalisationSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(normalisationSeconds),
                $"{nameof(normalisationSeconds)} must be a finite positive value.");
        }

        StressFromTension = stressFromTension;
        StressFromConflict = stressFromConflict;
        StressFromDialogue = stressFromDialogue;
        StressRelaxation = stressRelaxation;
        EnergyFromTension = energyFromTension;
        EnergyRegression = energyRegression;
        NormalisationSeconds = normalisationSeconds;
    }

    /// <inheritdoc />
    public AgentDecision Decide(AgentContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.DtSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(context),
                $"{nameof(AgentContext.DtSeconds)} must be non-negative.");
        }

        var prior = context.Character;
        var energy = context.Energy;
        var dtNorm = context.DtSeconds / NormalisationSeconds;

        var stressDelta =
              (StressFromTension  * energy.Tension          * dtNorm)
            + (StressFromConflict * energy.Conflict         * dtNorm)
            + (context.HasDialogue ? StressFromDialogue * energy.DialoguePressure * dtNorm : 0.0)
            - (StressRelaxation                              * dtNorm);

        var nextStress = Clamp01(prior.Stress + stressDelta);
        var nextEnergy = Clamp01(
            prior.Energy
            + (EnergyFromTension * energy.Tension * dtNorm)
            - (EnergyRegression                   * dtNorm));

        var (nextEmotion, intent) = ResolveEmotion(prior, nextStress, energy);

        return new AgentDecision(
            NextState: prior with { Emotion = nextEmotion, Stress = nextStress, Energy = nextEnergy },
            Intent:    intent);
    }

    private static (string Emotion, string Intent) ResolveEmotion(CharacterState prior, double nextStress, EnergyState energy)
    {
        if (nextStress >= CharacterState.DesperationThreshold)
        {
            return ("desperation", AgentDecision.IntentCollapse);
        }

        if (energy.Conflict >= 0.6 && nextStress >= 0.5)
        {
            return ("fear", AgentDecision.IntentEscalate);
        }

        if (energy.Conflict >= 0.4)
        {
            return ("unease", AgentDecision.IntentEscalate);
        }

        if (string.Equals(prior.Emotion, "desperation", StringComparison.Ordinal)
            && nextStress < CharacterState.DesperationThreshold)
        {
            return ("resolve", AgentDecision.IntentRelease);
        }

        if (nextStress <= 0.1 && prior.Energy <= 0.5)
        {
            return ("calm", AgentDecision.IntentRelease);
        }

        return (prior.Emotion, AgentDecision.IntentHold);
    }

    private static double Clamp01(double x) => Math.Clamp(x, 0.0, 1.0);

    private static void Require(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0)
        {
            throw new ArgumentOutOfRangeException(name, $"{name} must be a finite non-negative value.");
        }
    }
}
