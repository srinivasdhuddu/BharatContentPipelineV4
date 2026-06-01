// Bharat Cinema OS · N8 sub-step N8.2 · BalGeometrySigner.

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

public static class BalGeometrySigner
{
    public const string Ns = "cinema.bal.geometry";

    public static BalGeometry Assemble(int nx, int ny, int nz, string occupancyCsv)
    {
        if (nx < 4 || nx > 64) throw new InvalidOperationException(Reason("grid-dim-out-of-range"));
        if (ny < 4 || ny > 64) throw new InvalidOperationException(Reason("grid-dim-out-of-range"));
        if (nz < 4 || nz > 64) throw new InvalidOperationException(Reason("grid-dim-out-of-range"));
        if (occupancyCsv is null) throw new InvalidOperationException(Reason("occupancy-malformed"));

        // Validate + canonicalise (sorted ordinal ascending).
        var cells = ParseOccupancy(occupancyCsv, nx, ny, nz);
        var canonical = string.Join(";", cells.Select(c => $"{c.X},{c.Y},{c.Z}"));

        return new BalGeometry(
            Schema:              BalGeometry.SchemaTag,
            Nx:                  nx,
            Ny:                  ny,
            Nz:                  nz,
            OccupancyCsv:        canonical,
            GeometryHashBlake2b: "",
            SignatureHex:        "");
    }

    public static IReadOnlyList<(int X, int Y, int Z)> TryParseCells(string csv, int nx, int ny, int nz)
        => ParseOccupancy(csv, nx, ny, nz);

    private static IReadOnlyList<(int X, int Y, int Z)> ParseOccupancy(string csv, int nx, int ny, int nz)
    {
        var list = new List<(int X, int Y, int Z)>();
        if (string.IsNullOrEmpty(csv)) return list;
        foreach (var triple in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = triple.Split(',');
            if (parts.Length != 3) throw new InvalidOperationException(Reason("occupancy-malformed"));
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var z))
                throw new InvalidOperationException(Reason("occupancy-malformed"));
            if (x < 0 || x >= nx || y < 0 || y >= ny || z < 0 || z >= nz)
                throw new InvalidOperationException(Reason("cell-out-of-bounds"));
            list.Add((x, y, z));
        }
        list.Sort((a, b) =>
        {
            var c = a.X.CompareTo(b.X);  if (c != 0) return c;
            c = a.Y.CompareTo(b.Y);      if (c != 0) return c;
            return a.Z.CompareTo(b.Z);
        });
        return list;
    }

    private static byte[] CanonicalJson(BalGeometry r)
    {
        var stripped = r with { GeometryHashBlake2b = "", SignatureHex = "" };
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

    public static BalGeometry Sign(BalGeometry r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            GeometryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BalGeometry r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.GeometryHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))        return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.GeometryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
