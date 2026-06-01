// Bharat Cinema OS · PCDU AIM-claim evidence-binding signer.
//
// Mints + verifies signed AimClaimEvidenceBinding entries and bundles
// them into a signed AimClaimEvidenceManifest. Mirrors AimLedgerSigner
// shape verbatim (NES pattern: canonical JSON -> Blake2b-256 ->
// textbook RSA modular sign).
//
// Reason-trace Ns family:
//   "rcos.pcdu.aim.evidence.binding"   (per-binding mint/verify)
//   "rcos.pcdu.aim.evidence.manifest"  (manifest mint/verify)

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

public static class AimClaimEvidenceBindingSigner
{
    public const string NsBinding  = "rcos.pcdu.aim.evidence.binding";
    public const string NsManifest = "rcos.pcdu.aim.evidence.manifest";

    private static readonly string[] AllowedStatuses =
    {
        AimClaimEvidenceBinding.StatusShipped,
        AimClaimEvidenceBinding.StatusSubstrateOnly,
        AimClaimEvidenceBinding.StatusStage2,
    };

    // ─── binding mint / verify ──────────────────────────────────────

    public static AimClaimEvidenceBinding MintBinding(
        int    claimId,
        string claimTitle,
        string substrateRelativePath,
        string falsifyingGateTestName,
        string status,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (claimId < 1 || claimId > 12)
            throw new InvalidOperationException(ReasonBinding($"claim-id-out-of-range:{claimId}"));
        if (string.IsNullOrWhiteSpace(claimTitle))
            throw new InvalidOperationException(ReasonBinding("claim-title-empty"));
        if (!AllowedStatuses.Contains(status, StringComparer.Ordinal))
            throw new InvalidOperationException(ReasonBinding($"status-invalid:{status}"));

        // Status semantics (honesty enforcement):
        //   shipped        -> path required, gate required.
        //   substrate-only -> path required, gate must be empty.
        //   stage-2        -> path AND gate must both be empty.
        if (status == AimClaimEvidenceBinding.StatusShipped)
        {
            if (string.IsNullOrWhiteSpace(substrateRelativePath))
                throw new InvalidOperationException(ReasonBinding("shipped-missing-substrate-path"));
            if (string.IsNullOrWhiteSpace(falsifyingGateTestName))
                throw new InvalidOperationException(ReasonBinding("shipped-missing-gate-test"));
        }
        else if (status == AimClaimEvidenceBinding.StatusSubstrateOnly)
        {
            if (string.IsNullOrWhiteSpace(substrateRelativePath))
                throw new InvalidOperationException(ReasonBinding("substrate-only-missing-substrate-path"));
            if (!string.IsNullOrEmpty(falsifyingGateTestName))
                throw new InvalidOperationException(ReasonBinding("substrate-only-must-have-no-gate-test"));
        }
        else // StatusStage2
        {
            if (!string.IsNullOrEmpty(substrateRelativePath))
                throw new InvalidOperationException(ReasonBinding("stage-2-must-have-no-substrate-path"));
            if (!string.IsNullOrEmpty(falsifyingGateTestName))
                throw new InvalidOperationException(ReasonBinding("stage-2-must-have-no-gate-test"));
        }

        var unsigned = new AimClaimEvidenceBinding(
            Schema: AimClaimEvidenceBinding.SchemaTag,
            ClaimId: claimId,
            ClaimTitle: claimTitle,
            SubstrateRelativePath: substrateRelativePath ?? "",
            FalsifyingGateTestName: falsifyingGateTestName ?? "",
            Status: status,
            BindingHashBlake2b: "",
            SignatureHex: "");

        return SignBinding(unsigned, d, eExp, n);
    }

