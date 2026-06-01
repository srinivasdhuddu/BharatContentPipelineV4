// Bharat Cinema OS · E13.T5 — Beat timeline signer.
//
// Pure-static. Chains a window of signed emergent beats into a
// merkle-pinned timeline receipt. Empty windows are allowed (a
// quiescent slice of the run still earns a signed verdict).

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Thermo.V1.Beat;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Thermo.V1.Timeline;

public static class BeatTimelineSigner
{
    public const string Ns = "cinema.thermo.timeline";

    public static BeatTimelineReceipt Assemble(
        string runId,
        int fromStepIndex,
        int toStepIndex,
        ImmutableArray<EmergentBeat> beats,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(runId);
        if (string.IsNullOrEmpty(runId)) throw new InvalidOperationException(Reason("run-id-empty"));
        if (fromStepIndex < 0) throw new InvalidOperationException(Reason("from-step-negative"));
        if (toStepIndex < fromStepIndex) throw new InvalidOperationException(Reason("step-from-greater-than-to"));
        if (beats.IsDefault) throw new InvalidOperationException(Reason("beats-default"));

        for (int i = 0; i < beats.Length; i++)
        {
            var b = beats[i];
            if (!BeatExtractor.Verify(b, e, n)) throw new InvalidOperationException(Reason("beat-unsigned"));
            if (!string.Equals(b.RunId, runId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("beat-runid-mismatch"));
            if (b.AtStepIndex < fromStepIndex || b.AtStepIndex > toStepIndex)
                throw new InvalidOperationException(Reason("beat-step-out-of-range"));
        }

        string merkleHex = ComputeMerkleHex(beats);

        return new BeatTimelineReceipt(
            Schema: BeatTimelineReceipt.SchemaTag,
            RunId: runId,
            FromStepIndex: fromStepIndex,
            ToStepIndex: toStepIndex,
            BeatsMerkleHashBlake2b: merkleHex,
            BeatCount: beats.Length,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static string ComputeMerkleHex(ImmutableArray<EmergentBeat> beats)
    {
        var sb = new StringBuilder();
        sb.Append("thermo-beats:");
        sb.Append(beats.Length.ToString(CultureInfo.InvariantCulture));
        sb.Append('|');
        for (int i = 0; i < beats.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(beats[i].ReceiptHashBlake2b);
        }
        var raw = Encoding.UTF8.GetBytes(sb.ToString());
        return Convert.ToHexString(Blake2bHash.Hash(raw, 32).Digest);
    }

    public static byte[] CanonicalJson(BeatTimelineReceipt r)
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

    public static BeatTimelineReceipt Sign(BeatTimelineReceipt r, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(BeatTimelineReceipt r, BigInteger eExp, BigInteger n)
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
