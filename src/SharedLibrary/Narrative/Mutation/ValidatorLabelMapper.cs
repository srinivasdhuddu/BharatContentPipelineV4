using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8c — pure mapping from a set of failed objective scorers to a
/// single canonical validator label, suitable for feeding into a
/// <see cref="MutationContext"/> for the locked mutation chain (Commit 8a).
/// </summary>
/// <remarks>
/// <para>
/// ValidationService (Commit 8b) emits an objective <see cref="ValidationReport"/>
/// containing one score per locked scorer. NarrativeService (Commit 8c, the
/// self-correction loop) reduces that down to a single validator label so the
/// mutation chain can pick exactly one repair strategy. The reduction is locked
/// here so the choice is reproducible across services and across runs.
/// </para>
/// <para>
/// Priority order (most-actionable first): identity-drift → off-prompt →
/// lipsync-drift → low-quality → low-aesthetic → phash-discontinuity. The
/// first failed scorer in this order is the one that drives the next mutation.
/// </para>
/// </remarks>
public static class ValidatorLabelMapper
{
    public const string LabelOffPrompt           = "off-prompt";
    public const string LabelIdentityDrift       = "identity-drift";
    public const string LabelLipsyncDrift        = "lipsync-drift";

    /// <summary>
    /// BNOS Commit 13 — raised by <c>IntentValidator</c> when measured energy diverges
    /// from the plan's <see cref="Script.NarrativeIntent"/> stakes/urgency/weight.
    /// Locked priority: ABOVE <see cref="LabelLowAesthetic"/>, BELOW <see cref="LabelLipsyncDrift"/>.
    /// </summary>
    public const string LabelIntentStakesMismatch = "intent-stakes-mismatch";

    /// <summary>
    /// BNOS Commit 14 — raised by <c>AudienceDisengagementValidator</c> when the
    /// simulated audience's <see cref="Audience.AudienceState.Engagement"/> falls
    /// below the configured floor. Locked priority: just BELOW intent (closer to
    /// authorial control) but ABOVE quality/aesthetic objective scorers.
    /// </summary>
    public const string LabelAudienceDisengagement = "audience-disengagement";

    /// <summary>
    /// BNOS Commit 14 — raised by <c>CognitiveOverloadValidator</c> when the
    /// simulated audience's <see cref="Audience.AudienceState.CognitiveLoad"/>
    /// rises above the configured ceiling.
    /// </summary>
    public const string LabelCognitiveOverload     = "cognitive-overload";

    /// <summary>
    /// BNOS Commit 15 — raised by <c>MemoryClosureValidator</c> when at least
    /// one <see cref="Memory.MemoryThread"/> is still <c>Open</c> at end-of-graph.
    /// Locked priority: BELOW intent (authorial gap), ABOVE audience (psychological).
    /// </summary>
    public const string LabelUnresolvedThread     = "unresolved-thread";

    /// <summary>
    /// BNOS Commit 15 — raised by <c>DanglingForeshadowValidator</c> when a
    /// setup's declared <c>memory.window</c> elapsed without payoff (mid-graph).
    /// </summary>
    public const string LabelDanglingForeshadow   = "dangling-foreshadow";

    public const string LabelLowQuality          = "low-quality";
    public const string LabelLowAesthetic        = "low-aesthetic";
    public const string LabelPhashDiscontinuity  = "phash-discontinuity";

    /// <summary>Locked scorer-name → validator-label table.</summary>
    public static readonly IReadOnlyDictionary<string, string> ScorerToLabel =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["clip"]        = LabelOffPrompt,
            ["insightface"] = LabelIdentityDrift,
            ["syncnet"]     = LabelLipsyncDrift,
            // BNOS Commit 13 — IntentValidator is plan-level, not artifact-level; it
            // surfaces directly via the "intent" pseudo-scorer name when callers want
            // to express "reduce these failed signals to a single label".
            ["intent"]      = LabelIntentStakesMismatch,
            // BNOS Commit 15 — narrative-memory pseudo-scorers; "memory" / "foreshadow"
            // surface the corresponding label.
            ["memory"]      = LabelUnresolvedThread,
            ["foreshadow"]  = LabelDanglingForeshadow,
            // BNOS Commit 14 — plan-level audience signals; "audience" / "cognitive" are
            // pseudo-scorers used by the reducer to surface the corresponding label.
            ["audience"]    = LabelAudienceDisengagement,
            ["cognitive"]   = LabelCognitiveOverload,
            ["brisque"]     = LabelLowQuality,
            ["aesthetic"]   = LabelLowAesthetic,
            ["phash"]       = LabelPhashDiscontinuity,
        };

    /// <summary>Locked priority — first match wins. Most-actionable failures first.</summary>
    public static readonly IReadOnlyList<string> Priority = new[]
    {
        "insightface",
        "clip",
        "syncnet",
        // BNOS Commit 13 — ABOVE low-aesthetic, BELOW lipsync-drift (locked).
        "intent",
        // BNOS Commit 15 — narrative-memory closure / foreshadow gaps, just BELOW intent.
        "memory",
        "foreshadow",
        // BNOS Commit 14 — audience-model-driven signals, just BELOW authorial intent.
        "audience",
        "cognitive",
        "brisque",
        "aesthetic",
        "phash",
    };

    /// <summary>
    /// Reduce a set of failed scorer names to a single canonical validator label.
    /// Returns <c>null</c> when nothing failed (no mutation needed).
    /// </summary>
    public static string? Reduce(IEnumerable<string>? failedScorerNames)
    {
        if (failedScorerNames is null) return null;

        var failedSet = new HashSet<string>(
            failedScorerNames.Where(s => !string.IsNullOrWhiteSpace(s)),
            StringComparer.OrdinalIgnoreCase);

        if (failedSet.Count == 0) return null;

        foreach (var scorer in Priority)
        {
            if (failedSet.Contains(scorer))
            {
                return ScorerToLabel[scorer];
            }
        }

        // Unknown scorer name(s) — surface a sentinel rather than null so the
        // loop can park the job for review instead of pretending all is well.
        return "unknown-validator";
    }

    /// <summary>
    /// Build a <see cref="MutationContext"/> from the reduced label + caller-supplied
    /// optional anchors. Returns <c>null</c> when <paramref name="failedScorerNames"/>
    /// reduces to "no failure".
    /// </summary>
    public static MutationContext? BuildContext(
        IEnumerable<string>? failedScorerNames,
        int currentTimeSeconds = 0,
        string? targetNodeId = null,
        string? diagnosticMessage = null)
    {
        var label = Reduce(failedScorerNames);
        if (label is null) return null;

        return new MutationContext(
            ValidatorLabel: label,
            CurrentTimeSeconds: currentTimeSeconds,
            TargetNodeId: targetNodeId,
            DiagnosticMessage: diagnosticMessage);
    }
}