    public static bool VerifyBinding(AimClaimEvidenceBinding binding, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (string.IsNullOrEmpty(binding.BindingHashBlake2b)) return false;
        if (string.IsNullOrEmpty(binding.SignatureHex))       return false;
        if (!string.Equals(binding.Schema, AimClaimEvidenceBinding.SchemaTag, StringComparison.Ordinal))
            return false;

        var bytes = BindingCanonicalJson(binding);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), binding.BindingHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + binding.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── manifest mint / verify ────────────────────────────────────

    public static AimClaimEvidenceManifest MintManifest(
        IReadOnlyList<AimClaimEvidenceBinding> bindings,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        if (bindings.Count != AimClaimEvidenceManifest.ExpectedBindingCount)
            throw new InvalidOperationException(ReasonManifest($"binding-count-must-be-12:{bindings.Count}"));

        // Order pin: ClaimId 1..12 strictly ascending, no gaps, no dupes.
        for (var i = 0; i < bindings.Count; i++)
        {
            var b = bindings[i];
            if (b is null)
                throw new InvalidOperationException(ReasonManifest($"binding-{i + 1}-null"));
            if (b.ClaimId != i + 1)
                throw new InvalidOperationException(
                    ReasonManifest($"binding-order-violation:slot={i + 1}:got={b.ClaimId}"));
            if (!VerifyBinding(b, eExp, n))
                throw new InvalidOperationException(
                    ReasonManifest($"binding-{b.ClaimId}-verify-failed"));
        }

        var shipped       = bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusShipped);
        var substrateOnly = bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusSubstrateOnly);
        var stage2        = bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusStage2);

        var unsigned = new AimClaimEvidenceManifest(
            Schema: AimClaimEvidenceManifest.SchemaTag,
            Bindings: bindings.ToArray(),
            SubstrateShippedCount: shipped,
            SubstratePendingCount: substrateOnly,
            Stage2DeferredCount: stage2,
            ManifestHashBlake2b: "",
            SignatureHex: "");

        return SignManifest(unsigned, d, eExp, n);
    }

    public static bool VerifyManifest(AimClaimEvidenceManifest manifest, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrEmpty(manifest.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(manifest.SignatureHex))        return false;
        if (!string.Equals(manifest.Schema, AimClaimEvidenceManifest.SchemaTag, StringComparison.Ordinal))
            return false;
        if (manifest.Bindings is null) return false;
        if (manifest.Bindings.Count != AimClaimEvidenceManifest.ExpectedBindingCount) return false;

        for (var i = 0; i < manifest.Bindings.Count; i++)
        {
            var b = manifest.Bindings[i];
            if (b is null) return false;
            if (b.ClaimId != i + 1) return false;
            if (!VerifyBinding(b, eExp, n)) return false;
        }

        var shipped       = manifest.Bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusShipped);
        var substrateOnly = manifest.Bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusSubstrateOnly);
        var stage2        = manifest.Bindings.Count(b => b.Status == AimClaimEvidenceBinding.StatusStage2);
        if (manifest.SubstrateShippedCount != shipped)       return false;
        if (manifest.SubstratePendingCount != substrateOnly) return false;
        if (manifest.Stage2DeferredCount   != stage2)        return false;

        var bytes = ManifestCanonicalJson(manifest);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), manifest.ManifestHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + manifest.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── canonical-JSON + sign helpers (mirror AimLedgerSigner) ─────

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented        = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy  = null,
        NumberHandling       = JsonNumberHandling.Strict,
    };

    private static byte[] BindingCanonicalJson(AimClaimEvidenceBinding b)
    {
        var stripped = b with { BindingHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static byte[] ManifestCanonicalJson(AimClaimEvidenceManifest m)
    {
        var stripped = m with { ManifestHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static AimClaimEvidenceBinding SignBinding(
        AimClaimEvidenceBinding unsigned, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = BindingCanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            BindingHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static AimClaimEvidenceManifest SignManifest(
        AimClaimEvidenceManifest unsigned, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = ManifestCanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static string ReasonBinding(string detail)  => $"{NsBinding}|{detail}";
    public static string ReasonManifest(string detail) => $"{NsManifest}|{detail}";
}
