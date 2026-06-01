// Bharat Cinema OS · Tier 2.18 · AssetFactorySigner.
//
// Pure-static. Emission id = Blake2b-256(disciplineOrdinal || seed ||
// promptHash || modelVersionHash) ⇒ machine-A and machine-B emit
// byte-identical id for identical inputs. Manifest mint enforces all 4
// disciplines exactly once, ordinal-sorted, and per-receipt sig verify.
//
// Ns "cinema.asset.factory".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.AssetFactory.V1;

public static class AssetFactorySigner
{
    public const string Ns = "cinema.asset.factory";

    public static readonly IReadOnlyList<AssetDiscipline> LockedDisciplineOrder = new[]
    {
        AssetDiscipline.D1Character,
        AssetDiscipline.D2Environment,
        AssetDiscipline.D3Motion,
        AssetDiscipline.D4Audio,
    };

    public static string ComputeEmissionId(
        AssetDiscipline discipline,
        long seed,
        string promptCanonicalHashBlake2b,
        string modelVersionHashBlake2b)
    {
        if (string.IsNullOrEmpty(promptCanonicalHashBlake2b))
            throw new InvalidOperationException(Reason("prompt-hash-empty"));
        if (string.IsNullOrEmpty(modelVersionHashBlake2b))
            throw new InvalidOperationException(Reason("model-hash-empty"));
        var key = $"{(int)discipline}|{seed.ToString(CultureInfo.InvariantCulture)}|{promptCanonicalHashBlake2b}|{modelVersionHashBlake2b}";
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static AssetEmitterReceipt MintEmission(
        AssetDiscipline discipline,
        long seed,
        string promptCanonicalHashBlake2b,
        string modelVersionHashBlake2b,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var ordinal = (int)discipline;
        if (ordinal < 1 || ordinal > 4)
            throw new InvalidOperationException(Reason($"discipline-ordinal-out-of-range|{ordinal}"));
        if (seed < 0)
            throw new InvalidOperationException(Reason("seed-negative"));

        var emissionId = ComputeEmissionId(discipline, seed, promptCanonicalHashBlake2b, modelVersionHashBlake2b);

        var draft = new AssetEmitterReceipt(
            Schema:                     AssetEmitterReceipt.SchemaTag,
            Discipline:                 discipline,
            DisciplineOrdinal:          ordinal,
            DisciplineName:             discipline.ToString(),
            Seed:                       seed,
            PromptCanonicalHashBlake2b: promptCanonicalHashBlake2b,
            ModelVersionHashBlake2b:    modelVersionHashBlake2b,
            EmissionIdBlake2b:          emissionId,
            ReceiptHashBlake2b:         "",
            SignatureHex:               "");

        var bytes = CanonicalJsonReceipt(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static AssetFactoryManifest MintManifest(
        string manifestId,
        IReadOnlyList<AssetEmitterReceipt> emissions,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(manifestId))
            throw new InvalidOperationException(Reason("manifest-id-empty"));
        ArgumentNullException.ThrowIfNull(emissions);
        if (emissions.Count != AssetFactoryManifest.LockedDisciplineCount)
            throw new InvalidOperationException(Reason($"emission-count-drift|{emissions.Count}"));

        for (var i = 0; i < emissions.Count; i++)
        {
            var r = emissions[i] ?? throw new InvalidOperationException(Reason($"emission-null|pos-{i}"));
            if (r.Discipline != LockedDisciplineOrder[i])
                throw new InvalidOperationException(Reason($"discipline-order-drift|pos-{i}|expected-{LockedDisciplineOrder[i]}|got-{r.Discipline}"));
            if (r.DisciplineOrdinal != (int)LockedDisciplineOrder[i])
                throw new InvalidOperationException(Reason($"discipline-ordinal-mismatch|pos-{i}"));
            if (!VerifyEmission(r, eExp, n))
                throw new InvalidOperationException(Reason($"emission-sig-invalid|pos-{i}"));
        }

        var listKey  = string.Join("|", emissions.Select(e => $"{e.DisciplineOrdinal}:{e.EmissionIdBlake2b}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);

        var draft = new AssetFactoryManifest(
            Schema:                  AssetFactoryManifest.SchemaTag,
            ManifestId:              manifestId,
            Emissions:               emissions,
            EmissionCount:           emissions.Count,
            EmissionListHashBlake2b: Convert.ToHexString(listHash.Digest),
            ManifestHashBlake2b:     "",
            SignatureHex:            "");

        var bytes = CanonicalJsonManifest(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyEmission(AssetEmitterReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.Schema != AssetEmitterReceipt.SchemaTag) return false;
        if (r.DisciplineOrdinal != (int)r.Discipline) return false;
        if (!string.Equals(r.DisciplineName, r.Discipline.ToString(), StringComparison.Ordinal)) return false;
        if (r.Seed < 0) return false;
        var expectedEmissionId = SafeComputeEmissionId(r);
        if (expectedEmissionId is null) return false;
        if (!string.Equals(expectedEmissionId, r.EmissionIdBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        var bytes = CanonicalJsonReceipt(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static bool VerifyManifest(AssetFactoryManifest m, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (m.Schema != AssetFactoryManifest.SchemaTag) return false;
        if (m.EmissionCount != AssetFactoryManifest.LockedDisciplineCount) return false;
        if (m.Emissions.Count != m.EmissionCount) return false;
        if (string.IsNullOrEmpty(m.ManifestId)) return false;
        if (string.IsNullOrEmpty(m.EmissionListHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex)) return false;

        for (var i = 0; i < m.Emissions.Count; i++)
        {
            if (m.Emissions[i].Discipline != LockedDisciplineOrder[i]) return false;
            if (!VerifyEmission(m.Emissions[i], eExp, n)) return false;
        }

        var listKey  = string.Join("|", m.Emissions.Select(e => $"{e.DisciplineOrdinal}:{e.EmissionIdBlake2b}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);
        if (!string.Equals(Convert.ToHexString(listHash.Digest), m.EmissionListHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJsonManifest(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static string? SafeComputeEmissionId(AssetEmitterReceipt r)
    {
        if (string.IsNullOrEmpty(r.PromptCanonicalHashBlake2b)) return null;
        if (string.IsNullOrEmpty(r.ModelVersionHashBlake2b))    return null;
        return ComputeEmissionId(r.Discipline, r.Seed, r.PromptCanonicalHashBlake2b, r.ModelVersionHashBlake2b);
    }

    private static byte[] CanonicalJsonReceipt(AssetEmitterReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }

    private static byte[] CanonicalJsonManifest(AssetFactoryManifest m)
    {
        var stripped = m with { ManifestHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }
}
