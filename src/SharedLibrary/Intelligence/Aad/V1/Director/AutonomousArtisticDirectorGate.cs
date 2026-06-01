// Bharat Cinema OS · N5 sub-step N5.6 · AutonomousArtisticDirectorGate.
//
// Pure-static structural enforcer of the §14 AAD contract.
// Single audit signal: "cinema.aad|director-violation" (bound to
// the FAMILY namespace so the orchestrator listens for one signal
// across the whole AAD subsystem).
//
// Contract rules (all must hold):
//   (a) anchor signature verifies.
//   (b) prior  signature verifies.
//   (c) taste  signature verifies.
//   (d) taste.AnchorHashBlake2b       == anchor.AnchorHashBlake2b.
//   (e) taste.PriorFeatureHashBlake2b == prior.PriorFeatureHashBlake2b.
//   (f) taste.OperatorOverrideTag is empty (§14 "no operator").
//   (g) RasaWeightsCsv parses to exactly the canonical 8 axes
//       summing to 10000 (no rounding drift).

using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.Aad.V1.Director;

public static class AutonomousArtisticDirectorGate
{
    public const string Ns          = "cinema.aad.director.gate";
    public const string FamilyNs    = "cinema.aad";
    public const string AuditDetail = "director-violation";

    public static void Validate(
        CharterTasteAnchor     anchor,
        PriorWorkFeatureVector prior,
        AadTasteVector         taste,
        BigInteger             eExp,
        BigInteger             n)
    {
        if (anchor is null) throw new InvalidOperationException(DirectorViolation());
        if (prior  is null) throw new InvalidOperationException(DirectorViolation());
        if (taste  is null) throw new InvalidOperationException(DirectorViolation());

        if (!CharterTasteAnchorSigner.Verify(anchor, eExp, n))
            throw new InvalidOperationException(DirectorViolation());
        if (!PriorWorkFeatureVectorSigner.Verify(prior, eExp, n))
            throw new InvalidOperationException(DirectorViolation());
        if (!AadTasteVectorSigner.Verify(taste, eExp, n))
            throw new InvalidOperationException(DirectorViolation());

        if (!string.Equals(taste.AnchorHashBlake2b, anchor.AnchorHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(DirectorViolation());
        if (!string.Equals(taste.PriorFeatureHashBlake2b, prior.PriorFeatureHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(DirectorViolation());

        if (!string.IsNullOrEmpty(taste.OperatorOverrideTag))
            throw new InvalidOperationException(DirectorViolation());

        if (!AadTasteVectorSigner.TryParseRasaCsv(taste.RasaWeightsCsv, out var kv, out var sum) ||
            sum != AadTasteVectorSigner.RasaSumBp ||
            !AadTasteVectorSigner.RasaKeysCanonical(kv))
            throw new InvalidOperationException(DirectorViolation());
    }

    /// <summary>The single audit-signal reason emitted on any contract refusal.</summary>
    private static string DirectorViolation() => $"{FamilyNs}|{AuditDetail}";

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
