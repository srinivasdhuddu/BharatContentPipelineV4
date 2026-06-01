// Bharat Cinema OS · E13.T4 — Beat extractor.
//
// Pure-static. Surfaces emergent beats wherever the FVM flux on an
// edge crosses |flux| >= threshold. Each beat carries a deterministic
// reason-trace and is signed with the charter RSA triple. Beats are
// returned in input-edge order; tie-breaking is therefore stable.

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

namespace SharedLibrary.Intelligence.Thermo.V1.Beat;

public static class BeatExtractor
{
    public const string Ns = "cinema.thermo.beat";

    public static ImmutableArray<EmergentBeat> Extract(
        PressureFieldSnapshot signedSnapshot,
        PressureFluxResult signedFlux,
        long thresholdMicro,
        string runId,
        int atStepIndex,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedSnapshot);
        ArgumentNullException.ThrowIfNull(signedFlux);
        ArgumentNullException.ThrowIfNull(runId);

        if (!PressureFieldSnapshotSigner.Verify(signedSnapshot, e, n))
            throw new InvalidOperationException(Reason("snapshot-unsigned"));
        if (!PressureFluxComputer.Verify(signedFlux, e, n))
            throw new InvalidOperationException(Reason("flux-unsigned"));
        if (!string.Equals(signedFlux.SnapshotHashBlake2b, signedSnapshot.FieldHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("snapshot-flux-mismatch"));
        if (thresholdMicro <= 0) throw new InvalidOperationException(Reason("threshold-non-positive"));
        if (string.IsNullOrEmpty(runId)) throw new InvalidOperationException(Reason("run-id-empty"));
        if (atStepIndex < 0) throw new InvalidOperationException(Reason("at-step-index-negative"));

        var rasaByNode = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var c in signedSnapshot.Cells) rasaByNode[c.NodeId] = c.RasaTag;

        var emitted = new List<EmergentBeat>();
        foreach (var f in signedFlux.Fluxes)
        {
            long mag = Math.Abs(f.FluxMicro);
            if (mag < thresholdMicro) continue;

            string source, target;
            if (f.FluxMicro >= 0) { source = f.FromNodeId; target = f.ToNodeId; }
            else { source = f.ToNodeId; target = f.FromNodeId; }

            string rasaSource = rasaByNode[source];
            string rasaTarget = rasaByNode[target];

            string reason = string.Create(CultureInfo.InvariantCulture,
                $"{Ns}|step:{atStepIndex}|src:{source}/{rasaSource}->tgt:{target}/{rasaTarget}|delta:{mag}");

            var beat = new EmergentBeat(
                Schema: EmergentBeat.SchemaTag,
                RunId: runId,
                AtStepIndex: atStepIndex,
                NodeIdSource: source,
                NodeIdTarget: target,
                PressureDeltaMicro: mag,
                RasaSource: rasaSource,
                RasaTarget: rasaTarget,
                ReasonTrace: reason,
                ReceiptHashBlake2b: "",
                SignatureHex: "");

            emitted.Add(Sign(beat, d, e, n));
        }

        return ImmutableArray.Create(emitted.ToArray());
    }

    public static byte[] CanonicalJson(EmergentBeat b)
    {
        ArgumentNullException.ThrowIfNull(b);
        var stripped = b with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static EmergentBeat Sign(EmergentBeat b, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        var bytes = CanonicalJson(b);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return b with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EmergentBeat b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (string.IsNullOrEmpty(b.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex)) return false;
        var bytes = CanonicalJson(b);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
