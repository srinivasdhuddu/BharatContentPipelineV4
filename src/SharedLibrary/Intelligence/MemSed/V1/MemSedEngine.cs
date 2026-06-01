// Bharat Cinema OS · Tier 3.4 (BE-16) · Sedimenter + Accessor + Signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.MemSed.V1;

public static class MemSedSedimenter
{
    public const string Ns = "cinema.metaphysics.memsed.sedimenter";

    public static MemSedStratum Append(
        IReadOnlyList<MemSedStratum> existingForAnchor,
        string      anchorId,
        long        logicalTimestamp,
        StratumKind kind,
        double      deposit,
        double      decayCoefficient,
        double      amplifyCoefficient,
        BigInteger  d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(anchorId))
            throw new InvalidOperationException(Reason("anchor-id-empty"));
        if (logicalTimestamp < 0)
            throw new InvalidOperationException(Reason($"timestamp-negative|{logicalTimestamp}"));
        ValidateScalar("deposit",  deposit,          MemSedStratum.DepositMin,  MemSedStratum.DepositMax);
        ValidateScalar("decay",    decayCoefficient, MemSedStratum.DecayMin,    MemSedStratum.DecayMax);
        ValidateScalar("amplify",  amplifyCoefficient, MemSedStratum.AmplifyMin, MemSedStratum.AmplifyMax);

        var prevHash = MemSedStratum.GenesisPrevMarker;
        if (existingForAnchor is { Count: > 0 })
        {
            var lastForAnchor = existingForAnchor[^1];
            if (!string.Equals(lastForAnchor.AnchorId, anchorId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason($"anchor-id-mismatch|{lastForAnchor.AnchorId}|{anchorId}"));
            if (lastForAnchor.LogicalTimestamp > logicalTimestamp)
                throw new InvalidOperationException(Reason($"timestamp-non-monotonic|prev={lastForAnchor.LogicalTimestamp}|new={logicalTimestamp}"));
            prevHash = lastForAnchor.StratumHashBlake2b;
        }

        var draft = new MemSedStratum(
            AnchorId:            anchorId,
            LogicalTimestamp:    logicalTimestamp,
            Kind:                kind,
            KindOrdinal:         (int)kind,
            Deposit:             deposit,
            DecayCoefficient:    decayCoefficient,
            AmplifyCoefficient:  amplifyCoefficient,
            PrevHashBlake2b:     prevHash,
            StratumHashBlake2b:  "",
            SignatureHex:        "");

        var key  = BuildHashKey(draft);
        var hash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            StratumHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MemSedStratum s, string expectedPrevHash, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if ((int)s.Kind != s.KindOrdinal) return false;
        if (!string.Equals(s.PrevHashBlake2b, expectedPrevHash, StringComparison.Ordinal)) return false;
        if (string.IsNullOrEmpty(s.StratumHashBlake2b)) return false;
        if (string.IsNullOrEmpty(s.SignatureHex)) return false;
        if (s.Deposit  < MemSedStratum.DepositMin || s.Deposit  > MemSedStratum.DepositMax) return false;
        if (s.DecayCoefficient   < MemSedStratum.DecayMin    || s.DecayCoefficient   > MemSedStratum.DecayMax)   return false;
        if (s.AmplifyCoefficient < MemSedStratum.AmplifyMin  || s.AmplifyCoefficient > MemSedStratum.AmplifyMax) return false;

        var draft = s with { StratumHashBlake2b = "", SignatureHex = "" };
        var key   = BuildHashKey(draft);
        var hash  = Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.StratumHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    public static bool VerifyChain(IReadOnlyList<MemSedStratum> chain, BigInteger eExp, BigInteger n)
    {
        if (chain is null) return false;
        var expectedPrev = MemSedStratum.GenesisPrevMarker;
        foreach (var s in chain)
        {
            if (!Verify(s, expectedPrev, eExp, n)) return false;
            expectedPrev = s.StratumHashBlake2b;
        }
        return true;
    }

    private static string BuildHashKey(MemSedStratum s) =>
        string.Join("|", new[]
        {
            s.AnchorId,
            s.LogicalTimestamp.ToString(CultureInfo.InvariantCulture),
            s.KindOrdinal     .ToString(CultureInfo.InvariantCulture),
            s.Deposit            .ToString("G17", CultureInfo.InvariantCulture),
            s.DecayCoefficient   .ToString("G17", CultureInfo.InvariantCulture),
            s.AmplifyCoefficient .ToString("G17", CultureInfo.InvariantCulture),
            s.PrevHashBlake2b,
        });

    private static void ValidateScalar(string name, double v, double lo, double hi)
    {
        if (double.IsNaN(v) || double.IsInfinity(v))
            throw new InvalidOperationException(Reason($"{name}-non-finite|{v}"));
        if (v < lo || v > hi)
            throw new InvalidOperationException(Reason($"{name}-out-of-range|{v}"));
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class MemSedAccessor
{
    public const string Ns = "cinema.metaphysics.memsed.accessor";

    public static MemSedSummary Summarize(
        string anchorId,
        long   queryTimestamp,
        IReadOnlyList<MemSedStratum> chain)
    {
        if (string.IsNullOrEmpty(anchorId))
            throw new InvalidOperationException(Reason("anchor-id-empty"));
        if (queryTimestamp < 0)
            throw new InvalidOperationException(Reason($"query-timestamp-negative|{queryTimestamp}"));
        ArgumentNullException.ThrowIfNull(chain);

        double mem = 0, tra = 0, myt = 0;
        var mythicOccurrences = 0;

        // Count Mythic occurrences for amplification (independent of order).
        foreach (var s in chain)
            if (s.Kind == StratumKind.Mythic && s.LogicalTimestamp <= queryTimestamp)
                mythicOccurrences++;

        foreach (var s in chain.OrderBy(x => x.LogicalTimestamp).ThenBy(x => x.KindOrdinal))
        {
            if (!string.Equals(s.AnchorId, anchorId, StringComparison.Ordinal)) continue;
            if (s.LogicalTimestamp > queryTimestamp) continue;
            var depth = (double)(queryTimestamp - s.LogicalTimestamp);

            switch (s.Kind)
            {
                case StratumKind.Memory:
                    mem += Clamp01(s.Deposit * Math.Exp(-s.DecayCoefficient * depth));
                    break;
                case StratumKind.Trauma:
                    var raw = s.Deposit * Math.Exp(-s.DecayCoefficient * depth);
                    tra += Math.Max(MemSedStratum.TraumaFloor, raw);
                    break;
                case StratumKind.Mythic:
                    var amp = 1.0 + s.AmplifyCoefficient * Math.Log(1.0 + mythicOccurrences);
                    myt += Clamp01(s.Deposit * amp * Math.Exp(-s.DecayCoefficient * depth));
                    break;
                default:
                    throw new InvalidOperationException(Reason($"stratum-kind-unknown|{s.Kind}"));
            }
        }

        var count = chain.Count(x => string.Equals(x.AnchorId, anchorId, StringComparison.Ordinal)
                                  && x.LogicalTimestamp <= queryTimestamp);

        return new MemSedSummary(
            AnchorId:        anchorId,
            QueryTimestamp:  queryTimestamp,
            StratumCount:    count,
            MemoryInfluence: mem,
            TraumaInfluence: tra,
            MythicInfluence: myt,
            TotalInfluence:  mem + tra + myt);
    }

    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

    private static string Reason(string detail) => $"{Ns}/{detail}";
}
