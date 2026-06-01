using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Narrative.Graph;

/// <summary>
/// BNOS Layer 1 — open extension bag attached to every <see cref="NarrativeNode"/>.
/// Holds optional energy-delta overrides (otherwise <c>EnergyTransitionRules</c> defaults apply)
/// plus a free-form tag dictionary the upstream services can use to thread metadata
/// through without mutating the core graph schema.
/// </summary>
/// <param name="TensionDeltaOverride">If set, replaces the rule-derived tension delta for this node.</param>
/// <param name="ConflictDeltaOverride">If set, replaces the rule-derived conflict delta for this node.</param>
/// <param name="DialoguePressureDeltaOverride">If set, replaces the rule-derived dialogue-pressure delta.</param>
/// <param name="Tags">Free-form tag bag. Preserved verbatim across the VM run.</param>
public sealed record NodePayload(
    double? TensionDeltaOverride = null,
    double? ConflictDeltaOverride = null,
    double? DialoguePressureDeltaOverride = null,
    IReadOnlyDictionary<string, string>? Tags = null)
{
    /// <summary>Empty payload singleton — use this when a node carries no overrides.</summary>
    public static readonly NodePayload Empty = new(
        TensionDeltaOverride: null,
        ConflictDeltaOverride: null,
        DialoguePressureDeltaOverride: null,
        Tags: ImmutableDictionary<string, string>.Empty);
}
