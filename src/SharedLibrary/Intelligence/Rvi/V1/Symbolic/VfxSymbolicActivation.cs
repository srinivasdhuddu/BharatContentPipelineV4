// Bharat Cinema OS · Tier 6.3 — VFX Symbolic Activation packet.
// Per-beat per-lane activation list. Closed-form activator: for each
// of the 3 symbols in the lane, if tensor[axis] >= entry.threshold
// emit ActivationStrength = clamp(baseStrength + (axisVal-threshold)*0.5)
// else 0 (omitted). Fail-closed on unverified lexicon / unverified tensor.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rvi.V1.Symbolic;

public sealed record VfxSymbolicActivation(
    int SymbolOrdinal,
    string SymbolTag,
    int EmotionTriggerAxisOrdinal,
    double AxisValue,
    double ActivationStrength)
{
    public const string SchemaTag = "cinema.rvi.symbolic.activation.v1";
}

public sealed record VfxSymbolicActivationPacket(
    string Schema,
    string BeatId,
    int LaneOrdinal,
    string SourceLexiconHashBlake2b,
    string SourceTensorHashBlake2b,
    int ActivationCount,
    IReadOnlyList<VfxSymbolicActivation> Activations,
    string PacketHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rvi.symbolic.packet.v1";
}

public static class VfxSymbolicActivator
{
    public const string Ns = "cinema.rvi.symbolic.activator";

    public static VfxSymbolicActivationPacket Activate(
        EnsEmotionalTensor tensor,
        NativityLane lane,
        VfxSymbolicLexicon lexicon,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(lexicon);
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(tensor.SignatureHex))
            throw new InvalidOperationException(Reason("tensor-unsigned-sig"));
        if (!VfxSymbolicLexiconSigner.Verify(lexicon, eExp, n))
            throw new InvalidOperationException(Reason("lexicon-verify-failed"));

        int laneOrd = (int)lane;
        var laneEntries = lexicon.Entries.Where(e => e.LaneOrdinal == laneOrd)
                                          .OrderBy(e => e.SymbolOrdinal)
                                          .ToList();
        if (laneEntries.Count != VfxSymbolCodeExtensions.ExpectedCount)
            throw new InvalidOperationException(Reason("lane-entry-count-mismatch:" + laneEntries.Count));

        var acts = new List<VfxSymbolicActivation>(laneEntries.Count);
        foreach (var e in laneEntries)
        {
            double v = ReadAxis(tensor, e.EmotionTriggerAxisOrdinal);
            if (v < e.ActivationThreshold) continue;
            double strength = e.BaseStrength + (v - e.ActivationThreshold) * 0.5;
            if (strength > 1.0) strength = 1.0; if (strength < 0.0) strength = 0.0;
            acts.Add(new VfxSymbolicActivation(
                SymbolOrdinal: e.SymbolOrdinal,
                SymbolTag: e.SymbolTag,
                EmotionTriggerAxisOrdinal: e.EmotionTriggerAxisOrdinal,
                AxisValue: v,
                ActivationStrength: strength));
        }

        var packet = new VfxSymbolicActivationPacket(
            Schema: VfxSymbolicActivationPacket.SchemaTag,
            BeatId: tensor.BeatId,
            LaneOrdinal: laneOrd,
            SourceLexiconHashBlake2b: lexicon.ManifestHashBlake2b,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            ActivationCount: acts.Count,
            Activations: acts,
            PacketHashBlake2b: "",
            SignatureHex: "");

        return Sign(packet, d, n);
    }

    public static bool Verify(VfxSymbolicActivationPacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (string.IsNullOrEmpty(p.PacketHashBlake2b)) return false;
        if (string.IsNullOrEmpty(p.SignatureHex)) return false;
        if (p.Schema != VfxSymbolicActivationPacket.SchemaTag) return false;
        if (p.Activations is null) return false;
        if (p.ActivationCount != p.Activations.Count) return false;
        if (p.LaneOrdinal < 1 || p.LaneOrdinal > NativityLaneExtensions.ExpectedCount) return false;
        foreach (var a in p.Activations)
        {
            if (!double.IsFinite(a.AxisValue) || a.AxisValue < 0.0 || a.AxisValue > 1.0) return false;
            if (!double.IsFinite(a.ActivationStrength) || a.ActivationStrength < 0.0 || a.ActivationStrength > 1.0) return false;
            if (a.EmotionTriggerAxisOrdinal < 1 || a.EmotionTriggerAxisOrdinal > 8) return false;
        }
        // strictly-ascending SymbolOrdinal
        for (int i = 1; i < p.Activations.Count; i++)
            if (p.Activations[i].SymbolOrdinal <= p.Activations[i - 1].SymbolOrdinal) return false;

        var bytes = Canonical(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static VfxSymbolicActivationPacket Sign(VfxSymbolicActivationPacket p, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return p with
        {
            PacketHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(VfxSymbolicActivationPacket p)
    {
        var stripped = p with { PacketHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("beatId", stripped.BeatId);
            w.WriteNumber("laneOrdinal", stripped.LaneOrdinal);
            w.WriteString("lexiconHash", stripped.SourceLexiconHashBlake2b);
            w.WriteString("tensorHash", stripped.SourceTensorHashBlake2b);
            w.WriteNumber("activationCount", stripped.ActivationCount);
            w.WriteStartArray("activations");
            foreach (var a in stripped.Activations)
            {
                w.WriteStartObject();
                w.WriteNumber("symbolOrdinal", a.SymbolOrdinal);
                w.WriteString("symbolTag", a.SymbolTag);
                w.WriteNumber("axisOrdinal", a.EmotionTriggerAxisOrdinal);
                w.WriteString("axisValue", a.AxisValue.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("strength", a.ActivationStrength.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static double ReadAxis(EnsEmotionalTensor t, int ordinal) => ordinal switch
    {
        1 => t.Tension,
        2 => t.Divinity,
        3 => t.Grief,
        4 => t.Intimacy,
        5 => t.Awe,
        6 => t.Fear,
        7 => t.Hope,
        8 => t.WarPressure,
        _ => throw new InvalidOperationException(Reason("axis-ordinal-out-of-range:" + ordinal)),
    };

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
