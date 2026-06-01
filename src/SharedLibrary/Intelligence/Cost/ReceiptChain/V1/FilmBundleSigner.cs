// Bharat Cinema OS · Tier 2.9 · FilmBundleSigner.
//
// Pure-static signer for the 5-step receipt chain. Mints individual
// stage receipts (chained by prev-hash) and a parent FilmBundle that
// hashes the chain + signs via charter RSA. Ns "cinema.cost.receipt-
// chain". Vow-4 brutal-honesty: refuses out-of-order stages, broken
// prev-hash links, or non-positive cost amounts.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cost.ReceiptChain.V1;

public static class FilmBundleSigner
{
    public const string NsStage  = "cinema.cost.receipt-chain.stage";
    public const string NsBundle = "cinema.cost.receipt-chain.bundle";

    private static readonly IReadOnlyList<(int Ordinal, string Name)> LockedStageOrder = new[]
    {
        (ChainedStageReceipt.StageOrdinalPlan,    ChainedStageReceipt.StagePlan),
        (ChainedStageReceipt.StageOrdinalCompose, ChainedStageReceipt.StageCompose),
        (ChainedStageReceipt.StageOrdinalRender,  ChainedStageReceipt.StageRender),
        (ChainedStageReceipt.StageOrdinalScore,   ChainedStageReceipt.StageScore),
        (ChainedStageReceipt.StageOrdinalReflect, ChainedStageReceipt.StageReflect),
    };

    public static IReadOnlyList<(int Ordinal, string Name)> CanonicalStageOrder() => LockedStageOrder;

