// Bharat Cinema OS · E9.T2 — Twin input signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.TwinReal.V1.Input;

public static class TwinInputSigner
{
    public const string Ns = "cinema.twin.real.input";

    public static TwinInput Assemble(string inputId, long seedMicro, ImmutableArray<long> features)
    {
        if (string.IsNullOrWhiteSpace(inputId)) throw new InvalidOperationException(Reason("input-id-empty"));
        if (seedMicro <= 0) throw new InvalidOperationException(Reason("seed-non-positive"));
        if (features.IsDefault) throw new InvalidOperationException(Reason("features-default"));
        if (features.Length == 0) throw new InvalidOperationException(Reason("features-empty"));
        return new TwinInput(
            Schema: TwinInput.SchemaTag,
            InputId: inputId,
            SeedMicro: seedMicro,
            Features: features,
            InputHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TwinInput i)
    {
        ArgumentNullException.ThrowIfNull(i);
        var stripped = i with { InputHashBlake2b = "", SignatureHex = "" };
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

    public static TwinInput Sign(TwinInput i, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(i);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return i with
        {
            InputHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TwinInput i, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(i);
        if (string.IsNullOrEmpty(i.InputHashBlake2b)) return false;
        if (string.IsNullOrEmpty(i.SignatureHex)) return false;
        if (i.Features.IsDefault) return false;
        var bytes = CanonicalJson(i);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), i.InputHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + i.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
