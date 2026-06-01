using System;
using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Audience;

/// <summary>
/// BNOS Commit 14 — locked, rule-based <see cref="IAudienceSimulator"/>.
///
/// <para>
/// Deterministic projection from <see cref="NarrativeNode"/> features onto the
/// four <see cref="AudienceState"/> scalars. ML.NET is explicitly NOT used here
/// (zero labelled traces today). The rules are tuned so the canonical
/// "Fisherman vs. storm" 11-beat seed lands inside the heuristic operating
/// envelope: Engagement ≥ 0.50, peak Fatigue ≤ 0.85, no spurious overload alerts.
/// </para>
/// <para>
/// <b>Update rules</b> (per beat, all in unit interval after <see cref="AudienceState.Clamped"/>):
/// </para>
/// <list type="bullet">
///   <item><c>Engagement</c> += <c>PhaseEngagementGain[phase]</c> + <c>EmotionShiftBoost</c> if emotion changed; <c>− Fatigue × FatigueDrag</c>.</item>
///   <item><c>EmotionalResonance</c>: emotion changed → += <c>EmotionShiftBoost</c>; else <c>× ResonanceDecay</c>.</item>
///   <item><c>CognitiveLoad</c> += <c>characters × duration / 60 × DialoguePressureScale</c> + <c>PhaseCognitiveGain[phase]</c>; <c>− ResolutionRecovery</c> in Resolution.</item>
///   <item><c>Fatigue</c> += <c>duration / FatigueTimeBase</c>; <c>− ResolutionRelief</c> in Resolution.</item>
/// </list>
/// </summary>
public sealed class DeterministicAudienceSimulator : IAudienceSimulator
{
    public const string LockedName = "deterministic-audience-v1";

    public const double EmotionShiftBoost     = 0.10;
    public const double ResonanceDecay        = 0.95;
    public const double DialoguePressureScale = 0.04;
    public const double FatigueTimeBase       = 600.0;   // 10 minutes — full fatigue ramp.
    public const double FatigueDrag           = 0.30;
    public const double ResolutionRecovery    = 0.15;
    public const double ResolutionRelief      = 0.08;

    /// <summary>Per-phase engagement deltas. Locked.</summary>
    public static readonly IReadOnlyDictionary<NarrativePhase, double> PhaseEngagementGain =
        new Dictionary<NarrativePhase, double>
        {
            [NarrativePhase.Hook]           =  0.10,
            [NarrativePhase.Setup]          = -0.04,
            [NarrativePhase.RisingConflict] =  0.06,
            [NarrativePhase.Conflict]       =  0.08,
            [NarrativePhase.Peak]           =  0.12,
            [NarrativePhase.Resolution]     = -0.03,
        };

    /// <summary>Per-phase cognitive-load deltas. Locked.</summary>
    public static readonly IReadOnlyDictionary<NarrativePhase, double> PhaseCognitiveGain =
        new Dictionary<NarrativePhase, double>
        {
            [NarrativePhase.Hook]           = 0.04,
            [NarrativePhase.Setup]          = 0.02,
            [NarrativePhase.RisingConflict] = 0.05,
            [NarrativePhase.Conflict]       = 0.07,
            [NarrativePhase.Peak]           = 0.08,
            [NarrativePhase.Resolution]     = 0.0,
        };

    /// <summary>Calm-coded emotions: contribute zero resonance pulse.</summary>
    public static readonly IReadOnlySet<string> CalmEmotions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "calm", "neutral", "peaceful", "exposition", "relaxed",
        };

    public string Name => LockedName;

    public AudienceState Step(AudienceState previous, NarrativeNode node)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(node);

        var phase = node.Phase;
        var phaseEngageGain = PhaseEngagementGain.TryGetValue(phase, out var pe) ? pe : 0.0;
        var phaseCogGain    = PhaseCognitiveGain.TryGetValue(phase, out var pc)  ? pc : 0.0;

        // "Charged" emotion = anything other than calm/neutral/etc. Charged emotions
        // contribute a resonance pulse; calm emotions decay resonance instead.
        var charged = !string.IsNullOrWhiteSpace(node.Emotion) && !CalmEmotions.Contains(node.Emotion);
        var resonancePulse = charged ? EmotionShiftBoost : 0.0;

        var dialogueDensity = node.Characters.Count * (node.DurationSeconds / 60.0);

        var engagement = previous.Engagement
                         + phaseEngageGain
                         + resonancePulse * 0.5
                         - previous.Fatigue * FatigueDrag * (node.DurationSeconds / FatigueTimeBase);

        var resonance = charged
            ? previous.EmotionalResonance + EmotionShiftBoost
            : previous.EmotionalResonance * ResonanceDecay;

        var cognitiveLoad = previous.CognitiveLoad
                            + dialogueDensity * DialoguePressureScale
                            + phaseCogGain
                            - (phase == NarrativePhase.Resolution ? ResolutionRecovery : 0.0);

        var fatigue = previous.Fatigue
                      + node.DurationSeconds / FatigueTimeBase
                      - (phase == NarrativePhase.Resolution ? ResolutionRelief : 0.0);

        return new AudienceState(engagement, resonance, cognitiveLoad, fatigue).Clamped();
    }
}
