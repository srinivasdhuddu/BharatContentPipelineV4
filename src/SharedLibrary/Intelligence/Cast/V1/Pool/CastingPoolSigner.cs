// Bharat Cinema OS · E19.K3 — Casting pool signer.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cast.V1.Candidate;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cast.V1.Pool;

public static class CastingPoolSigner
{
    public const string Ns = "cinema.cast.pool";

    public static CastingPool Assemble(ImmutableArray<CastingCandidate> candidates, BigInteger eExp, BigInteger n)
    {
        if (candidates.IsDefault) throw new InvalidOperationException(Reason("candidates-default"));
        if (candidates.Length == 0) throw new InvalidOperationException(Reason("candidates-empty"));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in candidates)
        {
            if (!CastingCandidateSigner.Verify(c, eExp, n))
                throw new InvalidOperationException(Reason("candidate-unsigned"));
            if (!ids.Add(c.CandidateId))
                throw new InvalidOperationException(Reason("candidate-id-duplicate"));
        }
        var sorted = candidates.OrderBy(c => c.CandidateId, StringComparer.Ordinal).ToImmutableArray();
        return new CastingPool(
            Schema: CastingPool.SchemaTag,
            Candidates: sorted,
            PoolHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(CastingPool p)
    {
        ArgumentNullException.ThrowIfNull(p);
        var stripped = p with { PoolHashBlake2b = "", SignatureHex = "" };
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

    public static CastingPool Sign(CastingPool p, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return p with
        {
            PoolHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CastingPool p, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (string.IsNullOrEmpty(p.PoolHashBlake2b)) return false;
        if (string.IsNullOrEmpty(p.SignatureHex)) return false;
        if (p.Candidates.IsDefault) return false;
        var bytes = CanonicalJson(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PoolHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
