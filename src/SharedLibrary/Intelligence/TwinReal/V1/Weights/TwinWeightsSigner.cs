// Bharat Cinema OS · E9.T1 — Twin weights signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.TwinReal.V1.Weights;

public static class TwinWeightsSigner
{
    public const string Ns = "cinema.twin.real.weights";

    public static TwinWeights Assemble(string weightsId, long versionMicro, ImmutableArray<long> weights)
    {
        if (string.IsNullOrWhiteSpace(weightsId)) throw new InvalidOperationException(Reason("weights-id-empty"));
        if (versionMicro <= 0) throw new InvalidOperationException(Reason("version-non-positive"));
        if (weights.IsDefault) throw new InvalidOperationException(Reason("weights-default"));
        if (weights.Length == 0) throw new InvalidOperationException(Reason("weights-empty"));
        return new TwinWeights(
            Schema: TwinWeights.SchemaTag,
            WeightsId: weightsId,
            VersionMicro: versionMicro,
            Weights: weights,
            WeightsHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TwinWeights w)
    {
        ArgumentNullException.ThrowIfNull(w);
        var stripped = w with { WeightsHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var jw = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(jw, stripped, opts);
        return ms.ToArray();
    }

    public static TwinWeights Sign(TwinWeights w, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(w);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return w with
        {
            WeightsHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TwinWeights w, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(w);
        if (string.IsNullOrEmpty(w.WeightsHashBlake2b)) return false;
        if (string.IsNullOrEmpty(w.SignatureHex)) return false;
        if (w.Weights.IsDefault) return false;
        var bytes = CanonicalJson(w);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), w.WeightsHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + w.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
