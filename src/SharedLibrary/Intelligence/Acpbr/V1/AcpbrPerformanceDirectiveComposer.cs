// Bharat Cinema OS · Tier 10.7 · Performance / Voice Directive Composer.
// Closed-form actor parameters per (role × beat) from render packet × reactivity weight.
//
// Base (per beat, role-independent) from render instruction r:
//   chaos     = clamp(r.CameraShakeAmplitude / 0.5, [0,1])    // tension/fear proxy
//   sanctity  = clamp(r.BloomStrength / 2.0,   [0,1])         // divinity/awe proxy
//   intimacy  = r.CameraDollyPullFactor                       // [0,1]
//   warm      = r.WorldAmbientWarmth                          // [-1,1]
//   slow      = clamp((r.FrameDurationMultiplier - 0.25) / 3.75, [0,1])  // 0=fast, 1=very slow
//
// Base parameters (role-independent):
//   base.breath  = clamp(0.25 + 1.0 * chaos - 0.15 * sanctity, [BreathLo, BreathHi])
//   base.pace    = clamp(1.0 + 0.5 * chaos - 0.8 * slow,        [PaceLo,   PaceHi])
//   base.pitchC  = clamp(  300 * sanctity - 300 * chaos,        [-600, 600])     // cents
//   base.range   = clamp(4.0 + 16.0 * sanctity + 4.0 * chaos,   [1.0, 24.0])
//   base.micro   = clamp(0.2 + 0.6 * intimacy + 0.2 * chaos,    [0.0, 1.0])
//   base.volume  = clamp(-2.0 + 8.0 * chaos - 4.0 * (1-chaos)*(1-sanctity), [-12, 6])
//   base.gaze    = clamp(0.3 + 0.7 * intimacy,                  [0.0, 1.0])
//   base.body    = clamp(0.2 + 0.8 * chaos,                     [0.0, 1.0])
//
// Per-role weighting:
//   For each role r with reactivity w∈[0,1]:
//   delta-axes (chaos/sanctity-driven swings) scale linearly with w; baselines stay constant.
//   We implement this as: param(role) = baseline + w · (base - baseline), where baselines are:
//     breath=0.25, pace=1.0, pitchC=0, range=4.0, micro=0.2, volume=-2.0, gaze=0.3, body=0.2.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrPerformanceDirectiveComposer
{
    public const string Ns = "cinema.acpbr.performance";

    private const double BaseBreath = 0.25;
    private const double BasePace   = 1.0;
    private const double BasePitchC = 0.0;
    private const double BaseRange  = 4.0;
    private const double BaseMicro  = 0.2;
    private const double BaseVolume = -2.0;
    private const double BaseGaze   = 0.3;
    private const double BaseBody   = 0.2;

    public static AcpbrPerformanceDirectivePacket Compose(
        AcpbrRenderInstructionPacket           render,
        IReadOnlyDictionary<string, double>    roleReactivity,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (render is null) throw new InvalidOperationException(Reason("render-null"));
        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));
        if (roleReactivity is null || roleReactivity.Count == 0)
            throw new InvalidOperationException(Reason("roles-empty"));

        foreach (var kv in roleReactivity)
        {
            if (string.IsNullOrWhiteSpace(kv.Key))
                throw new InvalidOperationException(Reason("role-id-blank"));
            if (kv.Value < 0.0 || kv.Value > 1.0)
                throw new InvalidOperationException(Reason($"reactivity-out-of-range|{kv.Key}|w={kv.Value.ToString("F6", CultureInfo.InvariantCulture)}"));
        }

        var orderedRoles = roleReactivity.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        var roleTracks   = new List<AcpbrPerformanceRoleTrack>(orderedRoles.Count);
        var coverage     = new List<string>(orderedRoles.Count);

        foreach (var (roleId, w) in orderedRoles)
        {
            var perBeat = new List<AcpbrPerformanceParam>((int)render.BeatCount);
            foreach (var r in render.Instructions)
            {
                double chaos    = Math.Clamp(r.CameraShakeAmplitude / 0.5, 0.0, 1.0);
                double sanctity = Math.Clamp(r.BloomStrength       / 2.0, 0.0, 1.0);
                double intimacy = Math.Clamp(r.CameraDollyPullFactor,     0.0, 1.0);
                double slow     = Math.Clamp((r.FrameDurationMultiplier - 0.25) / 3.75, 0.0, 1.0);

                double bBreath = ClampBreath(0.25 + 1.0 * chaos - 0.15 * sanctity);
                double bPace   = ClampPace(1.0 + 0.5 * chaos - 0.8 * slow);
                double bPitch  = ClampCents(300.0 * sanctity - 300.0 * chaos);
                double bRange  = ClampRange(4.0 + 16.0 * sanctity + 4.0 * chaos);
                double bMicro  = ClampUnit(0.2 + 0.6 * intimacy + 0.2 * chaos);
                double bVolume = ClampVolume(-2.0 + 8.0 * chaos - 4.0 * (1.0 - chaos) * (1.0 - sanctity));
                double bGaze   = ClampUnit(0.3 + 0.7 * intimacy);
                double bBody   = ClampUnit(0.2 + 0.8 * chaos);

                perBeat.Add(new AcpbrPerformanceParam(
                    RoleId:                   roleId,
                    BeatId:                   r.BeatId,
                    BreathRateHz:             ClampBreath(BaseBreath  + w * (bBreath - BaseBreath)),
                    SpeechPaceMultiplier:     ClampPace  (BasePace    + w * (bPace   - BasePace)),
                    PitchCentsShift:          ClampCents (BasePitchC  + w * (bPitch  - BasePitchC)),
                    PitchRangeSemitones:      ClampRange (BaseRange   + w * (bRange  - BaseRange)),
                    MicroExpressionIntensity: ClampUnit  (BaseMicro   + w * (bMicro  - BaseMicro)),
                    VolumeDb:                 ClampVolume(BaseVolume  + w * (bVolume - BaseVolume)),
                    GazeFocusFactor:          ClampUnit  (BaseGaze    + w * (bGaze   - BaseGaze)),
                    BodyTensionFactor:        ClampUnit  (BaseBody    + w * (bBody   - BaseBody))));
            }
            roleTracks.Add(new AcpbrPerformanceRoleTrack(roleId, w, perBeat));
            coverage.Add(roleId);
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={render.MovieId}|beats={render.BeatCount}|roles={coverage.Count}",
            $"{Ns}/render-source={render.PacketHashBlake2bHex}",
            $"{Ns}/coverage={string.Join(",", coverage)}",
            $"{Ns}/closed-form|baseline+w*(physics-baseline) for 8 axes",
        };

        var draft = new AcpbrPerformanceDirectivePacket(
            Schema:                    AcpbrPerformanceDirectivePacket.SchemaTag,
            MovieId:                   render.MovieId,
            BeatCount:                 render.BeatCount,
            RoleTracks:                roleTracks,
            RoleCoverage:              coverage,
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

    public static bool Verify(AcpbrPerformanceDirectivePacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrPerformanceDirectivePacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 1) return false;
        if (p.RoleTracks is null || p.RoleTracks.Count == 0) return false;
        if (p.RoleCoverage is null || p.RoleCoverage.Count != p.RoleTracks.Count) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrPerformanceDirectivePacket.MinReasonTraceCount) return false;
        if (p.SourceRenderPacketHashHex?.Length != AcpbrPerformanceDirectivePacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length      != AcpbrPerformanceDirectivePacket.HashHexBytes) return false;

        for (int i = 0; i < p.RoleTracks.Count; i++)
        {
            var t = p.RoleTracks[i];
            if (t is null) return false;
            if (string.IsNullOrWhiteSpace(t.RoleId)) return false;
            if (t.RoleId != p.RoleCoverage[i]) return false;
            if (t.ReactivityWeight < 0.0 || t.ReactivityWeight > 1.0) return false;
            if (t.PerBeat is null || t.PerBeat.Count != p.BeatCount) return false;
            for (int b = 0; b < t.PerBeat.Count; b++)
            {
                var x = t.PerBeat[b];
                if (x is null) return false;
                if (x.RoleId != t.RoleId) return false;
                if (x.BeatId != b) return false;
                if (!In(x.BreathRateHz,             AcpbrPerformanceDirectivePacket.BreathLo, AcpbrPerformanceDirectivePacket.BreathHi)) return false;
                if (!In(x.SpeechPaceMultiplier,     AcpbrPerformanceDirectivePacket.PaceLo,   AcpbrPerformanceDirectivePacket.PaceHi))   return false;
                if (!In(x.PitchCentsShift,          AcpbrPerformanceDirectivePacket.PitchCentsLo, AcpbrPerformanceDirectivePacket.PitchCentsHi)) return false;
                if (!In(x.PitchRangeSemitones,      AcpbrPerformanceDirectivePacket.PitchRangeLo, AcpbrPerformanceDirectivePacket.PitchRangeHi)) return false;
                if (!In(x.MicroExpressionIntensity, AcpbrPerformanceDirectivePacket.MicroLo,  AcpbrPerformanceDirectivePacket.MicroHi))  return false;
                if (!In(x.VolumeDb,                 AcpbrPerformanceDirectivePacket.VolumeLo, AcpbrPerformanceDirectivePacket.VolumeHi)) return false;
                if (!In(x.GazeFocusFactor,          AcpbrPerformanceDirectivePacket.GazeLo,   AcpbrPerformanceDirectivePacket.GazeHi))   return false;
                if (!In(x.BodyTensionFactor,        AcpbrPerformanceDirectivePacket.BodyLo,   AcpbrPerformanceDirectivePacket.BodyHi))   return false;
            }
        }
        for (int i = 1; i < p.RoleCoverage.Count; i++)
            if (string.CompareOrdinal(p.RoleCoverage[i - 1], p.RoleCoverage[i]) >= 0) return false;

        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static bool In(double v, double lo, double hi) => v >= lo && v <= hi;
    private static double ClampBreath(double v) => Math.Clamp(v, AcpbrPerformanceDirectivePacket.BreathLo, AcpbrPerformanceDirectivePacket.BreathHi);
    private static double ClampPace  (double v) => Math.Clamp(v, AcpbrPerformanceDirectivePacket.PaceLo,   AcpbrPerformanceDirectivePacket.PaceHi);
    private static double ClampCents (double v) => Math.Clamp(v, AcpbrPerformanceDirectivePacket.PitchCentsLo, AcpbrPerformanceDirectivePacket.PitchCentsHi);
    private static double ClampRange (double v) => Math.Clamp(v, AcpbrPerformanceDirectivePacket.PitchRangeLo, AcpbrPerformanceDirectivePacket.PitchRangeHi);
    private static double ClampUnit  (double v) => Math.Clamp(v, 0.0, 1.0);
    private static double ClampVolume(double v) => Math.Clamp(v, AcpbrPerformanceDirectivePacket.VolumeLo, AcpbrPerformanceDirectivePacket.VolumeHi);

    private static byte[] Canonical(AcpbrPerformanceDirectivePacket p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   p.Schema);
            w.WriteString("movie",    p.MovieId);
            w.WriteNumber("beats",    p.BeatCount);
            w.WriteString("render",   p.SourceRenderPacketHashHex);
            w.WriteStartArray("roles");
            foreach (var t in p.RoleTracks)
            {
                w.WriteStartObject();
                w.WriteString("id", t.RoleId);
                w.WriteString("w",  t.ReactivityWeight.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteStartArray("beats");
                foreach (var x in t.PerBeat)
                {
                    w.WriteStartObject();
                    w.WriteNumber("b",  x.BeatId);
                    w.WriteString("br", x.BreathRateHz.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("pa", x.SpeechPaceMultiplier.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("pc", x.PitchCentsShift.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("pr", x.PitchRangeSemitones.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("mi", x.MicroExpressionIntensity.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("vo", x.VolumeDb.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("gz", x.GazeFocusFactor.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("bo", x.BodyTensionFactor.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("coverage");
            foreach (var c in p.RoleCoverage) w.WriteStringValue(c);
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
