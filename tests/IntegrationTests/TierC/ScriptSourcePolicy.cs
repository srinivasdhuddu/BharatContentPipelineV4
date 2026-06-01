// Tier-C · Phase C4 — ScriptSourcePolicy.
//
// Single source of truth for how a Tier-C test decides what to write into
// the manifest's `scriptSource` field, AND when to refuse to silently fall
// back to the hardcoded plan.
//
// Lock-plan rule (docs/TIER_C_REAL_LOCK_PLAN.md Phase C4 stage 3):
//   * KeyMissing  → fallback ALLOWED → "hardcoded-fallback (no-azure-key)".
//   * Cached      → use cache         → "cache".
//   * AzureFresh  → use api result    → "gpt-5.2-chat".
//   * CallFailed  → fallback FORBIDDEN → throw with Ns-prefixed reason.
//
// Reason-trace namespace: tierc.script.source.<axis>
//
// Pure stateless static class — charter rule #7. No dependencies on the
// untracked AzureChatScriptHelper / FiveTier suite — self-contained so the
// gate can run in CI before the rest of the FiveTier files land.

using System.Globalization;

namespace IntegrationTests.TierC;

public enum ScriptCallOutcome
{
    /// <summary>API key + endpoint absent → silent fallback is acceptable.</summary>
    KeyMissing,
    /// <summary>Cached plan reused from disk → no API call needed.</summary>
    Cached,
    /// <summary>Azure responded 2xx with a parsed plan of the correct shape.</summary>
    AzureFresh,
    /// <summary>API key present but Azure returned non-2xx (e.g. 400/401/429/5xx).</summary>
    HttpError,
    /// <summary>Azure responded 2xx but the JSON shape was wrong (wrong beat count etc).</summary>
    BadShape,
    /// <summary>Azure responded 2xx but the JSON failed to deserialize.</summary>
    ParseError
}

/// <summary>
/// Verdict the policy produces. Records the manifest tag, whether the
/// caller must throw, and the Ns-prefixed reason-trace string for logs.
/// </summary>
public sealed record ScriptSourceVerdict(
    string Tag,
    bool MustThrow,
    string Reason);

/// <summary>
/// Stateless classifier — charter rule #7. Reason-trace echoed on every
/// verdict via <see cref="ScriptSourceVerdict.Reason"/>.
/// </summary>
public static class ScriptSourcePolicy
{
    /// <summary>Reason-trace namespace echoed in every verdict.</summary>
    public const string Ns = "tierc.script.source";

    /// <summary>Manifest tag for the gpt-5.2-chat happy path.</summary>
    public const string TagAzureFresh = "gpt-5.2-chat";

    /// <summary>Manifest tag for an on-disk cached plan reuse.</summary>
    public const string TagCache = "cache";

    /// <summary>Manifest tag for the legitimate no-key fallback.</summary>
    public const string TagFallbackNoKey = "hardcoded-fallback (no-azure-key)";

    /// <summary>
    /// Decide what `scriptSource` should say (and whether to throw).
    /// </summary>
    /// <param name="outcome">What actually happened when the test tried to fetch a plan.</param>
    /// <param name="detail">
    /// Free-form detail (e.g. HTTP body tail, exception message). Forwarded into
    /// the Ns-prefixed reason on failure paths so logs stay diagnosable.
    /// </param>
    public static ScriptSourceVerdict Classify(ScriptCallOutcome outcome, string? detail = null)
    {
        var det = string.IsNullOrWhiteSpace(detail) ? "" : Truncate(detail!, 200);

        return outcome switch
        {
            ScriptCallOutcome.AzureFresh => new ScriptSourceVerdict(
                Tag:       TagAzureFresh,
                MustThrow: false,
                Reason:    $"[{Ns}.azureFresh] tag=\"{TagAzureFresh}\""),

            ScriptCallOutcome.Cached => new ScriptSourceVerdict(
                Tag:       TagCache,
                MustThrow: false,
                Reason:    $"[{Ns}.cache] tag=\"{TagCache}\""),

            ScriptCallOutcome.KeyMissing => new ScriptSourceVerdict(
                Tag:       TagFallbackNoKey,
                MustThrow: false,
                Reason:    $"[{Ns}.keyMissing] tag=\"{TagFallbackNoKey}\""),

            ScriptCallOutcome.HttpError => new ScriptSourceVerdict(
                Tag:       "",
                MustThrow: true,
                Reason:    $"[{Ns}.httpError] {det}"),

            ScriptCallOutcome.BadShape => new ScriptSourceVerdict(
                Tag:       "",
                MustThrow: true,
                Reason:    $"[{Ns}.badShape] {det}"),

            ScriptCallOutcome.ParseError => new ScriptSourceVerdict(
                Tag:       "",
                MustThrow: true,
                Reason:    $"[{Ns}.parseError] {det}"),

            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome,
                $"[{Ns}.unknown] unhandled ScriptCallOutcome value")
        };
    }

    /// <summary>
    /// Convenience: project an HTTP status code onto the policy. Treats
    /// 200-299 as success-ish (<see cref="ScriptCallOutcome.AzureFresh"/>),
    /// anything else as <see cref="ScriptCallOutcome.HttpError"/>.
    /// </summary>
    public static ScriptCallOutcome FromHttpStatus(int statusCode) =>
        (statusCode >= 200 && statusCode < 300)
            ? ScriptCallOutcome.AzureFresh
            : ScriptCallOutcome.HttpError;

    /// <summary>
    /// Convenience: produce the Ns-prefixed string used to compose the
    /// detail string for an HTTP failure (status + truncated body).
    /// </summary>
    public static string FormatHttpDetail(int statusCode, string? bodyTail) =>
        string.Format(
            CultureInfo.InvariantCulture,
            "azure-{0}: {1}",
            statusCode,
            string.IsNullOrWhiteSpace(bodyTail) ? "(no body)" : Truncate(bodyTail!, 200));

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}
