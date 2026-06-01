// Bharat Cinema OS · Tier 2.12 · FalsifiableGatesSpineSigner.
//
// Pure-static signer for the falsifying-gates spine. Ships the
// canonical 36-descriptor manifest pinned to AIM §18 (G6 16 epics +
// G7 8 engines + G8 12 PCDU claims) and refuses any deviation. Ns
// "cinema.falsifiable.spine".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.FalsifiableGates.V1;

public static class FalsifiableGatesSpineSigner
{
    public const string Ns = "cinema.falsifiable.spine";

    private static readonly IReadOnlyList<FalsifiableGateDescriptor> LockedDescriptors = Build();

    public static IReadOnlyList<FalsifiableGateDescriptor> Canonical() => LockedDescriptors;

    public static FalsifiableGatesSpine MintLocked(BigInteger d, BigInteger eExp, BigInteger n)
    {
        var descriptors = LockedDescriptors;
        var g6 = descriptors.Count(x => x.Family == FalsifiableGateDescriptor.FamilyG6);
        var g7 = descriptors.Count(x => x.Family == FalsifiableGateDescriptor.FamilyG7);
        var g8 = descriptors.Count(x => x.Family == FalsifiableGateDescriptor.FamilyG8);

        if (g6 != FalsifiableGatesSpine.LockedG6Count)
            throw new InvalidOperationException(Reason($"g6-count-drift|{g6}"));
        if (g7 != FalsifiableGatesSpine.LockedG7Count)
            throw new InvalidOperationException(Reason($"g7-count-drift|{g7}"));
        if (g8 != FalsifiableGatesSpine.LockedG8Count)
            throw new InvalidOperationException(Reason($"g8-count-drift|{g8}"));
        if (descriptors.Count != FalsifiableGatesSpine.LockedTotal)
            throw new InvalidOperationException(Reason($"total-count-drift|{descriptors.Count}"));

        var codes = descriptors.Select(d => d.Family + ":" + d.Code).ToArray();
        var distinctCount = codes.Distinct(StringComparer.Ordinal).Count();
        if (distinctCount != codes.Length)
            throw new InvalidOperationException(Reason("duplicate-descriptor-code"));

        var listBytes = Encoding.UTF8.GetBytes(string.Join("|", codes));
        var listHash  = Blake2bHash.Hash(listBytes, 32);

        var draft = new FalsifiableGatesSpine(
            Schema:                    FalsifiableGatesSpine.SchemaTag,
            Descriptors:               descriptors,
            G6Count:                   g6,
            G7Count:                   g7,
            G8Count:                   g8,
            TotalCount:                descriptors.Count,
            DescriptorListHashBlake2b: Convert.ToHexString(listHash.Digest),
            SpineHashBlake2b:          "",
            SignatureHex:              "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            SpineHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(FalsifiableGatesSpine s, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Schema != FalsifiableGatesSpine.SchemaTag) return false;
        if (s.TotalCount != FalsifiableGatesSpine.LockedTotal) return false;
        if (s.G6Count != FalsifiableGatesSpine.LockedG6Count) return false;
        if (s.G7Count != FalsifiableGatesSpine.LockedG7Count) return false;
        if (s.G8Count != FalsifiableGatesSpine.LockedG8Count) return false;
        if (s.Descriptors.Count != FalsifiableGatesSpine.LockedTotal) return false;
        if (string.IsNullOrEmpty(s.SpineHashBlake2b)) return false;
        if (string.IsNullOrEmpty(s.SignatureHex))     return false;

        var codes = s.Descriptors.Select(d => d.Family + ":" + d.Code).ToArray();
        var listBytes = Encoding.UTF8.GetBytes(string.Join("|", codes));
        var listHash  = Blake2bHash.Hash(listBytes, 32);
        if (!string.Equals(Convert.ToHexString(listHash.Digest), s.DescriptorListHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJson(s);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.SpineHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static IReadOnlyList<FalsifiableGateDescriptor> Build()
    {
        // G6 — 16 epic falsifying gates per AIM §18.
        var g6Codes = new (string code, string reasonTag)[]
        {
            ("E34", "ens-tensor-distinct-under-seed-or-beat"),
            ("E35", "cms-no-constant-collapse"),
            ("E36", "mei-env-params-distinct-under-tensor"),
            ("E37", "dca-camera-framing-distinct-under-tensor"),
            ("E38", "esp-bgm-stems-distinct-under-ens-curve"),
            ("E39", "cmr-world-state-reflects-prior-events"),
            ("E40", "ple-17-nativities-distinct-grammar"),
            ("E42", "sml-symbolic-motion-distinct-by-axis"),
            ("E43", "nes-pressure-field-monotone-under-closed-input"),
            ("E44", "rpr-viseme-12-distinct-shape-keys"),
            ("E45", "rvi-vfx-activation-distinct-by-emotion"),
            ("E46", "ets-time-dilation-correlates-ens-peak"),
            ("E47", "upc-byte-identical-performance-plan"),
            ("E49", "erse-discovery-one-signed-alternative-within-budget"),
            ("E50", "acs-cpbr-twin-scoring-differentiates-density"),
            ("E51", "crc-reflection-converges-within-3-iterations"),
        };

        // G7 — 8 Scene Invention Layer engines.
        var g7Codes = new (string code, string reasonTag)[]
        {
            ("ET",  "scene-topology-distinct-under-ens-peak"),
            ("AP",  "attention-resolution-reason-trace-present"),
            ("SVL", "symbolic-motif-grief-vs-awe-distinct"),
            ("SR",  "rhythm-byte-identical-across-machines"),
            ("DI",  "discovery-returns-one-signed-alternative"),
            ("CD",  "180-line-cross-rejected-with-ns-reason"),
            ("I7",  "interactive-worlds-state-deterministic"),
            ("I8",  "characters-act-policy-aware-reason-trace"),
        };

        // G8 — 12 PCDU claim falsifying gates.
        var g8Codes = new (string code, string reasonTag)[]
        {
            ("CLAIM-01", "pcdu-dag-determinism"),
            ("CLAIM-02", "procedural-humanoid-byte-identity"),
            ("CLAIM-03", "phoneme-driven-lipsync-12-visemes"),
            ("CLAIM-04", "foot-ik-root-motion-locked"),
            ("CLAIM-05", "procedural-worlds-deterministic"),
            ("CLAIM-06", "eevee-rtx-3070-1080p30-baseline"),
            ("CLAIM-07", "dca-emotional-framing-derived"),
            ("CLAIM-08", "engagement-policy-aware-scoring"),
            ("CLAIM-09", "bse-music-locally-rendered"),
            ("CLAIM-10", "regen-loop-bounded-three-attempts"),
            ("CLAIM-11", "ledger-signed-no-stub-fallthrough"),
            ("CLAIM-12", "truth-ladder-honest-disclosure"),
        };

        var list = new List<FalsifiableGateDescriptor>(36);
        foreach (var (code, tag) in g6Codes)
            list.Add(new FalsifiableGateDescriptor(FalsifiableGateDescriptor.FamilyG6, code, tag));
        foreach (var (code, tag) in g7Codes)
            list.Add(new FalsifiableGateDescriptor(FalsifiableGateDescriptor.FamilyG7, code, tag));
        foreach (var (code, tag) in g8Codes)
            list.Add(new FalsifiableGateDescriptor(FalsifiableGateDescriptor.FamilyG8, code, tag));
        return list;
    }

    private static byte[] CanonicalJson(FalsifiableGatesSpine s)
    {
        var stripped = s with { SpineHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }
}
