// Bharat Cinema OS · N11 sub-step N11.8 · BpfGate.
//
// Single family audit signal: "cinema.bpf|intermediate-violation".
//
// Validate(intermediate, intensitySamples, tiles, signedClaim):
//   - intermediate + claim sigs verify.
//   - re-hash intensitySamples → matches IntensitySamplesHashBlake2b.
//   - re-hash reason-trace block → matches ReasonTraceBlockHashBlake2b.
//   - claim.ClaimHashBlake2b == intermediate.ProvenanceClaimHashBlake2b.
//
// ValidateRefusal(refusal): sig verifies.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Bpf.V1.Container;

public static class BpfGate
{
    public const string Ns          = "cinema.bpf.gate";
    public const string FamilyNs    = "cinema.bpf";
    public const string AuditDetail = "intermediate-violation";

    public static void Validate(
        BpfIntermediate                intermediate,
        float[]                        intensitySamples,
        IReadOnlyList<ReasonTraceTile> tiles,
        ProvenanceClaim                signedClaim,
        BigInteger                     eExp,
        BigInteger                     n)
    {
        if (intermediate is null || intensitySamples is null || tiles is null || signedClaim is null)
            throw new InvalidOperationException(Violation());

        if (!BpfIntermediateSigner.Verify(intermediate, eExp, n)) throw new InvalidOperationException(Violation());
        if (!ProvenanceClaimSigner.Verify(signedClaim, eExp, n))  throw new InvalidOperationException(Violation());

        string recomputedIntensity;
        string recomputedTrace;
        try
        {
            recomputedIntensity = BpfWriter.HashIntensitySamples(intensitySamples);
            recomputedTrace     = BpfWriter.HashReasonTraceBlock(tiles);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }

        if (!string.Equals(recomputedIntensity, intermediate.IntensitySamplesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(recomputedTrace, intermediate.ReasonTraceBlockHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(signedClaim.ClaimHashBlake2b, intermediate.ProvenanceClaimHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateRefusal(
        BpfRefusalRecord refusal,
        BigInteger       eExp,
        BigInteger       n)
    {
        if (refusal is null) throw new InvalidOperationException(Violation());
        if (!BpfRefusalRecordSigner.Verify(refusal, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";
}
