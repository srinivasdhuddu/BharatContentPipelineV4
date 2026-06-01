// Bharat Cinema OS · N2 sub-step N2.6 · RarFilmBundleSigner.
//
// Pure-static NES signer. Ns "cinema.render.film.bundle". Binds
// N tier-masters into a single signed audit record. Determinism:
// masters are sorted by RenderTierDimensions.Rank before
// canonicalisation, so the same (filmId, parentNodeId, set-of-masters)
// always produces the same bundle hash regardless of input order.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using RTDim = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierDimensions;

namespace SharedLibrary.Intelligence.Render.V1.Rarg;

public static class RarFilmBundleSigner
{
    public const string Ns = "cinema.render.film.bundle";

    public static RarFilmBundle AssembleSiblings(
        string                       filmId,
        string                       parentNodeId,
        IReadOnlyList<EncodedMaster> masters)
    {
        if (string.IsNullOrWhiteSpace(filmId))
            throw new InvalidOperationException(Reason("film-id-empty"));
        if (string.IsNullOrWhiteSpace(parentNodeId))
            throw new InvalidOperationException(Reason("parent-node-id-empty"));
        ArgumentNullException.ThrowIfNull(masters);
        if (masters.Count == 0)
            throw new InvalidOperationException(Reason("masters-empty"));

        var seenTiers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var m in masters)
        {
            if (m is null)
                throw new InvalidOperationException(Reason("master-null"));
            if (string.IsNullOrEmpty(m.MasterHashBlake2b))
                throw new InvalidOperationException(Reason("master-unsigned"));
            if (!string.Equals(m.FilmId, filmId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("master-film-id-mismatch"));
            if (!seenTiers.Add(m.Tier))
                throw new InvalidOperationException(Reason("master-duplicate-tier"));
        }

        var sorted = masters
            .OrderBy(m => RTDim.Rank(m.Tier))
            .Select(m => new BundleEntry(m.Tier, m.MasterHashBlake2b))
            .ToArray();

        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        var mastersJson = JsonSerializer.Serialize(sorted, opts);

        return new RarFilmBundle(
            Schema:            RarFilmBundle.SchemaTag,
            FilmId:            filmId,
            ParentNodeId:      parentNodeId,
            MastersJson:       mastersJson,
            BundleHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(RarFilmBundle r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static RarFilmBundle Sign(RarFilmBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RarFilmBundle r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private sealed record BundleEntry(string Tier, string MasterHashBlake2b);
}
