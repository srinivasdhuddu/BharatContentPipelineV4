// Bharat Cinema OS - Phase D7 - Procedural shader VFX patch
// assembler + signer.
//
// Pure-static deterministic primitive that takes raw shader-VFX
// parameters (kind, intensity, hue, seed) and produces a SIGNED
// ShaderVfxPatchSpec receipt. The receipt is canonicalised +
// Blake2b-256 hashed + RSA-signed using the charter triple, matching
// the established NES signer pattern (BseScoreMix,
// ArkitBlendshapeKeyframeBundle, EcosystemPatchSpec).
//
// Refusals (namespaced):
//
//   - "kind-tag-empty"            : null/whitespace kind tag
//   - "unknown-kind"              : not in {Aura, Caustics, Glow, Smoke}
//   - "intensity-out-of-range"    : NaN/Inf/≤0/over MaxIntensityScalar
//   - "hue-out-of-range"          : NaN/Inf/<0/≥360
//
// Reason-trace Ns = "rcos.pae.shader.vfx".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class ShaderVfxPatchSpecAssembler
{
    public const string Ns                   = "rcos.pae.shader.vfx";
    public const double MaxIntensityScalar   = 10.0;

    // Frozen kind whitelist. Ordinal-sorted for deterministic
    // enumeration. Changing this set invalidates every fixture.
    public static readonly IReadOnlyList<string> KnownKinds = new[]
    {
        "Aura",
        "Caustics",
        "Glow",
        "Smoke",
    };

    public static ShaderVfxPatchSpec Assemble(
        string kind,
        double intensityScalar,
        double hueDegrees,
        long   seed)
    {
        if (string.IsNullOrWhiteSpace(kind))
            throw new InvalidOperationException($"{Ns}|kind-tag-empty");
        if (!IsKnownKind(kind))
            throw new InvalidOperationException($"{Ns}|unknown-kind|{kind}");
        if (double.IsNaN(intensityScalar) || double.IsInfinity(intensityScalar)
            || intensityScalar <= 0.0 || intensityScalar > MaxIntensityScalar)
            throw new InvalidOperationException($"{Ns}|intensity-out-of-range|{intensityScalar}");
        if (double.IsNaN(hueDegrees) || double.IsInfinity(hueDegrees)
            || hueDegrees < 0.0 || hueDegrees >= 360.0)
            throw new InvalidOperationException($"{Ns}|hue-out-of-range|{hueDegrees}");

        return new ShaderVfxPatchSpec(
            Schema:          ShaderVfxPatchSpec.SchemaTag,
            Kind:            kind,
            IntensityScalar: intensityScalar,
            HueDegrees:      hueDegrees,
            Seed:            seed,
            SpecHashBlake2b: "",
            SignatureHex:    "");
    }

    public static ShaderVfxPatchSpec Sign(ShaderVfxPatchSpec spec, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var bytes = CanonicalJson(spec);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return spec with
        {
            SpecHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ShaderVfxPatchSpec spec, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (string.IsNullOrEmpty(spec.SpecHashBlake2b)) return false;
        if (string.IsNullOrEmpty(spec.SignatureHex))    return false;
        var bytes = CanonicalJson(spec);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), spec.SpecHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + spec.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static bool IsKnownKind(string kind)
    {
        if (string.IsNullOrEmpty(kind)) return false;
        for (int i = 0; i < KnownKinds.Count; i++)
            if (string.Equals(KnownKinds[i], kind, StringComparison.Ordinal))
                return true;
        return false;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static byte[] CanonicalJson(ShaderVfxPatchSpec spec)
    {
        var stripped = spec with { SpecHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }
}
