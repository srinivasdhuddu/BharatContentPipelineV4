// Bharat Cinema OS · Tier 2.3 · PCDU AIM-ledger signer.
//
// Mints + verifies signed AimClaimReceipt entries and bundles them
// into a signed AimLedgerBundle. Mirrors the NES (canonical JSON →
// Blake2b-256 → textbook RSA modular sign) pattern shared by every
// Cinema-OS signer.
//
// Reason-trace Ns family:
//   "rcos.pcdu.aim.claim"  (per-claim mint/verify failures)
//   "rcos.pcdu.aim.ledger" (bundle mint/verify failures)

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pcdu.V1;

public static class AimLedgerSigner
{
    public const string NsClaim  = "rcos.pcdu.aim.claim";
    public const string NsLedger = "rcos.pcdu.aim.ledger";

    private static readonly string[] AllowedStatuses =
    {
        AimClaimReceipt.StatusPending,
        AimClaimReceipt.StatusPassing,
        AimClaimReceipt.StatusFailing,
    };

    // ─── claim mint / verify ────────────────────────────────────────

    public static AimClaimReceipt MintClaim(
        int    claimId,
        string description,
        string falsifyingGate,
        string status,
        string evidenceReceiptHash,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (claimId < 1 || claimId > 12)
            throw new InvalidOperationException(ReasonClaim($"claim-id-out-of-range:{claimId}"));
        if (string.IsNullOrWhiteSpace(description))
            throw new InvalidOperationException(ReasonClaim("description-empty"));
        if (string.IsNullOrWhiteSpace(falsifyingGate))
            throw new InvalidOperationException(ReasonClaim("falsifying-gate-empty"));
        if (!AllowedStatuses.Contains(status, StringComparer.Ordinal))
            throw new InvalidOperationException(ReasonClaim($"status-invalid:{status}"));

        // pending: evidence must be empty; passing/failing: evidence required.
        if (status == AimClaimReceipt.StatusPending)
        {
            if (!string.IsNullOrEmpty(evidenceReceiptHash))
                throw new InvalidOperationException(ReasonClaim("pending-must-have-no-evidence"));
        }
        else
        {
            if (string.IsNullOrWhiteSpace(evidenceReceiptHash))
                throw new InvalidOperationException(ReasonClaim($"{status}-missing-evidence"));
        }

        var unsigned = new AimClaimReceipt(
            Schema: AimClaimReceipt.SchemaTag,
            ClaimId: claimId,
            Description: description,
            FalsifyingGate: falsifyingGate,
            Status: status,
            EvidenceReceiptHash: evidenceReceiptHash ?? "",
            ClaimHashBlake2b: "",
            SignatureHex: "");

        return SignClaim(unsigned, d, eExp, n);
    }

    public static bool VerifyClaim(AimClaimReceipt claim, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(claim);
        if (string.IsNullOrEmpty(claim.ClaimHashBlake2b)) return false;
        if (string.IsNullOrEmpty(claim.SignatureHex)) return false;
        if (!string.Equals(claim.Schema, AimClaimReceipt.SchemaTag, StringComparison.Ordinal))
            return false;

        var bytes = ClaimCanonicalJson(claim);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), claim.ClaimHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + claim.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── ledger mint / verify ───────────────────────────────────────

    public static AimLedgerBundle MintLedger(
        IReadOnlyList<AimClaimReceipt> claims,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(claims);
        if (claims.Count != AimLedgerBundle.ExpectedClaimCount)
            throw new InvalidOperationException(ReasonLedger($"claim-count-must-be-12:{claims.Count}"));

        // Order pin: ClaimId 1..12 strictly ascending (no gaps, no duplicates).
        for (var i = 0; i < claims.Count; i++)
        {
            var c = claims[i];
            if (c is null)
                throw new InvalidOperationException(ReasonLedger($"claim-{i + 1}-null"));
            if (c.ClaimId != i + 1)
                throw new InvalidOperationException(
                    ReasonLedger($"claim-order-violation:slot={i + 1}:got={c.ClaimId}"));
            if (!VerifyClaim(c, eExp, n))
                throw new InvalidOperationException(
                    ReasonLedger($"claim-{c.ClaimId}-verify-failed"));
        }

        var passing = claims.Count(c => c.Status == AimClaimReceipt.StatusPassing);
        var failing = claims.Count(c => c.Status == AimClaimReceipt.StatusFailing);
        var pending = claims.Count(c => c.Status == AimClaimReceipt.StatusPending);

        var unsigned = new AimLedgerBundle(
            Schema: AimLedgerBundle.SchemaTag,
            Claims: claims.ToArray(),  // defensive copy
            PassingCount: passing,
            FailingCount: failing,
            PendingCount: pending,
            DeployGatePass: passing >= AimLedgerBundle.DeployGateThreshold,
            MasterHashBlake2b: "",
            SignatureHex: "");

        return SignLedger(unsigned, d, eExp, n);
    }

    public static bool VerifyLedger(AimLedgerBundle ledger, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        if (string.IsNullOrEmpty(ledger.MasterHashBlake2b)) return false;
        if (string.IsNullOrEmpty(ledger.SignatureHex)) return false;
        if (!string.Equals(ledger.Schema, AimLedgerBundle.SchemaTag, StringComparison.Ordinal))
            return false;
        if (ledger.Claims is null) return false;
        if (ledger.Claims.Count != AimLedgerBundle.ExpectedClaimCount) return false;

        // Every constituent claim must itself verify.
        for (var i = 0; i < ledger.Claims.Count; i++)
        {
            var c = ledger.Claims[i];
            if (c is null) return false;
            if (c.ClaimId != i + 1) return false;
            if (!VerifyClaim(c, eExp, n)) return false;
        }

        // Recompute aggregate counts.
        var passing = ledger.Claims.Count(c => c.Status == AimClaimReceipt.StatusPassing);
        var failing = ledger.Claims.Count(c => c.Status == AimClaimReceipt.StatusFailing);
        var pending = ledger.Claims.Count(c => c.Status == AimClaimReceipt.StatusPending);
        if (ledger.PassingCount != passing) return false;
        if (ledger.FailingCount != failing) return false;
        if (ledger.PendingCount != pending) return false;
        if (ledger.DeployGatePass != (passing >= AimLedgerBundle.DeployGateThreshold)) return false;

        var bytes = LedgerCanonicalJson(ledger);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), ledger.MasterHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + ledger.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── canonical-JSON + sign helpers ─────────────────────────────

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented        = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy  = null,
        NumberHandling       = JsonNumberHandling.Strict,
    };

    private static byte[] ClaimCanonicalJson(AimClaimReceipt c)
    {
        var stripped = c with { ClaimHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static byte[] LedgerCanonicalJson(AimLedgerBundle b)
    {
        var stripped = b with { MasterHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static AimClaimReceipt SignClaim(
        AimClaimReceipt unsigned, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = ClaimCanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            ClaimHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static AimLedgerBundle SignLedger(
        AimLedgerBundle unsigned, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = LedgerCanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            MasterHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static string ReasonClaim(string detail)  => $"{NsClaim}|{detail}";
    public static string ReasonLedger(string detail) => $"{NsLedger}|{detail}";
}
