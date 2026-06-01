// Bharat Cinema OS · Tier 8.3 · ACPBR Physics-Beyond-Realism Projector.
// Maps a signed AcpbrAudienceConsciousnessTensor to cinematic-physics modulators
// via locked closed-form combinators (no LLM, no ML — same honesty pattern).
// World physics emotionally responds to audience consciousness:
//   gravity-bend          ← attention × (1 - 0.5·joy)         — focal pull
//   time-dilation         ← 1 + (awe + catharsis + surrender)/3·1.5
//                             - (fear + suspense)/2·0.75       — awe slows, fear speeds
//   mass-emotion-coupling ← (catharsis + surrender + awe)/3   — devotional mass
//   light-sanctity        ← (awe + surrender + empathy)/3
//   space-curvature       ← (joy + empathy)/2 - (fear + suspense)/2
//   chaos-order-balance   ← (fear + suspense)/2               — turbulence
// Plus small deterministic Blake2b-keyed jitter (±0.02 unit, ±0.04 for time-dilation,
// ±0.04 for space-curvature) for cross-beat uniqueness without overwhelming signal.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrPhysicsBeyondRealismProjector
{
    public const string Ns = "cinema.acpbr.physics";

    public static AcpbrPhysicsBeyondRealismField Project(
        AcpbrAudienceConsciousnessTensor consciousness,
        long       beatId,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (consciousness is null) throw new InvalidOperationException(Reason("consciousness-null"));
        if (string.IsNullOrWhiteSpace(consciousness.MovieId)) throw new InvalidOperationException(Reason("movie-id-blank"));
        if (beatId < 0) throw new InvalidOperationException(Reason($"beat-id-negative|beat={beatId}"));
        if (consciousness.BeatId != beatId)
            throw new InvalidOperationException(Reason($"consciousness-beat-mismatch|consciousness={consciousness.BeatId}|beat={beatId}"));
        if (!AcpbrConsciousnessProjector.Verify(consciousness, eExp, n))
            throw new InvalidOperationException(Reason("consciousness-unverified"));

        double Ch(string name) => consciousness.Channels.First(c => c.Name == name).Value;
        double attention = Ch("attention");
        double awe       = Ch("awe");
        double catharsis = Ch("catharsis");
        double empathy   = Ch("empathy");
        double fear      = Ch("fear");
        double joy       = Ch("joy");
        double suspense  = Ch("suspense");
        double surrender = Ch("surrender");

        // ---- locked closed-form physics combinators ----
        var semantic = new (string Name, double Value, double JitterUnit)[]
        {
            ("gravity-bend",          attention * (1.0 - 0.5 * joy),                                                  0.02),
            ("time-dilation",         1.0 + ((awe + catharsis + surrender) / 3.0) * 1.5
                                            - ((fear + suspense) / 2.0) * 0.75,                                       0.04),
            ("mass-emotion-coupling", (catharsis + surrender + awe) / 3.0,                                            0.02),
            ("light-sanctity",        (awe + surrender + empathy) / 3.0,                                              0.02),
            ("space-curvature",       (joy + empathy) / 2.0 - (fear + suspense) / 2.0,                                0.04),
            ("chaos-order-balance",   (fear + suspense) / 2.0,                                                        0.02),
        };

        var fields = new List<AcpbrPhysicsField>(AcpbrPhysicsBeyondRealismField.FieldCount);
        for (int i = 0; i < semantic.Length; i++)
        {
            var (name, baseValue, jitterUnit) = semantic[i];
            var seed = $"{Ns}|{consciousness.TensorHashBlake2bHex}|beat={beatId}|fld={name}|idx={i}";
            var digest = Blake2bHash.Hash(Encoding.UTF8.GetBytes(seed), 32).Digest;
            ulong raw = 0;
            for (int b = 0; b < 8; b++) raw = (raw << 8) | digest[b];
            double jitter = (raw / (double)ulong.MaxValue) * (2.0 * jitterUnit) - jitterUnit; // ±jitterUnit
            var (lo, hi) = AcpbrPhysicsBeyondRealismField.RangeOf(name);
            double value = Math.Clamp(baseValue + jitter, lo, hi);
            fields.Add(new AcpbrPhysicsField(name, value));
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={consciousness.MovieId}|beat={beatId}",
            $"{Ns}/consciousness-bound|consciousness-hash={consciousness.TensorHashBlake2bHex}",
            $"{Ns}/dominant-consciousness={consciousness.DominantChannelName}|value={consciousness.DominantChannelValue.ToString("F6", CultureInfo.InvariantCulture)}",
            $"{Ns}/fields={fields.Count}|canonical=6|grounding=consciousness-semantic",
            $"{Ns}/projection=closed-form|kernel=blake2b-jitter|deterministic=true",
        };

        var draft = new AcpbrPhysicsBeyondRealismField(
            Schema:                     AcpbrPhysicsBeyondRealismField.SchemaTag,
            MovieId:                    consciousness.MovieId,
            BeatId:                     beatId,
            Fields:                     fields,
            ReasonTrace:                reasons,
            SourceConsciousnessHashHex: consciousness.TensorHashBlake2bHex,
            FieldHashBlake2bHex:        "",
            SignatureHex:               "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            FieldHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrPhysicsBeyondRealismField f, BigInteger eExp, BigInteger n)
    {
        if (f is null) return false;
        if (f.Schema != AcpbrPhysicsBeyondRealismField.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(f.MovieId)) return false;
        if (f.BeatId < 0) return false;
        if (f.Fields is null || f.Fields.Count != AcpbrPhysicsBeyondRealismField.FieldCount) return false;
        if (f.ReasonTrace is null || f.ReasonTrace.Count < AcpbrPhysicsBeyondRealismField.MinReasonTraceCount) return false;
        if (f.SourceConsciousnessHashHex?.Length != AcpbrPhysicsBeyondRealismField.HashHexBytes) return false;
        if (f.FieldHashBlake2bHex?.Length        != AcpbrPhysicsBeyondRealismField.HashHexBytes) return false;
        for (int i = 0; i < f.Fields.Count; i++)
        {
            if (f.Fields[i] is null) return false;
            if (!string.Equals(f.Fields[i].Name, AcpbrPhysicsBeyondRealismField.CanonicalFieldNames[i], StringComparison.Ordinal)) return false;
            var (lo, hi) = AcpbrPhysicsBeyondRealismField.RangeOf(f.Fields[i].Name);
            if (f.Fields[i].Value < lo || f.Fields[i].Value > hi) return false;
        }

        var draft = f with { FieldHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), f.FieldHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(f.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(AcpbrPhysicsBeyondRealismField f)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",             f.Schema);
            w.WriteString("movie",              f.MovieId);
            w.WriteNumber("beat",               f.BeatId);
            w.WriteString("consciousness-hash", f.SourceConsciousnessHashHex);
            w.WriteStartArray("fields");
            foreach (var fld in f.Fields)
            {
                w.WriteStartObject();
                w.WriteString("name",  fld.Name);
                w.WriteString("value", fld.Value.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in f.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
