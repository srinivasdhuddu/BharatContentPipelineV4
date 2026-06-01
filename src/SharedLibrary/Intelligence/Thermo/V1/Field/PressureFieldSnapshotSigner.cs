// Bharat Cinema OS · E13.T1 — Pressure field snapshot signer.
//
// Pure-static. Refuses every malformed snapshot input.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Thermo.V1.Field;

public static class PressureFieldSnapshotSigner
{
    public const string Ns = "cinema.thermo.field";

    public static PressureFieldSnapshot Assemble(
        string runId,
        int stepIndex,
        ImmutableArray<PressureCell> cells)
    {
        ArgumentNullException.ThrowIfNull(runId);
        if (string.IsNullOrEmpty(runId)) throw new InvalidOperationException(Reason("run-id-empty"));
        if (stepIndex < 0) throw new InvalidOperationException(Reason("step-index-negative"));
        if (cells.IsDefault) throw new InvalidOperationException(Reason("cells-default"));
        if (cells.Length == 0) throw new InvalidOperationException(Reason("cells-empty"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < cells.Length; i++)
        {
            var c = cells[i];
            if (string.IsNullOrEmpty(c.NodeId)) throw new InvalidOperationException(Reason("node-id-empty"));
            if (string.IsNullOrEmpty(c.RasaTag)) throw new InvalidOperationException(Reason("rasa-tag-empty"));
            if (c.CapacityMicro <= 0) throw new InvalidOperationException(Reason("capacity-non-positive"));
            if (!seen.Add(c.NodeId)) throw new InvalidOperationException(Reason("duplicate-node-id"));
        }

        return new PressureFieldSnapshot(
            Schema: PressureFieldSnapshot.SchemaTag,
            RunId: runId,
            StepIndex: stepIndex,
            Cells: cells,
            FieldHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(PressureFieldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var stripped = snapshot with { FieldHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static PressureFieldSnapshot Sign(PressureFieldSnapshot snapshot, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var bytes = CanonicalJson(snapshot);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);
        return snapshot with { FieldHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(PressureFieldSnapshot snapshot, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (string.IsNullOrEmpty(snapshot.FieldHashBlake2b)) return false;
        if (string.IsNullOrEmpty(snapshot.SignatureHex)) return false;
        if (snapshot.Cells.IsDefault) return false;

        var bytes = CanonicalJson(snapshot);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, snapshot.FieldHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + snapshot.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
