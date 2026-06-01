// Bharat Cinema OS · E8.R2 — Regen policy signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Regen.V1.Request;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Regen.V1.Policy;

public static class RegenPolicySigner
{
    public const string Ns = "cinema.reflect.regen.policy";

    public static RegenPolicy Assemble(string policyId, int maxAttempts, long thresholdMicro)
    {
        if (string.IsNullOrWhiteSpace(policyId)) throw new InvalidOperationException(Reason("policy-id-empty"));
        if (maxAttempts != RegenRequest.MaxAttempts) throw new InvalidOperationException(Reason("max-attempts-invalid"));
        if (thresholdMicro < 0) throw new InvalidOperationException(Reason("threshold-negative"));
        return new RegenPolicy(
            Schema: RegenPolicy.SchemaTag,
            PolicyId: policyId,
            MaxAttempts: maxAttempts,
            ThresholdMicro: thresholdMicro,
            PolicyHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(RegenPolicy p)
    {
        ArgumentNullException.ThrowIfNull(p);
        var stripped = p with { PolicyHashBlake2b = "", SignatureHex = "" };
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

    public static RegenPolicy Sign(RegenPolicy p, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return p with
        {
            PolicyHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RegenPolicy p, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (string.IsNullOrEmpty(p.PolicyHashBlake2b)) return false;
        if (string.IsNullOrEmpty(p.SignatureHex)) return false;
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PolicyHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
