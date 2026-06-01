// Bharat Cinema OS · E13.T3 — Thermo solver step.
//
// Pure-static. Advances pressures via the previously-computed
// signed flux result. Produces the next signed snapshot and a
// signed step receipt binding (snapshotFrom → snapshotTo, dt,
// fluxResult).

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Thermo.V1.Field;
using SharedLibrary.Intelligence.Thermo.V1.Flux;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Thermo.V1.Solver;

public static class ThermoSolver
{
    public const string Ns = "cinema.thermo.solver";

    public static (PressureFieldSnapshot NextSnapshot, PressureStepReceipt Receipt) Step(
        PressureFieldSnapshot signedSnapshot,
        PressureFluxResult signedFlux,
        long dtMicro,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedSnapshot);
        ArgumentNullException.ThrowIfNull(signedFlux);

        if (!PressureFieldSnapshotSigner.Verify(signedSnapshot, e, n))
            throw new InvalidOperationException(Reason("snapshot-unsigned"));
        if (!PressureFluxComputer.Verify(signedFlux, e, n))
            throw new InvalidOperationException(Reason("flux-unsigned"));
        if (!string.Equals(signedFlux.SnapshotHashBlake2b, signedSnapshot.FieldHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("flux-snapshot-mismatch"));
        if (dtMicro <= 0) throw new InvalidOperationException(Reason("dt-non-positive"));

        var netIn = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var c in signedSnapshot.Cells) netIn[c.NodeId] = 0L;
        foreach (var f in signedFlux.Fluxes)
        {
            netIn[f.FromNodeId] -= f.FluxMicro;
            netIn[f.ToNodeId] += f.FluxMicro;
        }

        var nextCells = new PressureCell[signedSnapshot.Cells.Length];
        for (int i = 0; i < signedSnapshot.Cells.Length; i++)
        {
            var c = signedSnapshot.Cells[i];
            long deltaP = netIn[c.NodeId] * dtMicro / c.CapacityMicro;
            nextCells[i] = c with { PressureMicro = c.PressureMicro + deltaP };
        }

        var nextUnsigned = PressureFieldSnapshotSigner.Assemble(
            signedSnapshot.RunId,
            signedSnapshot.StepIndex + 1,
            ImmutableArray.Create(nextCells));
        var nextSigned = PressureFieldSnapshotSigner.Sign(nextUnsigned, d, e, n);

        var receipt = new PressureStepReceipt(
            Schema: PressureStepReceipt.SchemaTag,
            RunId: signedSnapshot.RunId,
            FromStepIndex: signedSnapshot.StepIndex,
            ToStepIndex: nextSigned.StepIndex,
            FluxResultHashBlake2b: signedFlux.ResultHashBlake2b,
            SnapshotFromHashBlake2b: signedSnapshot.FieldHashBlake2b,
            SnapshotToHashBlake2b: nextSigned.FieldHashBlake2b,
            DtMicro: dtMicro,
            ReceiptHashBlake2b: "",
            SignatureHex: "");

        return (nextSigned, Sign(receipt, d, e, n));
    }

    public static byte[] CanonicalJson(PressureStepReceipt r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static PressureStepReceipt Sign(PressureStepReceipt r, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PressureStepReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
