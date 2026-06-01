// Bharat Cinema OS · Roadmap trigger-phrase signer.
//
// Mints + verifies signed RoadmapTriggerBinding rows and bundles
// them into a signed RoadmapTriggerManifest. NES pattern mirrors
// AimClaimEvidenceBindingSigner verbatim:
//
//   canonical JSON -> Blake2b-256 -> textbook RSA modular sign.
//
// Reason-trace Ns family:
//   "rcos.roadmap.trigger.binding"   (per-binding mint/verify)
//   "rcos.roadmap.trigger.manifest"  (manifest mint/verify)

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Roadmap.V1;

public static class RoadmapTriggerSigner
{
    public const string NsBinding  = "rcos.roadmap.trigger.binding";
    public const string NsManifest = "rcos.roadmap.trigger.manifest";

    // ─── binding mint / verify ──────────────────────────────────────

    public static RoadmapTriggerBinding MintBinding(
        string roadmapCode,
        string phaseLabel,
        string triggerPhrase,
        bool   specified,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(roadmapCode))
            throw new InvalidOperationException(ReasonBinding("roadmap-code-empty"));
        if (string.IsNullOrWhiteSpace(phaseLabel))
            throw new InvalidOperationException(ReasonBinding("phase-label-empty"));
        if (string.IsNullOrWhiteSpace(triggerPhrase))
            throw new InvalidOperationException(ReasonBinding("trigger-phrase-empty"));

        // Honesty contract:
        //   specified=true  -> trigger phrase is the locked exact phrase
        //                      brother supplied; MUST NOT equal PENDING.
        //   specified=false -> trigger phrase MUST equal PENDING sentinel.
        if (specified && triggerPhrase == RoadmapTriggerBinding.PendingSentinel)
            throw new InvalidOperationException(ReasonBinding("specified-true-with-pending-trigger"));
        if (!specified && triggerPhrase != RoadmapTriggerBinding.PendingSentinel)
            throw new InvalidOperationException(ReasonBinding("specified-false-must-use-pending-sentinel"));

        var unsigned = new RoadmapTriggerBinding(
            Schema: RoadmapTriggerBinding.SchemaTag,
            RoadmapCode: roadmapCode,
            PhaseLabel: phaseLabel,
            TriggerPhrase: triggerPhrase,
            Specified: specified,
            BindingHashBlake2b: "",
            SignatureHex: "");

        return SignBinding(unsigned, d, eExp, n);
    }

    public static bool VerifyBinding(RoadmapTriggerBinding b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (string.IsNullOrEmpty(b.BindingHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex))       return false;
        if (!string.Equals(b.Schema, RoadmapTriggerBinding.SchemaTag, StringComparison.Ordinal))
            return false;

        var bytes = BindingCanonicalJson(b);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BindingHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── manifest mint / verify ────────────────────────────────────

    public static RoadmapTriggerManifest MintManifest(
        IReadOnlyList<RoadmapTriggerBinding> bindings,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        if (bindings.Count != RoadmapTriggerManifest.ExpectedBindingCount)
            throw new InvalidOperationException(
                ReasonManifest($"binding-count-must-be-{RoadmapTriggerManifest.ExpectedBindingCount}:{bindings.Count}"));

        // RoadmapCode uniqueness: no two bindings may share the same code.
        var codes = bindings.Select(b => b.RoadmapCode).ToList();
        if (codes.Distinct(StringComparer.Ordinal).Count() != codes.Count)
            throw new InvalidOperationException(ReasonManifest("duplicate-roadmap-code"));

        // Verify every binding signature before sealing the manifest.
        for (var i = 0; i < bindings.Count; i++)
        {
            var b = bindings[i];
            if (b is null)
                throw new InvalidOperationException(ReasonManifest($"binding-{i + 1}-null"));
            if (!VerifyBinding(b, eExp, n))
                throw new InvalidOperationException(
                    ReasonManifest($"binding-{i + 1}-verify-failed"));
        }

        var unsigned = new RoadmapTriggerManifest(
            Schema: RoadmapTriggerManifest.SchemaTag,
            Bindings: bindings.ToArray(),
            BindingCount: bindings.Count,
            ManifestHashBlake2b: "",
            SignatureHex: "");

        return SignManifest(unsigned, d, eExp, n);
    }

    public static bool VerifyManifest(RoadmapTriggerManifest m, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (string.IsNullOrEmpty(m.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex))        return false;
        if (!string.Equals(m.Schema, RoadmapTriggerManifest.SchemaTag, StringComparison.Ordinal))
            return false;
        if (m.Bindings is null) return false;
        if (m.Bindings.Count != RoadmapTriggerManifest.ExpectedBindingCount) return false;
        if (m.BindingCount   != m.Bindings.Count) return false;

        for (var i = 0; i < m.Bindings.Count; i++)
        {
            var b = m.Bindings[i];
            if (b is null) return false;
            if (!VerifyBinding(b, eExp, n)) return false;
        }

        var codes = m.Bindings.Select(b => b.RoadmapCode).ToList();
        if (codes.Distinct(StringComparer.Ordinal).Count() != codes.Count) return false;

        var bytes = ManifestCanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex,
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

    private static byte[] BindingCanonicalJson(RoadmapTriggerBinding b)
    {
        var stripped = b with { BindingHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static byte[] ManifestCanonicalJson(RoadmapTriggerManifest m)
    {
        var stripped = m with { ManifestHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static RoadmapTriggerBinding SignBinding(
        RoadmapTriggerBinding unsigned, BigInteger d, BigInteger eExp, BigInteger n)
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

    private static RoadmapTriggerManifest SignManifest(
        RoadmapTriggerManifest unsigned, BigInteger d, BigInteger eExp, BigInteger n)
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
