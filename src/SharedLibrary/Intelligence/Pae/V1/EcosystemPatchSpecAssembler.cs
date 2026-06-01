// Bharat Cinema OS - Phase D6 - Geometry-Nodes ecosystem patch
// assembler + signer.
//
// Pure-static deterministic primitive that takes raw ecosystem
// parameters (kind, area, density, seed) and produces a SIGNED
// EcosystemPatchSpec receipt. ItemCount is derived deterministically
// from area*density; the receipt is then canonicalised + Blake2b-256
// hashed + RSA-signed using the charter triple, matching the
// established NES signer pattern (BseScoreMix, ArkitBlendshapeKeyframeBundle).
//
// Refusals (namespaced):
//
//   - "kind-tag-empty"            : null/whitespace kind tag
//   - "unknown-kind"              : not in {Forest, Water, Fire, Cloth}
//   - "area-width-out-of-range"   : NaN/Inf/≤0/over MaxAreaMeters
//   - "area-depth-out-of-range"   : NaN/Inf/≤0/over MaxAreaMeters
//   - "density-out-of-range"      : NaN/Inf/≤0/over MaxDensityPerSqMeter
//   - "item-count-over-max"       : derived ItemCount > MaxItemsPerPatch
//
// Reason-trace Ns = "rcos.pae.gn.ecosystem".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class EcosystemPatchSpecAssembler
{
    public const string Ns                    = "rcos.pae.gn.ecosystem";
    public const double MaxAreaMeters         = 1000.0;
    public const double MaxDensityPerSqMeter  = 10.0;
    public const int    MaxItemsPerPatch      = 1_000_000;

    // Frozen kind whitelist. Ordinal-sorted for deterministic
    // enumeration. Changing this set invalidates every fixture.
    public static readonly IReadOnlyList<string> KnownKinds = new[]
    {
        "Cloth",
        "Fire",
        "Forest",
        "Water",
    };

    public static EcosystemPatchSpec Assemble(
        string kind,
        double areaWidthMeters,
        double areaDepthMeters,
        double densityPerSqMeter,
        long   seed)
    {
        if (string.IsNullOrWhiteSpace(kind))
            throw new InvalidOperationException($"{Ns}|kind-tag-empty");
        if (!IsKnownKind(kind))
            throw new InvalidOperationException($"{Ns}|unknown-kind|{kind}");
        if (double.IsNaN(areaWidthMeters) || double.IsInfinity(areaWidthMeters)
            || areaWidthMeters <= 0.0 || areaWidthMeters > MaxAreaMeters)
            throw new InvalidOperationException($"{Ns}|area-width-out-of-range|{areaWidthMeters}");
        if (double.IsNaN(areaDepthMeters) || double.IsInfinity(areaDepthMeters)
            || areaDepthMeters <= 0.0 || areaDepthMeters > MaxAreaMeters)
            throw new InvalidOperationException($"{Ns}|area-depth-out-of-range|{areaDepthMeters}");
        if (double.IsNaN(densityPerSqMeter) || double.IsInfinity(densityPerSqMeter)
            || densityPerSqMeter <= 0.0 || densityPerSqMeter > MaxDensityPerSqMeter)
            throw new InvalidOperationException($"{Ns}|density-out-of-range|{densityPerSqMeter}");

        double rawCount = areaWidthMeters * areaDepthMeters * densityPerSqMeter;
        int itemCount = Math.Max(1, (int)Math.Round(rawCount, MidpointRounding.AwayFromZero));
        if (itemCount > MaxItemsPerPatch)
            throw new InvalidOperationException($"{Ns}|item-count-over-max|{itemCount}");

        return new EcosystemPatchSpec(
            Schema:            EcosystemPatchSpec.SchemaTag,
            Kind:              kind,
            AreaWidthMeters:   areaWidthMeters,
            AreaDepthMeters:   areaDepthMeters,
            DensityPerSqMeter: densityPerSqMeter,
            Seed:              seed,
            ItemCount:         itemCount,
            SpecHashBlake2b:   "",
            SignatureHex:      "");
    }

    public static EcosystemPatchSpec Sign(EcosystemPatchSpec spec, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(EcosystemPatchSpec spec, BigInteger eExp, BigInteger n)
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

    private static byte[] CanonicalJson(EcosystemPatchSpec spec)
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
