// Bharat Cinema OS · E8.R3 — Regen chain signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Regen.V1.Request;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Regen.V1.Chain;

public static class RegenChainSigner
{
    public const string Ns = "cinema.reflect.regen.chain";

    public static RegenChain Assemble(ImmutableArray<RegenRequest> requests, BigInteger eExp, BigInteger n)
    {
        if (requests.IsDefault) throw new InvalidOperationException(Reason("requests-default"));
        if (requests.Length == 0) throw new InvalidOperationException(Reason("requests-empty"));
        var axis = requests[0].Axis;
        for (var i = 0; i < requests.Length; i++)
        {
            var r = requests[i];
            if (!RegenRequestSigner.Verify(r, eExp, n))
                throw new InvalidOperationException(Reason("request-unsigned"));
            if (!string.Equals(r.Axis, axis, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("axis-mismatch"));
            if (r.AttemptCount != i + 1)
                throw new InvalidOperationException(Reason("attempt-not-monotonic"));
            if (i > 0)
            {
                var prev = requests[i - 1];
                if (!string.Equals(r.PreviousReceiptHashBlake2b, prev.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Reason("chain-broken"));
            }
        }
        return new RegenChain(
            Schema: RegenChain.SchemaTag,
            Axis: axis,
            Requests: requests,
            ChainHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(RegenChain c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var stripped = c with { ChainHashBlake2b = "", SignatureHex = "" };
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

    public static RegenChain Sign(RegenChain c, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            ChainHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RegenChain c, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (string.IsNullOrEmpty(c.ChainHashBlake2b)) return false;
        if (string.IsNullOrEmpty(c.SignatureHex)) return false;
        if (c.Requests.IsDefault) return false;
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.ChainHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
