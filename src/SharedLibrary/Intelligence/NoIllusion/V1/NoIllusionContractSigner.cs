// Bharat Cinema OS · E33 — No-Illusion Performance Contract signer.
// Enforces Master Plan v2 §11.2: every non-slideshow output declares
// non-trivial real-performance kinds across all five axes.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.NoIllusion.V1;

public static class NoIllusionContractSigner
{
    public const string Ns = "cinema.contract.noillusion";

    private static readonly HashSet<string> ForbiddenKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "",
        "static",
        "none",
        "still",
        "talking-head",
        "stock",
        "library",
        "canned",
        "fake",
        "illusion",
    };

    public static NoIllusionContractReceipt Assemble(
        PerformanceContractTag tag,
        string characterMotionKind,
        string lipsyncKind,
        string environmentMotionKind,
        string bgmKind,
        string vfxKind)
    {
        if (tag == PerformanceContractTag.Slideshow)
        {
            return new NoIllusionContractReceipt(
                Schema: NoIllusionContractReceipt.SchemaTag,
                ContractTag: PerformanceContractTag.Slideshow,
                CharacterMotionKind: NoIllusionContractReceipt.SlideshowSentinel,
                LipsyncKind: NoIllusionContractReceipt.SlideshowSentinel,
                EnvironmentMotionKind: NoIllusionContractReceipt.SlideshowSentinel,
                BgmKind: NoIllusionContractReceipt.SlideshowSentinel,
                VfxKind: NoIllusionContractReceipt.SlideshowSentinel,
                ContractHashBlake2b: "",
                SignatureHex: "");
        }

        if (tag != PerformanceContractTag.RealPerformance)
            throw new InvalidOperationException(Reason("contract-tag-unknown"));

        Require(characterMotionKind, "character-motion-kind");
        Require(lipsyncKind, "lipsync-kind");
        Require(environmentMotionKind, "environment-motion-kind");
        Require(bgmKind, "bgm-kind");
        Require(vfxKind, "vfx-kind");

        if (!string.Equals(bgmKind, NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("bgm-kind-not-adaptive-orchestrated"));
        if (!string.Equals(vfxKind, NoIllusionContractReceipt.VfxKindRuntimeEmergent, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("vfx-kind-not-runtime-emergent"));

        return new NoIllusionContractReceipt(
            Schema: NoIllusionContractReceipt.SchemaTag,
            ContractTag: PerformanceContractTag.RealPerformance,
            CharacterMotionKind: characterMotionKind,
            LipsyncKind: lipsyncKind,
            EnvironmentMotionKind: environmentMotionKind,
            BgmKind: bgmKind,
            VfxKind: vfxKind,
            ContractHashBlake2b: "",
            SignatureHex: "");
    }

    private static void Require(string value, string axisCode)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException(Reason(axisCode + "-empty"));
        if (ForbiddenKinds.Contains(value)) throw new InvalidOperationException(Reason(axisCode + "-illusion-forbidden"));
    }

    private static byte[] CanonicalJson(NoIllusionContractReceipt r)
    {
        var stripped = r with { ContractHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static NoIllusionContractReceipt Sign(NoIllusionContractReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ContractHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(NoIllusionContractReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ContractHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ContractHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    /// <summary>
    /// Canon-gate check: a receipt is contract-pass if it verifies AND
    /// either Slideshow (exempt) or RealPerformance with non-illusion kinds
    /// and adaptive-orchestrated BGM and runtime-emergent VFX.
    /// </summary>
    public static bool IsContractPass(NoIllusionContractReceipt r, BigInteger eExp, BigInteger n)
    {
        if (!Verify(r, eExp, n)) return false;
        if (r.ContractTag == PerformanceContractTag.Slideshow) return true;
        if (r.ContractTag != PerformanceContractTag.RealPerformance) return false;
        if (ForbiddenKinds.Contains(r.CharacterMotionKind)) return false;
        if (ForbiddenKinds.Contains(r.LipsyncKind)) return false;
        if (ForbiddenKinds.Contains(r.EnvironmentMotionKind)) return false;
        if (r.BgmKind != NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated) return false;
        if (r.VfxKind != NoIllusionContractReceipt.VfxKindRuntimeEmergent) return false;
        return true;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
