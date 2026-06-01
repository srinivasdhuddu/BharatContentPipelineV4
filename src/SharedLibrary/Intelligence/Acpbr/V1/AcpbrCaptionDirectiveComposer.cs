// Bharat Cinema OS · Tier 10.6 · Caption Directive Composer.
// Closed-form typography from physics field + multi-lane text weld.
//
//   weight  = round(300 + 600·sanctity_proxy) snapped to 100s
//             where sanctity_proxy = clamp(bloom/2,[0,1])
//   size    = clamp(1.0 + 0.4·dolly - 0.2·shake/0.5, [0.6, 1.6])
//   fade-in = clamp(0.05 + 0.95·(frame-1)/3, [0.05, 1.0])  (slow beats → long fade)
//   fade-out= same as fade-in (symmetric)
//   dur     = clamp(BaseBeatSeconds · frame, [0.5, 30.0])
//   color   = warmth
//   pos     = bloom ≥ 1.2 → "center"; warmth ≤ -0.5 → "upper-third"; else "lower-third"
//   style   = bloom ≥ 1.2 → "epiphanic"; shake ≥ 0.3 → "war-cry"; else "narrative"

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrCaptionDirectiveComposer
{
    public const string Ns = "cinema.acpbr.caption";

    public static AcpbrCaptionDirectivePacket Compose(
        AcpbrRenderInstructionPacket                     render,
        IReadOnlyDictionary<NativityLane, IReadOnlyList<string>> laneLines,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (render is null) throw new InvalidOperationException(Reason("render-null"));
        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));
        if (laneLines is null || laneLines.Count == 0)
            throw new InvalidOperationException(Reason("lanes-empty"));

        // Per-beat directives (purely closed-form from render).
        var dirs = new List<AcpbrCaptionDirective>((int)render.BeatCount);
        foreach (var ri in render.Instructions)
        {
            double sanctity = Math.Clamp(ri.BloomStrength / 2.0, 0.0, 1.0);
            int    weight   = (int)Math.Round(300.0 + 600.0 * sanctity);
            weight          = (int)(Math.Round(weight / 100.0) * 100);
            weight          = Math.Clamp(weight, AcpbrCaptionDirectivePacket.WeightMin,
                                                 AcpbrCaptionDirectivePacket.WeightMax);

            double size = Math.Clamp(1.0 + 0.4 * ri.CameraDollyPullFactor
                                          - 0.2 * (ri.CameraShakeAmplitude / 0.5),
                                     AcpbrCaptionDirectivePacket.SizeLo,
                                     AcpbrCaptionDirectivePacket.SizeHi);

            double fade = Math.Clamp(0.05 + 0.95 * (ri.FrameDurationMultiplier - 1.0) / 3.0,
                                     AcpbrCaptionDirectivePacket.FadeLo,
                                     AcpbrCaptionDirectivePacket.FadeHi);

            double dur = Math.Clamp(AcpbrCaptionDirectivePacket.BaseBeatSeconds * ri.FrameDurationMultiplier,
                                    AcpbrCaptionDirectivePacket.DurLo,
                                    AcpbrCaptionDirectivePacket.DurHi);

            string position = ri.BloomStrength       >= 1.2 ? "center"
                            : ri.WorldAmbientWarmth  <= -0.5 ? "upper-third"
                            : "lower-third";
            string style    = ri.BloomStrength        >= 1.2 ? "epiphanic"
                            : ri.CameraShakeAmplitude >= 0.3 ? "war-cry"
                            : "narrative";

            dirs.Add(new AcpbrCaptionDirective(
                BeatId:                 ri.BeatId,
                TypographyWeight:       weight,
                SizeMultiplier:         size,
                FadeInSeconds:          fade,
                FadeOutSeconds:         fade,
                DisplayDurationSeconds: dur,
                ColorTempBias:          ri.WorldAmbientWarmth,
                Position:               position,
                Style:                  style));
        }

        // Lane tracks (sorted by tag for canonical determinism).
        var orderedLanes = laneLines.OrderBy(kv => kv.Key.Tag(), StringComparer.Ordinal).ToList();
        var laneTracks   = new List<AcpbrCaptionLaneTrack>(orderedLanes.Count);
        var coverage     = new List<string>(orderedLanes.Count);
        foreach (var (lane, lines) in orderedLanes)
        {
            if (lines is null) throw new InvalidOperationException(Reason($"lane-null|{lane.Tag()}"));
            if (lines.Count != render.BeatCount)
                throw new InvalidOperationException(
                    Reason($"lane-beat-mismatch|{lane.Tag()}|got={lines.Count}|expect={render.BeatCount}"));
            for (int i = 0; i < lines.Count; i++)
                if (lines[i] is null) throw new InvalidOperationException(Reason($"line-null|{lane.Tag()}|i={i}"));
            laneTracks.Add(new AcpbrCaptionLaneTrack(lane.Tag(), lines));
            coverage.Add(lane.Tag());
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={render.MovieId}|beats={render.BeatCount}|lanes={coverage.Count}",
            $"{Ns}/render-source={render.PacketHashBlake2bHex}",
            $"{Ns}/coverage={string.Join(",", coverage)}",
            $"{Ns}/typography=closed-form|weight∈[300,900]|size∈[0.6,1.6]|fade∈[0.05,1.0]",
        };

        var draft = new AcpbrCaptionDirectivePacket(
            Schema:                    AcpbrCaptionDirectivePacket.SchemaTag,
            MovieId:                   render.MovieId,
            BeatCount:                 render.BeatCount,
            Directives:                dirs,
            LaneTracks:                laneTracks,
            LaneCoverage:              coverage,
            ReasonTrace:               reasons,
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

    public static bool Verify(AcpbrCaptionDirectivePacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrCaptionDirectivePacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 1) return false;
        if (p.Directives is null || p.Directives.Count != p.BeatCount) return false;
        if (p.LaneTracks is null || p.LaneTracks.Count == 0) return false;
        if (p.LaneCoverage is null || p.LaneCoverage.Count != p.LaneTracks.Count) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrCaptionDirectivePacket.MinReasonTraceCount) return false;
        if (p.SourceRenderPacketHashHex?.Length != AcpbrCaptionDirectivePacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length      != AcpbrCaptionDirectivePacket.HashHexBytes) return false;

        for (int i = 0; i < p.Directives.Count; i++)
        {
            var d = p.Directives[i];
            if (d.BeatId != i) return false;
            if (d.TypographyWeight < AcpbrCaptionDirectivePacket.WeightMin
                || d.TypographyWeight > AcpbrCaptionDirectivePacket.WeightMax) return false;
            if (d.TypographyWeight % 100 != 0) return false;
            if (!Within(d.SizeMultiplier,         AcpbrCaptionDirectivePacket.SizeLo, AcpbrCaptionDirectivePacket.SizeHi)) return false;
            if (!Within(d.FadeInSeconds,          AcpbrCaptionDirectivePacket.FadeLo, AcpbrCaptionDirectivePacket.FadeHi)) return false;
            if (!Within(d.FadeOutSeconds,         AcpbrCaptionDirectivePacket.FadeLo, AcpbrCaptionDirectivePacket.FadeHi)) return false;
            if (!Within(d.DisplayDurationSeconds, AcpbrCaptionDirectivePacket.DurLo,  AcpbrCaptionDirectivePacket.DurHi)) return false;
            if (!AcpbrCaptionDirectivePacket.ValidPositions.Contains(d.Position)) return false;
            if (!AcpbrCaptionDirectivePacket.ValidStyles.Contains(d.Style)) return false;
        }

        // Coverage matches lane-track tags in same order.
        for (int i = 0; i < p.LaneTracks.Count; i++)
        {
            var t = p.LaneTracks[i];
            if (t is null || string.IsNullOrEmpty(t.LaneTag)) return false;
            if (t.Lines is null || t.Lines.Count != p.BeatCount) return false;
            if (t.LaneTag != p.LaneCoverage[i]) return false;
            foreach (var line in t.Lines) if (line is null) return false;
        }
        // Coverage sorted ordinal-asc, unique.
        for (int i = 1; i < p.LaneCoverage.Count; i++)
            if (string.CompareOrdinal(p.LaneCoverage[i - 1], p.LaneCoverage[i]) >= 0) return false;

        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static bool Within(double v, double lo, double hi) => v >= lo && v <= hi;

    private static byte[] Canonical(AcpbrCaptionDirectivePacket p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",       p.Schema);
            w.WriteString("movie",        p.MovieId);
            w.WriteNumber("beats",        p.BeatCount);
            w.WriteString("render",       p.SourceRenderPacketHashHex);
            w.WriteStartArray("directives");
            foreach (var d in p.Directives)
            {
                w.WriteStartObject();
                w.WriteNumber("beat",     d.BeatId);
                w.WriteNumber("weight",   d.TypographyWeight);
                w.WriteString("size",     d.SizeMultiplier.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("fadeIn",   d.FadeInSeconds.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("fadeOut",  d.FadeOutSeconds.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("dur",      d.DisplayDurationSeconds.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("colorBias",d.ColorTempBias.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("pos",      d.Position);
                w.WriteString("style",    d.Style);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("lanes");
            foreach (var t in p.LaneTracks)
            {
                w.WriteStartObject();
                w.WriteString("tag", t.LaneTag);
                w.WriteStartArray("lines");
                foreach (var s in t.Lines) w.WriteStringValue(s);
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("coverage");
            foreach (var c in p.LaneCoverage) w.WriteStringValue(c);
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
