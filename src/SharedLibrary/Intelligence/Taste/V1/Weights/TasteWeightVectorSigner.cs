// Bharat Cinema OS · E15.T1 — Taste weight vector signer.
//
// Weights vector is the versioned reward-model parameter set.
// Identity-locked by version-tag + content-hash so the inference
// cache can key by hash (CIL #2). Pure-static, sealed records,
// charter-signed.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Taste.V1.Weights;

public static class TasteWeightVectorSigner
{
    public const string Ns = "cinema.taste.weights";

    public static TasteWeightVector Assemble(
        string weightsVersion,
        ImmutableArray<TasteAxisWeight> weights)
    {
        ArgumentNullException.ThrowIfNull(weightsVersion);
        if (string.IsNullOrEmpty(weightsVersion))
            throw new InvalidOperationException(Reason("weights-version-empty"));
        if (weights.IsDefault) throw new InvalidOperationException(Reason("weights-default"));
        if (weights.Length == 0) throw new InvalidOperationException(Reason("weights-empty"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var w in weights)
        {
            if (string.IsNullOrEmpty(w.AxisTag))
                throw new InvalidOperationException(Reason("axis-tag-empty"));
            if (!seen.Add(w.AxisTag))
                throw new InvalidOperationException(Reason("duplicate-axis"));
        }

        return new TasteWeightVector(
            Schema: TasteWeightVector.SchemaTag,
            WeightsVersion: weightsVersion,
            Weights: weights,
            WeightsHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TasteWeightVector v)
    {
        ArgumentNullException.ThrowIfNull(v);
        var stripped = v with { WeightsHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static TasteWeightVector Sign(TasteWeightVector v, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(v);
        var bytes = CanonicalJson(v);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return v with
        {
            WeightsHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TasteWeightVector v, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(v);
        if (string.IsNullOrEmpty(v.WeightsHashBlake2b)) return false;
        if (string.IsNullOrEmpty(v.SignatureHex)) return false;
        if (v.Weights.IsDefault) return false;
        var bytes = CanonicalJson(v);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), v.WeightsHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + v.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