    public static ChainedStageReceipt MintStage(
        int       stageOrdinal,
        string    stageName,
        string    jobId,
        string    stageId,
        long      seed,
        string    kernelTraceId,
        string    prevReceiptHashBlake2b,
        string    stageOutputHashBlake2b,
        CostEntry cost,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ValidateStageHeader(stageOrdinal, stageName);
        if (string.IsNullOrWhiteSpace(jobId))         throw new InvalidOperationException(ReasonStage("job-id-empty"));
        if (string.IsNullOrWhiteSpace(stageId))       throw new InvalidOperationException(ReasonStage("stage-id-empty"));
        if (string.IsNullOrWhiteSpace(kernelTraceId)) throw new InvalidOperationException(ReasonStage("kernel-trace-id-empty"));
        if (string.IsNullOrEmpty(stageOutputHashBlake2b))
            throw new InvalidOperationException(ReasonStage("stage-output-hash-empty"));
        if (stageOrdinal == ChainedStageReceipt.StageOrdinalPlan)
        {
            if (prevReceiptHashBlake2b != ChainedStageReceipt.GenesisPrevHash)
                throw new InvalidOperationException(ReasonStage("plan-prev-hash-not-genesis"));
        }
        else
        {
            if (string.IsNullOrEmpty(prevReceiptHashBlake2b))
                throw new InvalidOperationException(ReasonStage("non-plan-prev-hash-empty"));
        }
        ArgumentNullException.ThrowIfNull(cost);
        if (cost.UnitsCount < 0 || cost.AmountMicroUsd < 0)
            throw new InvalidOperationException(ReasonStage("negative-cost"));

        var draft = new ChainedStageReceipt(
            Schema:                 ChainedStageReceipt.SchemaTag,
            StageOrdinal:           stageOrdinal,
            StageName:              stageName,
            JobId:                  jobId,
            StageId:                stageId,
            Seed:                   seed,
            KernelTraceId:          kernelTraceId,
            PrevReceiptHashBlake2b: prevReceiptHashBlake2b,
            StageOutputHashBlake2b: stageOutputHashBlake2b,
            Cost:                   cost,
            ReceiptHashBlake2b:     "",
            SignatureHex:           "");

        var bytes = CanonicalJson(draft, isBundle: false);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);

        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyStage(ChainedStageReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.Schema != ChainedStageReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;

        var bytes = CanonicalJson(r, isBundle: false);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static FilmBundle MintBundle(
        string jobId,
        IReadOnlyList<ChainedStageReceipt> receipts,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipts);
        if (string.IsNullOrWhiteSpace(jobId))
            throw new InvalidOperationException(ReasonBundle("job-id-empty"));
        if (receipts.Count != ChainedStageReceipt.ChainLength)
            throw new InvalidOperationException(ReasonBundle("chain-length-not-five"));

        for (int i = 0; i < receipts.Count; i++)
        {
            var r = receipts[i];
            var (expectedOrdinal, expectedName) = LockedStageOrder[i];
            if (r.StageOrdinal != expectedOrdinal)
                throw new InvalidOperationException(ReasonBundle($"stage-out-of-order|expected={expectedOrdinal}|got={r.StageOrdinal}"));
            if (r.StageName != expectedName)
                throw new InvalidOperationException(ReasonBundle($"stage-name-mismatch|expected={expectedName}|got={r.StageName}"));
            if (r.JobId != jobId)
                throw new InvalidOperationException(ReasonBundle("job-id-cross-receipt-mismatch"));

            var expectedPrev = i == 0
                ? ChainedStageReceipt.GenesisPrevHash
                : receipts[i - 1].ReceiptHashBlake2b;
            if (!string.Equals(r.PrevReceiptHashBlake2b, expectedPrev, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(ReasonBundle($"prev-hash-broken-at-ordinal={r.StageOrdinal}"));

            if (!VerifyStage(r, eExp, n))
                throw new InvalidOperationException(ReasonBundle($"stage-signature-invalid-at-ordinal={r.StageOrdinal}"));
        }

        long cumulative = receipts.Sum(x => x.Cost.AmountMicroUsd);
        var chainBytes = Encoding.UTF8.GetBytes(string.Join("|", receipts.Select(x => x.ReceiptHashBlake2b)));
        var chainHash  = Blake2bHash.Hash(chainBytes, 32);

        var draft = new FilmBundle(
            Schema:             FilmBundle.SchemaTag,
            JobId:              jobId,
            Receipts:           receipts,
            CumulativeMicroUsd: cumulative,
            ChainHashBlake2b:   Convert.ToHexString(chainHash.Digest),
            BundleHashBlake2b:  "",
            SignatureHex:       "");

        var bytes = CanonicalJson(draft, isBundle: true);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyBundle(FilmBundle b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (b.Schema != FilmBundle.SchemaTag) return false;
        if (b.Receipts.Count != ChainedStageReceipt.ChainLength) return false;
        if (string.IsNullOrEmpty(b.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex))      return false;
        if (b.CumulativeMicroUsd != b.Receipts.Sum(x => x.Cost.AmountMicroUsd)) return false;

        for (int i = 0; i < b.Receipts.Count; i++)
        {
            var r = b.Receipts[i];
            var (expectedOrdinal, expectedName) = LockedStageOrder[i];
            if (r.StageOrdinal != expectedOrdinal) return false;
            if (r.StageName != expectedName) return false;
            if (r.JobId != b.JobId) return false;

            var expectedPrev = i == 0
                ? ChainedStageReceipt.GenesisPrevHash
                : b.Receipts[i - 1].ReceiptHashBlake2b;
            if (!string.Equals(r.PrevReceiptHashBlake2b, expectedPrev, StringComparison.OrdinalIgnoreCase)) return false;

            if (!VerifyStage(r, eExp, n)) return false;
        }

        var chainBytes = Encoding.UTF8.GetBytes(string.Join("|", b.Receipts.Select(x => x.ReceiptHashBlake2b)));
        var chainHash  = Blake2bHash.Hash(chainBytes, 32);
        if (!string.Equals(Convert.ToHexString(chainHash.Digest), b.ChainHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJson(b, isBundle: true);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string ReasonStage(string detail)  => $"{NsStage}|{detail}";
    public static string ReasonBundle(string detail) => $"{NsBundle}|{detail}";

    private static void ValidateStageHeader(int ordinal, string name)
    {
        var match = LockedStageOrder.FirstOrDefault(x => x.Ordinal == ordinal);
        if (match.Name == null)
            throw new InvalidOperationException(ReasonStage($"unknown-stage-ordinal|{ordinal}"));
        if (match.Name != name)
            throw new InvalidOperationException(ReasonStage($"stage-name-mismatch|ordinal={ordinal}|expected={match.Name}|got={name}"));
    }

    private static byte[] CanonicalJson(object record, bool isBundle)
    {
        object stripped = record;
        if (record is ChainedStageReceipt r)
            stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        else if (record is FilmBundle b)
            stripped = b with { BundleHashBlake2b = "", SignatureHex = "" };
        _ = isBundle;
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, stripped.GetType());
        return ms.ToArray();
    }
}
