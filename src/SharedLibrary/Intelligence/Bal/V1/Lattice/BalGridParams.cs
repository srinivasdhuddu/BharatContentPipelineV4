// Bharat Cinema OS · N8 sub-step N8.4 · BalGridParams + signer.
//
// Integer-encoded scalars (units in field names) so canonical JSON
// is locale-free. Courant stability check at Assemble uses decimal
// arithmetic — locale-free, exact for the magnitudes in play.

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

public sealed record BalGridParams(
    string Schema,
    int    Nx,
    int    Ny,
    int    Nz,
    int    DxMicroMetre,
    int    DtMicroSec,
    int    SpeedOfSoundMilliMps,
    int    ReflectionBp,
    int    StepCount,
    string ListenerCellCsv,
    string GridHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bal.grid.v1";
}

public static class BalGridParamsSigner
{
    public const string Ns = "cinema.bal.grid";

    public static BalGridParams Assemble(
        int nx, int ny, int nz,
        int dxMicroMetre, int dtMicroSec, int speedOfSoundMilliMps,
        int reflectionBp, int stepCount, string listenerCellCsv)
    {
        if (nx < 4 || nx > 64 || ny < 4 || ny > 64 || nz < 4 || nz > 64)
            throw new InvalidOperationException(Reason("grid-dim-out-of-range"));
        if (dxMicroMetre < 10000 || dxMicroMetre > 1_000_000)
            throw new InvalidOperationException(Reason("dx-out-of-range"));
        if (dtMicroSec < 1 || dtMicroSec > 10000)
            throw new InvalidOperationException(Reason("dt-out-of-range"));
        if (speedOfSoundMilliMps < 100_000 || speedOfSoundMilliMps > 400_000)
            throw new InvalidOperationException(Reason("c-out-of-range"));
        if (reflectionBp < 0 || reflectionBp > 10000)
            throw new InvalidOperationException(Reason("reflection-out-of-range"));
        if (stepCount <= 0)
            throw new InvalidOperationException(Reason("step-count-non-positive"));
        if (string.IsNullOrWhiteSpace(listenerCellCsv))
            throw new InvalidOperationException(Reason("listener-empty"));

        // Parse + canonicalise listener cells (ordinal-sorted).
        var cells = ParseListeners(listenerCellCsv, nx, ny, nz);
        if (cells.Count == 0)
            throw new InvalidOperationException(Reason("listener-empty"));
        var canonical = string.Join(";", cells.Select(c => $"{c.X}:{c.Y}:{c.Z}"));

        // 3D FDTD Courant stability: (c·dt/dx)² ≤ 1/3.
        // Exact decimal arithmetic, locale-free.
        var c_mps  = (decimal)speedOfSoundMilliMps / 1000m;
        var dt_s   = (decimal)dtMicroSec           / 1_000_000m;
        var dx_m   = (decimal)dxMicroMetre         / 1_000_000m;
        var courant = c_mps * dt_s / dx_m;
        if (courant * courant > 1m / 3m)
            throw new InvalidOperationException(Reason("courant-unstable"));

        return new BalGridParams(
            Schema:               BalGridParams.SchemaTag,
            Nx:                   nx,
            Ny:                   ny,
            Nz:                   nz,
            DxMicroMetre:         dxMicroMetre,
            DtMicroSec:           dtMicroSec,
            SpeedOfSoundMilliMps: speedOfSoundMilliMps,
            ReflectionBp:         reflectionBp,
            StepCount:            stepCount,
            ListenerCellCsv:      canonical,
            GridHashBlake2b:      "",
            SignatureHex:         "");
    }

    public static IReadOnlyList<(int X, int Y, int Z)> TryParseListeners(string csv, int nx, int ny, int nz)
        => ParseListeners(csv, nx, ny, nz);

    private static IReadOnlyList<(int X, int Y, int Z)> ParseListeners(string csv, int nx, int ny, int nz)
    {
        var list = new List<(int X, int Y, int Z)>();
        foreach (var triple in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = triple.Split(':');
            if (parts.Length != 3) throw new InvalidOperationException(Reason("listener-malformed"));
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var z))
                throw new InvalidOperationException(Reason("listener-malformed"));
            if (x < 0 || x >= nx || y < 0 || y >= ny || z < 0 || z >= nz)
                throw new InvalidOperationException(Reason("listener-out-of-bounds"));
            list.Add((x, y, z));
        }
        list.Sort((a, b) =>
        {
            var c = a.X.CompareTo(b.X); if (c != 0) return c;
            c = a.Y.CompareTo(b.Y);     if (c != 0) return c;
            return a.Z.CompareTo(b.Z);
        });
        return list;
    }

    private static byte[] CanonicalJson(BalGridParams r)
    {
        var stripped = r with { GridHashBlake2b = "", SignatureHex = "" };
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

    public static BalGridParams Sign(BalGridParams r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            GridHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BalGridParams r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.GridHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))    return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.GridHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
