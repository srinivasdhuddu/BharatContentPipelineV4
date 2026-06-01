// Bharat Cinema OS · Tier 2.11 · TwinAbCounterfactualSigner.
//
// Pure-static A/B counterfactual evaluator for the compile-time
// AudienceTwin (BE-14). Inverts one FieldAxis channel per cell
// (newVal = 1 - oldVal, clamped) and re-projects, asserting the
// counterfactual diverges from the actual by at least
// MinDivergenceL1. Vow-4: zero-divergence = refusal (the operator
// learns nothing → counterfactual didn't move the needle).
//
// Reason-trace Ns = "cinema.reflect.twin.ab".

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using CinemaOS.Field;
using CinemaOS.Reflect;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.AudienceTwinAb.V1;

public static class TwinAbCounterfactualSigner
{
    public const string Ns = "cinema.reflect.twin.ab";

    public static readonly FieldAxis[] AllowedAxes = new[]
    {
        FieldAxis.Hope, FieldAxis.Fear, FieldAxis.Tension, FieldAxis.Calm,
    };

    public static TwinAbReceipt Mint(
        EmotionalField field,
        FieldAxis      invertedAxis,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (Array.IndexOf(AllowedAxes, invertedAxis) < 0)
            throw new InvalidOperationException(Reason($"axis-not-allowed|{invertedAxis}"));
        if (field.Cells.Length == 0)
            throw new InvalidOperationException(Reason("empty-field-cannot-counterfactual"));

        var actual = AudienceTwin.Project(field);
        var counterField = InvertChannel(field, invertedAxis);
        var counter = AudienceTwin.Project(counterField);

        var dV = Math.Abs(actual.Valence            - counter.Valence);
        var dA = Math.Abs(actual.Arousal            - counter.Arousal);
        var dR = Math.Abs(actual.PredictedResonance - counter.PredictedResonance);
        var div = dV + dA + dR;
        if (div < TwinAbReceipt.MinDivergenceL1)
            throw new InvalidOperationException(Reason($"divergence-below-minimum|{div:F6}"));

        var fieldHash = Convert.ToHexString(
            Blake2bHash.Hash(FieldCanonicalBytes(field), 32).Digest);

        var draft = new TwinAbReceipt(
            Schema:                   TwinAbReceipt.SchemaTag,
            FieldHashBlake2b:         fieldHash,
            InvertedAxisName:         invertedAxis.ToString(),
            ActualValence:            actual.Valence,
            ActualArousal:            actual.Arousal,
            ActualResonance:          actual.PredictedResonance,
            CounterfactualValence:    counter.Valence,
            CounterfactualArousal:    counter.Arousal,
            CounterfactualResonance:  counter.PredictedResonance,
            DivergenceL1:             div,
            ReceiptHashBlake2b:       "",
            SignatureHex:             "");

        var bytes = ReceiptCanonicalBytes(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TwinAbReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.Schema != TwinAbReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        if (r.DivergenceL1 < TwinAbReceipt.MinDivergenceL1) return false;

        var bytes = ReceiptCanonicalBytes(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static EmotionalField InvertChannel(EmotionalField field, FieldAxis axis)
    {
        var idx = (int)axis;
        var newCells = ImmutableArray.CreateBuilder<FieldCell>(field.Cells.Length);
        foreach (var cell in field.Cells)
        {
            var arr = cell.Channels.ToArray();
            var v = arr[idx];
            var inverted = 1.0 - v;
            if (inverted < 0) inverted = 0;
            if (inverted > 1) inverted = 1;
            arr[idx] = inverted;
            newCells.Add(cell with { Channels = ImmutableArray.Create(arr) });
        }
        return field with { Cells = newCells.MoveToImmutable() };
    }

    private static byte[] FieldCanonicalBytes(EmotionalField field)
    {
        var sb = new StringBuilder();
        sb.Append(field.TimestampUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        sb.Append('|').Append(field.Cells.Length);
        foreach (var c in field.Cells)
        {
            sb.Append('|').Append(c.CellId);
            foreach (var ch in c.Channels) sb.Append(':').Append(ch.ToString("R", CultureInfo.InvariantCulture));
        }
        sb.Append('|').Append(field.Decay.ToString("R", CultureInfo.InvariantCulture));
        sb.Append('|').Append(field.Propagation.ToString("R", CultureInfo.InvariantCulture));
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static byte[] ReceiptCanonicalBytes(TwinAbReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }
}
