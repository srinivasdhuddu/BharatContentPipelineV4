// Bharat Cinema OS · Tier 10.8 · Editorial Cut-Rhythm Composer.
// Closed-form cut decisions per transition. Priority order (highest wins):
//   1) montage-burst  if any HARD continuity flag on transition (whiplash)
//   2) hard           if shake-delta crosses ContinuityReport.ShakeWarnDelta (chaos cut)
//   3) fade-to-black  if both BloomFrom>=1.0 and BloomTo<=0.3 AND warmth drops by >=0.6 (grief drop)
//   4) dissolve       if BloomFrom>=1.2 OR BloomTo>=1.2 (sanctity dissolve)
//   5) match-cut      if max delta across (warmth, bloom, shake) < 0.15 (continuous flow)
//   6) hard           default
//
// Durations: hard=0; dissolve=0.6+0.4*sanctity; match-cut=0.25; fade-to-black=1.2; montage-burst=0.15.
// Impact: hard|montage 0.9; fade-to-black 0.8; dissolve 0.5; match-cut 0.2.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrCutRhythmComposer
{
    public const string Ns = "cinema.acpbr.cut.rhythm";

    public static AcpbrCutRhythmDirectivePacket Compose(
        AcpbrContinuityReport            continuity,
        AcpbrRenderInstructionPacket     render,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (continuity is null) throw new InvalidOperationException(Reason("continuity-null"));
        if (render     is null) throw new InvalidOperationException(Reason("render-null"));
        if (!AcpbrContinuityAuditor.Verify(continuity, eExp, n))
            throw new InvalidOperationException(Reason("continuity-unverified"));
        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));
        if (continuity.MovieId != render.MovieId)
            throw new InvalidOperationException(Reason($"movie-mismatch|cty={continuity.MovieId}|render={render.MovieId}"));
        if (continuity.BeatCount != render.BeatCount)
            throw new InvalidOperationException(Reason($"beat-count-mismatch|cty={continuity.BeatCount}|render={render.BeatCount}"));

        long transitions = Math.Max(0, render.BeatCount - 1);
        var decisions = new List<AcpbrCutDecision>((int)transitions);

        for (int i = 0; i < transitions; i++)
        {
            int j = i + 1;
            var a = render.Instructions[i];
            var b = render.Instructions[j];
            double bloomDelta  = b.BloomStrength - a.BloomStrength;
            double warmthDelta = b.WorldAmbientWarmth - a.WorldAmbientWarmth;
            double shakeDelta  = b.CameraShakeAmplitude - a.CameraShakeAmplitude;
            double maxAbs      = Math.Max(Math.Abs(bloomDelta),
                                  Math.Max(Math.Abs(warmthDelta), Math.Abs(shakeDelta)));

            bool hardWhiplash = continuity.Flags.Any(f =>
                f.FromBeat == i && f.ToBeat == j && f.Severity == "hard");

            string style; double dur; double impact; string reason;
            if (hardWhiplash)
            {
                style   = "montage-burst";
                dur     = 0.15;
                impact  = 0.9;
                reason  = AcpbrCutRhythmDirectivePacket.RuleMontageWhiplash;
            }
            else if (Math.Abs(shakeDelta) >= AcpbrContinuityReport.ShakeWarnDelta)
            {
                style   = "hard";
                dur     = 0.0;
                impact  = 0.9;
                reason  = AcpbrCutRhythmDirectivePacket.RuleHardChaos;
            }
            else if (a.BloomStrength >= 1.0 && b.BloomStrength <= 0.3 && warmthDelta <= -0.6)
            {
                style   = "fade-to-black";
                dur     = 1.2;
                impact  = 0.8;
                reason  = AcpbrCutRhythmDirectivePacket.RuleFadeBlackGrief;
            }
            else if (a.BloomStrength >= 1.2 || b.BloomStrength >= 1.2)
            {
                double sanctity = Math.Clamp(Math.Max(a.BloomStrength, b.BloomStrength) / 2.0, 0.0, 1.0);
                style   = "dissolve";
                dur     = Math.Clamp(0.6 + 0.4 * sanctity, AcpbrCutRhythmDirectivePacket.DurLo, AcpbrCutRhythmDirectivePacket.DurHi);
                impact  = 0.5;
                reason  = AcpbrCutRhythmDirectivePacket.RuleDissolveSanctity;
            }
            else if (maxAbs < 0.15)
            {
                style   = "match-cut";
                dur     = 0.25;
                impact  = 0.2;
                reason  = AcpbrCutRhythmDirectivePacket.RuleMatchCutFlow;
            }
            else
            {
                style   = "hard";
                dur     = 0.0;
                impact  = 0.6;
                reason  = "hard|default";
            }

            decisions.Add(new AcpbrCutDecision(i, j, style, dur, impact, reason));
        }

        int hard = decisions.Count(x => x.CutStyle == "hard");
        int dis  = decisions.Count(x => x.CutStyle == "dissolve");
        int mat  = decisions.Count(x => x.CutStyle == "match-cut");
        int fad  = decisions.Count(x => x.CutStyle == "fade-to-black");
        int mon  = decisions.Count(x => x.CutStyle == "montage-burst");

        var reasons = new List<string>
        {
            $"{Ns}/movie={render.MovieId}|beats={render.BeatCount}|transitions={transitions}",
            $"{Ns}/continuity-source={continuity.ReportHashBlake2bHex}",
            $"{Ns}/render-source={render.PacketHashBlake2bHex}",
            $"{Ns}/distribution=hard:{hard}|dissolve:{dis}|match:{mat}|fade:{fad}|montage:{mon}",
        };

        var draft = new AcpbrCutRhythmDirectivePacket(
            Schema:                    AcpbrCutRhythmDirectivePacket.SchemaTag,
            MovieId:                   render.MovieId,
            BeatCount:                 render.BeatCount,
            TransitionCount:           transitions,
            Decisions:                 decisions,
            HardCount:                 hard,
            DissolveCount:             dis,
            MatchCount:                mat,
            FadeBlackCount:            fad,
            MontageCount:              mon,
            ReasonTrace:               reasons,
            SourceContinuityHashHex:   continuity.ReportHashBlake2bHex,
            SourceRenderPacketHashHex: render.PacketHashBlake2bHex,
            PacketHashBlake2bHex:      "",
            SignatureHex:              "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            PacketHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrCutRhythmDirectivePacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrCutRhythmDirectivePacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 1) return false;
        if (p.TransitionCount != Math.Max(0, p.BeatCount - 1)) return false;
        if (p.Decisions is null || p.Decisions.Count != p.TransitionCount) return false;
        if (p.HardCount + p.DissolveCount + p.MatchCount + p.FadeBlackCount + p.MontageCount != p.Decisions.Count) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrCutRhythmDirectivePacket.MinReasonTraceCount) return false;
        if (p.SourceContinuityHashHex?.Length   != AcpbrCutRhythmDirectivePacket.HashHexBytes) return false;
        if (p.SourceRenderPacketHashHex?.Length != AcpbrCutRhythmDirectivePacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length      != AcpbrCutRhythmDirectivePacket.HashHexBytes) return false;

        for (int i = 0; i < p.Decisions.Count; i++)
        {
            var d = p.Decisions[i];
            if (d is null) return false;
            if (d.FromBeat != i || d.ToBeat != i + 1) return false;
            if (!AcpbrCutRhythmDirectivePacket.ValidStyles.Contains(d.CutStyle)) return false;
            if (d.CutDurationSeconds < AcpbrCutRhythmDirectivePacket.DurLo
                || d.CutDurationSeconds > AcpbrCutRhythmDirectivePacket.DurHi) return false;
            if (d.ImpactWeight < 0.0 || d.ImpactWeight > 1.0) return false;
            if (string.IsNullOrEmpty(d.Reason)) return false;
            if (d.CutStyle == "hard" && d.CutDurationSeconds != 0.0) return false;
        }

        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(AcpbrCutRhythmDirectivePacket p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     p.Schema);
            w.WriteString("movie",      p.MovieId);
            w.WriteNumber("beats",      p.BeatCount);
            w.WriteNumber("trans",      p.TransitionCount);
            w.WriteString("continuity", p.SourceContinuityHashHex);
            w.WriteString("render",     p.SourceRenderPacketHashHex);
            w.WriteNumber("hard",       p.HardCount);
            w.WriteNumber("diss",       p.DissolveCount);
            w.WriteNumber("match",      p.MatchCount);
            w.WriteNumber("fade",       p.FadeBlackCount);
            w.WriteNumber("mont",       p.MontageCount);
            w.WriteStartArray("dec");
            foreach (var d in p.Decisions)
            {
                w.WriteStartObject();
                w.WriteNumber("a",   d.FromBeat);
                w.WriteNumber("b",   d.ToBeat);
                w.WriteString("st",  d.CutStyle);
                w.WriteString("du",  d.CutDurationSeconds.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("im",  d.ImpactWeight.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("rs",  d.Reason);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var s in p.ReasonTrace) w.WriteStringValue(s);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
