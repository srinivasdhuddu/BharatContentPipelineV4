// Bharat Cinema OS · N16 sub-step N16.8 · CclGate.
//
// Single family audit signal: "cinema.ccl|report-violation".

using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public static class CclGate
{
    public const string Ns          = "cinema.ccl.gate";
    public const string FamilyNs    = "cinema.ccl";
    public const string AuditDetail = "report-violation";

    public static void Validate(
        CclVerificationReport               report,
        IReadOnlyList<CclAxisDeclaration>   signedDeclarations,
        IReadOnlyList<CclAxisObservation>   signedObservations,
        BigInteger                          eExp,
        BigInteger                          n)
    {
        if (report is null || signedDeclarations is null || signedObservations is null)
            throw new InvalidOperationException(Violation());

        if (!CclVerificationReportSigner.Verify(report, eExp, n))
            throw new InvalidOperationException(Violation());

        foreach (var d in signedDeclarations)
        {
            if (d is null || !CclAxisDeclarationSigner.Verify(d, eExp, n))
                throw new InvalidOperationException(Violation());
        }
        foreach (var o in signedObservations)
        {
            if (o is null || !CclAxisObservationSigner.Verify(o, eExp, n))
                throw new InvalidOperationException(Violation());
        }

        CclVerificationReport replayed;
        try
        {
            replayed = CclVerifier.Verify(signedDeclarations, signedObservations, report.CompositionRef, report.Seed);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }

        if (!string.Equals(report.VerdictsCsv, replayed.VerdictsCsv, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (report.VerdictCount != replayed.VerdictCount
            || report.PassCount  != replayed.PassCount
            || report.FailCount  != replayed.FailCount
            || report.SampleCount != replayed.SampleCount
            || report.AxisCount   != replayed.AxisCount
            || report.OverallPass != replayed.OverallPass)
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateVerdict(
        CclAxisVerdict verdict,
        BigInteger     eExp,
        BigInteger     n)
    {
        if (verdict is null) throw new InvalidOperationException(Violation());
        if (!CclAxisVerdictSigner.Verify(verdict, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateRefusal(
        CclRefusalRecord refusal,
        BigInteger       eExp,
        BigInteger       n)
    {
        if (refusal is null) throw new InvalidOperationException(Violation());
        if (!CclRefusalRecordSigner.Verify(refusal, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";
}
