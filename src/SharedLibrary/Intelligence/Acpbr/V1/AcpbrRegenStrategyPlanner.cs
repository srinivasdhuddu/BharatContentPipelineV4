// Bharat Cinema OS · Tier 8.5 · ACPBR Regen-Loop Strategy Planner.
// Consumes a signed MovieCompositionV5 + the per-beat consciousness + physics
// arrays it bound, and emits a signed AcpbrRegenStrategyPlan. Closed-form,
// no LLM. Maps dominant consciousness channel → primary retry action; physics
// anomalies (chaos / sanctity / gravity-bend / time-dilation) add adjuncts.
// Urgency score = dominant-channel-value * (1 + adjunct-count*0.1), clamped.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Movie.V5;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrRegenStrategyPlanner
{
    public const string Ns = "cinema.acpbr.regen.plan";

    public static AcpbrRegenStrategyPlan Plan(
        MovieCompositionV5                                  v5,
        IReadOnlyList<AcpbrAudienceConsciousnessTensor>     consciousness,
        IReadOnlyList<AcpbrPhysicsBeyondRealismField>       physics,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (v5            is null) throw new InvalidOperationException(Reason("v5-null"));
        if (consciousness is null) throw new InvalidOperationException(Reason("consciousness-null"));
        if (physics       is null) throw new InvalidOperationException(Reason("physics-null"));
        if (!MovieComposerV5.Verify(v5, eExp, n))
            throw new InvalidOperationException(Reason("v5-unverified"));
        if (consciousness.Count != v5.BeatCount)
            throw new InvalidOperationException(Reason($"consciousness-count-mismatch|got={consciousness.Count}|expected={v5.BeatCount}"));
        if (physics.Count != v5.BeatCount)
            throw new InvalidOperationException(Reason($"physics-count-mismatch|got={physics.Count}|expected={v5.BeatCount}"));

        var entries = new List<AcpbrRegenStrategyEntry>((int)v5.BeatCount);
        for (int i = 0; i < v5.BeatCount; i++)
        {
            var c = consciousness[i];
            var p = physics[i];
            if (c is null) throw new InvalidOperationException(Reason($"consciousness-null|beat={i}"));
            if (p is null) throw new InvalidOperationException(Reason($"physics-null|beat={i}"));
            if (!AcpbrConsciousnessProjector.Verify(c, eExp, n))
                throw new InvalidOperationException(Reason($"consciousness-unverified|beat={i}"));
            if (!AcpbrPhysicsBeyondRealismProjector.Verify(p, eExp, n))
                throw new InvalidOperationException(Reason($"physics-unverified|beat={i}"));
            if (!string.Equals(c.TensorHashBlake2bHex, v5.AcpbrConsciousnessHashes[i], StringComparison.Ordinal))
                throw new InvalidOperationException(Reason($"consciousness-hash-mismatch|beat={i}"));
            if (!string.Equals(p.FieldHashBlake2bHex, v5.AcpbrPhysicsHashes[i], StringComparison.Ordinal))
                throw new InvalidOperationException(Reason($"physics-hash-mismatch|beat={i}"));
            if (c.BeatId != i || p.BeatId != i)
                throw new InvalidOperationException(Reason($"beat-misalign|beat={i}"));

            var dominant = c.DominantChannelName;
            if (!AcpbrRegenStrategyPlan.PrimaryActionByChannel.TryGetValue(dominant, out var primary))
                throw new InvalidOperationException(Reason($"unknown-dominant|beat={i}|ch={dominant}"));

            var adjuncts = new List<string>(5);
            double chaos        = FieldVal(p, "chaos-order-balance");
            double sanctity     = FieldVal(p, "light-sanctity");
            double gravityBend  = FieldVal(p, "gravity-bend");
            double timeDilation = FieldVal(p, "time-dilation");

            if (chaos        >= AcpbrRegenStrategyPlan.ChaosAdjunctThreshold)       adjuncts.Add("stabilize-frame");
            if (sanctity     >= AcpbrRegenStrategyPlan.SanctityAdjunctThreshold)    adjuncts.Add("bloom-bias");
            if (gravityBend  >= AcpbrRegenStrategyPlan.GravityBendAdjunctThreshold) adjuncts.Add("dolly-pull-focal");
            if (timeDilation >= AcpbrRegenStrategyPlan.TimeDilationSlowThreshold)   adjuncts.Add("extend-shot-length");
            if (timeDilation <= AcpbrRegenStrategyPlan.TimeDilationFastThreshold)   adjuncts.Add("cut-shorter");

            double urgency = Math.Clamp(c.DominantChannelValue * (1.0 + adjuncts.Count * 0.10), 0.0, 1.0);

            entries.Add(new AcpbrRegenStrategyEntry(
                BeatId:          i,
                DominantChannel: dominant,
                PrimaryAction:   primary,
                AdjunctActions:  adjuncts,
                UrgencyScore:    urgency));
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={v5.MovieId}|beats={v5.BeatCount}",
            $"{Ns}/v5={v5.CompositionV5HashBlake2bHex}",
            $"{Ns}/strategy=closed-form|kernel=dominant+physics-thresholds|deterministic=true",
            $"{Ns}/max-urgency={entries.Max(e => e.UrgencyScore).ToString("F6", CultureInfo.InvariantCulture)}|action-set={string.Join(',', entries.Select(e => e.PrimaryAction).Distinct().OrderBy(s => s, StringComparer.Ordinal))}",
        };

        var draft = new AcpbrRegenStrategyPlan(
            Schema:                AcpbrRegenStrategyPlan.SchemaTag,
            MovieId:               v5.MovieId,
            BeatCount:             v5.BeatCount,
            Entries:               entries,
            ReasonTrace:           reasons,
            SourceMovieV5HashHex:  v5.CompositionV5HashBlake2bHex,
            PlanHashBlake2bHex:    "",
            SignatureHex:          "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            PlanHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrRegenStrategyPlan p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrRegenStrategyPlan.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 0) return false;
        if (p.Entries is null || p.Entries.Count != p.BeatCount) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrRegenStrategyPlan.MinReasonTraceCount) return false;
        if (p.SourceMovieV5HashHex?.Length != AcpbrRegenStrategyPlan.HashHexBytes) return false;
        if (p.PlanHashBlake2bHex?.Length   != AcpbrRegenStrategyPlan.HashHexBytes) return false;
        for (int i = 0; i < p.Entries.Count; i++)
        {
            var e = p.Entries[i];
            if (e is null) return false;
            if (e.BeatId != i) return false;
            if (string.IsNullOrEmpty(e.DominantChannel)) return false;
            if (string.IsNullOrEmpty(e.PrimaryAction)) return false;
            if (!AcpbrRegenStrategyPlan.PrimaryActionByChannel.TryGetValue(e.DominantChannel, out var expected)) return false;
            if (!string.Equals(expected, e.PrimaryAction, StringComparison.Ordinal)) return false;
            if (e.AdjunctActions is null) return false;
            foreach (var a in e.AdjunctActions)
                if (!AcpbrRegenStrategyPlan.CanonicalAdjunctTags.Contains(a, StringComparer.Ordinal)) return false;
            if (e.UrgencyScore < 0.0 || e.UrgencyScore > 1.0) return false;
        }
        var draft = p with { PlanHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PlanHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static double FieldVal(AcpbrPhysicsBeyondRealismField p, string name) =>
        p.Fields.First(f => f.Name == name).Value;

    private static byte[] Canonical(AcpbrRegenStrategyPlan p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", p.Schema);
            w.WriteString("movie",  p.MovieId);
            w.WriteNumber("beats",  p.BeatCount);
            w.WriteString("v5",     p.SourceMovieV5HashHex);
            w.WriteStartArray("entries");
            foreach (var e in p.Entries)
            {
                w.WriteStartObject();
                w.WriteNumber("beat",     e.BeatId);
                w.WriteString("dom",      e.DominantChannel);
                w.WriteString("primary",  e.PrimaryAction);
                w.WriteString("urgency",  e.UrgencyScore.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteStartArray("adjuncts");
                foreach (var a in e.AdjunctActions) w.WriteStringValue(a);
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in p.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
