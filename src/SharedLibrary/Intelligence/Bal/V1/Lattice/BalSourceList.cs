// Bharat Cinema OS · N8 sub-step N8.3 · BalSourceList + signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bal.V1.Lattice;

public sealed record BalSourceList(
    string Schema,
    int    Nx,
    int    Ny,
    int    Nz,
    string SourcesCsv,
    string SourcesHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bal.sources.v1";
}

public readonly record struct BalSource(int X, int Y, int Z, int GainBp);

public static class BalSourceListSigner
{
    public const string Ns = "cinema.bal.sources";

    public static BalSourceList Assemble(int nx, int ny, int nz, string sourcesCsv)
    {
        if (string.IsNullOrWhiteSpace(sourcesCsv))
            throw new InvalidOperationException(Reason("sources-empty"));
        var parsed = ParseSources(sourcesCsv, nx, ny, nz);
        if (parsed.Count == 0)
            throw new InvalidOperationException(Reason("sources-empty"));
        var canonical = string.Join(";", parsed.Select(s => $"{s.X}:{s.Y}:{s.Z}:{s.GainBp}"));
        return new BalSourceList(
            Schema:             BalSourceList.SchemaTag,
            Nx:                 nx,
            Ny:                 ny,
            Nz:                 nz,
            SourcesCsv:         canonical,
            SourcesHashBlake2b: "",
            SignatureHex:       "");
    }

    public static IReadOnlyList<BalSource> TryParseSources(string csv, int nx, int ny, int nz)
        => ParseSources(csv, nx, ny, nz);

    private static IReadOnlyList<BalSource> ParseSources(string csv, int nx, int ny, int nz)
    {
        var list = new List<BalSource>();
        foreach (var item in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split(':');
            if (parts.Length != 4) throw new InvalidOperationException(Reason("sources-malformed"));
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var z) ||
                !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var g))
                throw new InvalidOperationException(Reason("sources-malformed"));
            if (g < 0 || g > 10000) throw new InvalidOperationException(Reason("gain-out-of-range"));
            if (x < 0 || x >= nx || y < 0 || y >= ny || z < 0 || z >= nz)
                throw new InvalidOperationException(Reason("source-out-of-bounds"));
            list.Add(new BalSource(x, y, z, g));
        }
        list.Sort((a, b) =>
        {
            var c = a.X.CompareTo(b.X); if (c != 0) return c;
            c = a.Y.CompareTo(b.Y);     if (c != 0) return c;
            c = a.Z.CompareTo(b.Z);     if (c != 0) return c;
            return a.GainBp.CompareTo(b.GainBp);
        });
        return list;
    }

    private static byte[] CanonicalJson(BalSourceList r)
    {
        var stripped = r with { SourcesHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false, PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static BalSourceList Sign(BalSourceList r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            SourcesHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BalSourceList r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.SourcesHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.SourcesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
