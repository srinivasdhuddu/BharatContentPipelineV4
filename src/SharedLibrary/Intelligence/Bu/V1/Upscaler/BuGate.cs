// Bharat Cinema OS · N17 sub-step N17.8 · BuGate.
//
// Single family audit signal: "cinema.bu|report-violation".

using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Bu.V1.Upscaler;

public static class BuGate
{
    public const string Ns          = "cinema.bu.gate";
    public const string FamilyNs    = "cinema.bu";
    public const string AuditDetail = "report-violation";

    public static void Validate(
        BuUpscaleReport                  report,
        IReadOnlyList<BuUpscaleRequest>  signedRequests,
        IReadOnlyList<BuUpscaleOutcome>  signedOutcomes,
        BigInteger                       eExp,
        BigInteger                       n)
    {
        if (report is null || signedRequests is null || signedOutcomes is null)
            throw new InvalidOperationException(Violation());

        if (!BuUpscaleReportSigner.Verify(report, eExp, n))
            throw new InvalidOperationException(Violation());

        foreach (var r in signedRequests)
        {
            if (r is null || !BuUpscaleRequestSigner.Verify(r, eExp, n))
                throw new InvalidOperationException(Violation());
        }
        foreach (var o in signedOutcomes)
        {
            if (o is null || !BuUpscaleOutcomeSigner.Verify(o, eExp, n))
                throw new InvalidOperationException(Violation());
        }

        BuUpscaleReport replayed;
        try
        {
            replayed = BuUpscaler.Verify(signedRequests, signedOutcomes, report.JobRef, report.Seed);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }

        if (!string.Equals(report.VerdictsCsv, replayed.VerdictsCsv, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (report.VerdictCount != replayed.VerdictCount
            || report.PassCount != replayed.PassCount
            || report.FailCount != replayed.FailCount
            || report.SampleCount != replayed.SampleCount
            || report.KernelCount != replayed.KernelCount
            || report.OverallPass != replayed.OverallPass)
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateVerdict(BuUpscaleVerdict verdict, BigInteger eExp, BigInteger n)
    {
        if (verdict is null) throw new InvalidOperationException(Violation());
        if (!BuUpscaleVerdictSigner.Verify(verdict, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateRefusal(BuRefusalRecord refusal, BigInteger eExp, BigInteger n)
    {
        if (refusal is null) throw new InvalidOperationException(Violation());
        if (!BuRefusalRecordSigner.Verify(refusal, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";
}
