// Bharat Cinema OS · N1 sub-step N1.4 · RenderTierGate.
//
// Pure-static structural enforcer. The render farm refuses any
// non-T720 render unless a signed RenderTierPermission is presented
// that satisfies ALL of:
//
//   (a) signature verifies under (eExp, n),
//   (b) permission.Tier == requestedTier   (no cross-tier escalation),
//   (c) permission.FilmId == filmId        (per-FilmId scope),
//   (d) permission.TriggerPhrase ==
//       ExpectedTriggerPhrase(tier, filmId) (verbatim brother phrase).
//
// Any failure → throw InvalidOperationException with EXACT reason
// "cinema.render.tier|permission-scope-violation" — this is the
// single audit signal the orchestrator listens for.
//
// Reason-trace on success:
// "cinema.render.tier|unlocked:<tier>:<filmId>" (T1080+),
// "cinema.render.tier|default-t720"             (T720 lane).

using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.Render.V1.Tier;

public static class RenderTierGate
{
    public const string Ns = "cinema.render.tier.gate";

    /// <summary>
    /// Canonical brother-locked trigger phrase for unlocking a given
    /// non-default tier for an exact FilmId. T720 is the default
    /// lane; calling this with T720 is a contract error.
    /// </summary>
    public static string ExpectedTriggerPhrase(string tier, string filmId)
    {
        if (string.IsNullOrWhiteSpace(filmId))
            throw new InvalidOperationException(Reason("film-id-empty"));
        return tier switch
        {
            RenderTier.T1080 => $"proceed brother unlock 1080p for {filmId}",
            RenderTier.T2K   => $"proceed brother unlock 2k for {filmId}",
            RenderTier.T4K   => $"proceed brother unlock 4k for {filmId}",
            // N2 (RARG) additive extension — Law 15.
            RenderTier.T8K   => $"proceed brother unlock 8k for {filmId}",
            RenderTier.T720  => throw new InvalidOperationException(Reason("tier-needs-no-permission")),
            _                => throw new InvalidOperationException(Reason("tier-unknown")),
        };
    }

    /// <summary>
    /// Authorize a render request at <paramref name="requestedTier"/>
    /// for <paramref name="filmId"/>. T720 → always allowed,
    /// permission may be null. Otherwise permission must be present,
    /// signature-verified, tier-bound, FilmId-bound, and carry the
    /// exact brother trigger phrase. Returns the reason-trace string.
    /// Throws with reason "cinema.render.tier|permission-scope-violation"
    /// on ANY failure (single audit signal).
    /// </summary>
    public static string Authorize(
        string requestedTier,
        string filmId,
        RenderTierPermission? permission,
        BigInteger eExp,
        BigInteger n)
    {
        if (!RenderTier.IsKnown(requestedTier))
            throw new InvalidOperationException(ScopeViolation());
        if (string.IsNullOrWhiteSpace(filmId))
            throw new InvalidOperationException(ScopeViolation());

        if (!RenderTier.RequiresPermission(requestedTier))
            return RenderTierPermissionSigner.Reason("default-t720");

        if (permission is null)
            throw new InvalidOperationException(ScopeViolation());

        if (!RenderTierPermissionSigner.Verify(permission, eExp, n))
            throw new InvalidOperationException(ScopeViolation());

        if (!string.Equals(permission.Tier, requestedTier, StringComparison.Ordinal))
            throw new InvalidOperationException(ScopeViolation());

        if (!string.Equals(permission.FilmId, filmId, StringComparison.Ordinal))
            throw new InvalidOperationException(ScopeViolation());

        var expected = ExpectedTriggerPhrase(requestedTier, filmId);
        if (!string.Equals(permission.TriggerPhrase, expected, StringComparison.Ordinal))
            throw new InvalidOperationException(ScopeViolation());

        return RenderTierPermissionSigner.Reason($"unlocked:{requestedTier}:{filmId}");
    }

    /// <summary>The single audit-signal reason emitted on any refusal.</summary>
    private static string ScopeViolation() =>
        RenderTierPermissionSigner.Reason("permission-scope-violation");

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
