// Bharat Cinema OS · N12 sub-step N12.7 · RasGate.
//
// Single family audit signal: "cinema.ras|dispatch-violation".
//
// Validate(map, dispatch): both sigs verify + MapHash binding +
//   Width/Height match + re-Plan reproduces DispatchHashBlake2b +
//   AttentionPeak match + ReasonTraceCsv match.
// ValidateRefusal(refusal): sig verifies.

using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.Ras.V1.Sampler;

public static class RasGate
{
    public const string Ns          = "cinema.ras.gate";
    public const string FamilyNs    = "cinema.ras";
    public const string AuditDetail = "dispatch-violation";

    public static void Validate(
        AttentionImportanceMap map,
        RasDispatchManifest    dispatch,
        int                    uniformBaselineSamples,
        BigInteger             eExp,
        BigInteger             n)
    {
        if (map is null || dispatch is null)
            throw new InvalidOperationException(Violation());

        if (!AttentionImportanceMapSigner.Verify(map, eExp, n))   throw new InvalidOperationException(Violation());
        if (!RasDispatchManifestSigner.Verify(dispatch, eExp, n)) throw new InvalidOperationException(Violation());

        if (!string.Equals(dispatch.MapHashBlake2b, map.MapHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (dispatch.Width  != map.Width)  throw new InvalidOperationException(Violation());
        if (dispatch.Height != map.Height) throw new InvalidOperationException(Violation());

        RasDispatchManifest replayed;
        try
        {
            replayed = RasSamplePlanner.Plan(
                signedMap:               map,
                seed:                    dispatch.Seed,
                totalBudgetSamples:      dispatch.TotalBudgetSamples,
                uniformBaselineSamples:  uniformBaselineSamples,
                shotRef:                 dispatch.ShotRef);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }

        if (!string.Equals(dispatch.DispatchHashBlake2b, replayed.DispatchHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
        if (dispatch.AttentionPeakX != replayed.AttentionPeakX) throw new InvalidOperationException(Violation());
        if (dispatch.AttentionPeakY != replayed.AttentionPeakY) throw new InvalidOperationException(Violation());
        if (!string.Equals(dispatch.ReasonTraceCsv, replayed.ReasonTraceCsv, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateRefusal(
        RasRefusalRecord refusal,
        BigInteger       eExp,
        BigInteger       n)
    {
        if (refusal is null) throw new InvalidOperationException(Violation());
        if (!RasRefusalRecordSigner.Verify(refusal, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";
}
