using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Audience;

/// <summary>
/// BNOS Commit 14 — pluggable audience-state advancer.
///
/// <para>
/// Given the previous <see cref="AudienceState"/> and the just-executed
/// <see cref="NarrativeNode"/>, return the next <see cref="AudienceState"/>.
/// Implementations MUST be pure: no clock, no random, no I/O. The
/// <see cref="DeterministicAudienceSimulator"/> shipped here is the locked
/// reference; future ML.NET predictors will live behind this interface
/// when ≥ 5,000 labelled traces exist (re-entry per critic-response §7).
/// </para>
/// </summary>
public interface IAudienceSimulator
{
    /// <summary>Stable label used in diagnostics + audit traces.</summary>
    string Name { get; }

    /// <summary>
    /// Apply <paramref name="node"/> to <paramref name="previous"/>. Output
    /// MUST be the same for the same input (§I-2).
    /// </summary>
    AudienceState Step(AudienceState previous, NarrativeNode node);
}
