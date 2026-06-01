// Bharat Cinema OS · Tier 10.2 · ACPBR Audio Score Directive Composer.
// Closed-form physics → music. Drives BGM tempo + key + dynamics from
// the same ACPBR substrate that drives lighting and fog. Sight + sound
// now share a single consciousness-grounded substrate.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrAudioScoreDirectiveComposer
{
    public const string Ns = "cinema.acpbr.audio.score";

    public static AcpbrAudioScoreDirectivePacket Compose(
        AcpbrRenderInstructionPacket render,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (render is null) throw new InvalidOperationException(Reason("render-null"));
        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));

        var directives = new List<AcpbrAudioScoreDirective>((int)render.BeatCount);
        for (int i = 0; i < render.BeatCount; i++)
        {
            var ins = render.Instructions[i];
            if (ins is null) throw new InvalidOperationException(Reason($"instruction-null|beat={i}"));
            if (ins.BeatId != i) throw new InvalidOperationException(Reason($"beat-misalign|beat={i}"));

            // Inverse of frame-duration: time slows → music slows; time speeds → music quickens.
            double tempo  = Math.Clamp(1.0 / Math.Max(0.25, ins.FrameDurationMultiplier),
                                       AcpbrAudioScoreDirectivePacket.TempoMin,
                                       AcpbrAudioScoreDirectivePacket.TempoMax);
            // Sanctity (bloom proxy) → +semitones (lift), shake → −semitones (anxiety).
            double sanctityProxy = Math.Clamp(ins.BloomStrength / 2.0, 0.0, 1.0);
            double chaosProxy    = Math.Clamp(ins.CameraShakeAmplitude / 0.5, 0.0, 1.0);
            double key = Math.Clamp(sanctityProxy * 5.0 - chaosProxy * 5.0,
                                    AcpbrAudioScoreDirectivePacket.KeyShiftMin,
                                    AcpbrAudioScoreDirectivePacket.KeyShiftMax);
            // Dynamic level: chaos + dolly pull → loud; peace → soft (floor 0.1)
            double dyn = Math.Clamp(0.15 + chaosProxy * 0.6 + ins.CameraDollyPullFactor * 0.25,
                                    AcpbrAudioScoreDirectivePacket.DynamicMin,
                                    AcpbrAudioScoreDirectivePacket.DynamicMax);
            // Percussion: chaos × shake amplitude (chaos amplifies hits)
            double perc = Math.Clamp(chaosProxy * (0.5 + chaosProxy * 0.5),
                                     AcpbrAudioScoreDirectivePacket.EnergyMin,
                                     AcpbrAudioScoreDirectivePacket.EnergyMax);
            // Drone: cool-warmth axis as backbone (negative warmth = doom drone)
            double cool = Math.Clamp(-ins.WorldAmbientWarmth, 0.0, 1.0);
            double drone = Math.Clamp(cool * 0.8 + chaosProxy * 0.2,
                                      AcpbrAudioScoreDirectivePacket.DroneMin,
                                      AcpbrAudioScoreDirectivePacket.DroneMax);
            // Reverb: sanctity → cathedral; chaos → dry (close-mic'd)
            double rev = Math.Clamp(0.3 + sanctityProxy * 5.0 - chaosProxy * 1.5,
                                    AcpbrAudioScoreDirectivePacket.ReverbMin,
                                    AcpbrAudioScoreDirectivePacket.ReverbMax);

            directives.Add(new AcpbrAudioScoreDirective(
                BeatId:               i,
                TempoMultiplier:      tempo,
                KeyShiftSemitones:    key,
                DynamicLevel:         dyn,
                PercussionEnergy:     perc,
                DroneDensity:         drone,
                ReverbTailSeconds:    rev,
                Mode:                 AcpbrAudioScoreDirectivePacket.ModeFor(dyn, perc)));
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={render.MovieId}|beats={render.BeatCount}",
            $"{Ns}/render={render.PacketHashBlake2bHex}",
            $"{Ns}/tempo=1/frame-dur|key=sanctity·5-chaos·5",
            $"{Ns}/mode-buckets=silence<0.20|ambient<0.45|climactic-if-perc>=0.55|else-thematic",
        };

        var draft = new AcpbrAudioScoreDirectivePacket(
            Schema:                    AcpbrAudioScoreDirectivePacket.SchemaTag,
            MovieId:                   render.MovieId,
            BeatCount:                 render.BeatCount,
            Directives:                directives,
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

    public static bool Verify(AcpbrAudioScoreDirectivePacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrAudioScoreDirectivePacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 0) return false;
        if (p.Directives is null || p.Directives.Count != p.BeatCount) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrAudioScoreDirectivePacket.MinReasonTraceCount) return false;
        if (p.SourceRenderPacketHashHex?.Length != AcpbrAudioScoreDirectivePacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length      != AcpbrAudioScoreDirectivePacket.HashHexBytes) return false;
        for (int i = 0; i < p.Directives.Count; i++)
        {
            var dr = p.Directives[i];
            if (dr is null) return false;
            if (dr.BeatId != i) return false;
            if (dr.TempoMultiplier    < AcpbrAudioScoreDirectivePacket.TempoMin    || dr.TempoMultiplier    > AcpbrAudioScoreDirectivePacket.TempoMax)    return false;
            if (dr.KeyShiftSemitones  < AcpbrAudioScoreDirectivePacket.KeyShiftMin || dr.KeyShiftSemitones  > AcpbrAudioScoreDirectivePacket.KeyShiftMax) return false;
            if (dr.DynamicLevel       < AcpbrAudioScoreDirectivePacket.DynamicMin  || dr.DynamicLevel       > AcpbrAudioScoreDirectivePacket.DynamicMax)  return false;
            if (dr.PercussionEnergy   < AcpbrAudioScoreDirectivePacket.EnergyMin   || dr.PercussionEnergy   > AcpbrAudioScoreDirectivePacket.EnergyMax)   return false;
            if (dr.DroneDensity       < AcpbrAudioScoreDirectivePacket.DroneMin    || dr.DroneDensity       > AcpbrAudioScoreDirectivePacket.DroneMax)    return false;
            if (dr.ReverbTailSeconds  < AcpbrAudioScoreDirectivePacket.ReverbMin   || dr.ReverbTailSeconds  > AcpbrAudioScoreDirectivePacket.ReverbMax)   return false;
            if (!string.Equals(dr.Mode, AcpbrAudioScoreDirectivePacket.ModeFor(dr.DynamicLevel, dr.PercussionEnergy), StringComparison.Ordinal)) return false;
        }
        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(AcpbrAudioScoreDirectivePacket p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", p.Schema);
            w.WriteString("movie",  p.MovieId);
            w.WriteNumber("beats",  p.BeatCount);
            w.WriteString("render", p.SourceRenderPacketHashHex);
            w.WriteStartArray("directives");
            foreach (var dr in p.Directives)
            {
                w.WriteStartObject();
                w.WriteNumber("beat",   dr.BeatId);
                w.WriteString("tempo",  dr.TempoMultiplier.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("key",    dr.KeyShiftSemitones.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("dyn",    dr.DynamicLevel.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("perc",   dr.PercussionEnergy.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("drone",  dr.DroneDensity.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("rev",    dr.ReverbTailSeconds.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("mode",   dr.Mode);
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
