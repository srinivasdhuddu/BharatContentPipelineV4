// Bharat Cinema OS · E13.T2 — Pressure flux computer & signer.
//
// Pure-static finite-volume flux over scene-graph edges.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Thermo.V1.Field;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Thermo.V1.Flux;

public static class PressureFluxComputer
{
    public const string Ns = "cinema.thermo.flux";

    public static PressureFluxResult Compute(
        PressureFieldSnapshot signedSnapshot,
        ImmutableArray<PressureEdge> edges,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedSnapshot);
        if (!PressureFieldSnapshotSigner.Verify(signedSnapshot, e, n))
            throw new InvalidOperationException(Reason("snapshot-unsigned"));
        if (edges.IsDefault) throw new InvalidOperationException(Reason("edges-default"));
        if (edges.Length == 0) throw new InvalidOperationException(Reason("edges-empty"));

        var pressureByNode = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var c in signedSnapshot.Cells)
            pressureByNode[c.NodeId] = c.PressureMicro;

        var seenEdges = new HashSet<string>(StringComparer.Ordinal);
        var fluxes = new EdgeFlux[edges.Length];
        for (int i = 0; i < edges.Length; i++)
        {
            var edge = edges[i];
            if (string.IsNullOrEmpty(edge.FromNodeId)) throw new InvalidOperationException(Reason("from-node-empty"));
            if (string.IsNullOrEmpty(edge.ToNodeId)) throw new InvalidOperationException(Reason("to-node-empty"));
            if (string.Equals(edge.FromNodeId, edge.ToNodeId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("edge-self-loop"));
            if (edge.ConductanceMicro <= 0) throw new InvalidOperationException(Reason("conductance-non-positive"));
            if (!pressureByNode.ContainsKey(edge.FromNodeId)) throw new InvalidOperationException(Reason("edge-references-missing-node"));
            if (!pressureByNode.ContainsKey(edge.ToNodeId)) throw new InvalidOperationException(Reason("edge-references-missing-node"));
            string key = edge.FromNodeId + "|" + edge.ToNodeId;
            if (!seenEdges.Add(key)) throw new InvalidOperationException(Reason("duplicate-edge"));

            long pf = pressureByNode[edge.FromNodeId];
            long pt = pressureByNode[edge.ToNodeId];
            long flux = edge.ConductanceMicro * (pf - pt) / 1_000_000L;
            fluxes[i] = new EdgeFlux(edge.FromNodeId, edge.ToNodeId, flux);
        }

        var result = new PressureFluxResult(
            Schema: PressureFluxResult.SchemaTag,
            SnapshotHashBlake2b: signedSnapshot.FieldHashBlake2b,
            Fluxes: ImmutableArray.Create(fluxes),
            ResultHashBlake2b: "",
            SignatureHex: "");

        return Sign(result, d, e, n);
    }

    public static byte[] CanonicalJson(PressureFluxResult r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var stripped = r with { ResultHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            JsonSerializer.Serialize(w, stripped, opts);
        }
        return ms.ToArray();
    }

    public static PressureFluxResult Sign(PressureFluxResult r, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);
        return r with { ResultHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(PressureFluxResult r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ResultHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (r.Fluxes.IsDefault) return false;

        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ResultHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
