// Bharat Cinema OS · N15 sub-step N15.6 · DwGate.
//
// Single family audit signal: "cinema.dw|determinism-drift".

using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Dw.V1.Log;

public static class DwGate
{
    public const string Ns          = "cinema.dw.gate";
    public const string FamilyNs    = "cinema.dw";
    public const string AuditDetail = "determinism-drift";

    public static void Validate(
        DwAppendOnlyLog log,
        BigInteger      eExp,
        BigInteger      n)
    {
        if (log is null) throw new InvalidOperationException(Violation());
        if (!log.VerifyChain(eExp, n))
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateEntries(
        IReadOnlyList<DwMerkleEntry> entries,
        BigInteger                   eExp,
        BigInteger                   n)
    {
        if (entries is null) throw new InvalidOperationException(Violation());
        if (!DwAppendOnlyLog.VerifyEntriesChain(entries, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateRefusal(
        DwDriftRefusal refusal,
        BigInteger     eExp,
        BigInteger     n)
    {
        if (refusal is null) throw new InvalidOperationException(Violation());
        if (!DwDriftRefusalSigner.Verify(refusal, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";
}
