// Bharat Cinema OS · Tier 9.2 · ACPBR Lighting Directive Composer.
// Closed-form: signed AcpbrRenderInstructionPacket -> signed AcpbrLightingDirectivePacket.
// Per-beat 3-point lighting modulation (matches the locked hero-shot pattern):
//
//   KEY  SUN warm  (1.00, 0.92, 0.78), strength = 4.0 * (1 + 0.5*bloom)
//                  Color shifts toward red on positive warmth (devotional).
//   FILL SUN cool  (0.78, 0.86, 1.00), strength = 1.5
//                  Color shifts toward blue on negative warmth (terror).
//   RIM  AREA      (1.00, 0.85, 0.70),
//                  strength = 8000 * (1 + 0.5*bloom),
//                  sizeScale = 1.2 * (1 + 0.3*shake)
//                  (chaos jitters the rim source size to break clean silhouette).
//
// ColorTempBias = WorldAmbientWarmth (mirrored, downstream-consumable hint).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrLightingDirectiveComposer
{
    public const string Ns = "cinema.acpbr.lighting.directive";

    public static AcpbrLightingDirectivePacket Compose(
        AcpbrRenderInstructionPacket render,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (render is null) throw new InvalidOperationException(Reason("render-null"));
        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));

        var directives = new List<AcpbrLightingDirective>((int)render.BeatCount);
        for (int i = 0; i < render.BeatCount; i++)
        {
            var ins = render.Instructions[i];
            if (ins is null) throw new InvalidOperationException(Reason($"instruction-null|beat={i}"));
            if (ins.BeatId != i) throw new InvalidOperationException(Reason($"beat-misalign|beat={i}"));

            double bloom = ins.BloomStrength;        // [0, 2.0]
            double shake = ins.CameraShakeAmplitude; // [0, 0.5]
            double warm  = ins.WorldAmbientWarmth;   // [-1, 1]

            // KEY — warm baseline; shift toward red as warmth rises.
            double keyR = Clamp01(1.00 + 0.05 * warm);
            double keyG = Clamp01(0.92 - 0.05 * Math.Max(0.0, warm));
            double keyB = Clamp01(0.78 - 0.10 * Math.Max(0.0, warm));
            var key = new AcpbrLightChannel(
                Role: "key", Strength: AcpbrLightingDirectivePacket.KeyBaseStrength * (1.0 + 0.5 * bloom * 0.5),
                Red: keyR, Green: keyG, Blue: keyB, SizeScale: 1.0);

            // FILL — cool baseline; shift toward blue as warmth drops below 0.
            double coolPull = Math.Max(0.0, -warm);
            double fillR = Clamp01(0.78 - 0.10 * coolPull);
            double fillG = Clamp01(0.86 - 0.05 * coolPull);
            double fillB = Clamp01(1.00 + 0.05 * coolPull);
            var fill = new AcpbrLightChannel(
                Role: "fill", Strength: AcpbrLightingDirectivePacket.FillBaseStrength,
                Red: fillR, Green: fillG, Blue: fillB, SizeScale: 1.0);

            // RIM — strength scales with bloom; size jitters with chaos.
            var rim = new AcpbrLightChannel(
                Role: "rim",
                Strength: AcpbrLightingDirectivePacket.RimBaseStrength * (1.0 + 0.5 * bloom * 0.5),
                Red: 1.00, Green: 0.85, Blue: 0.70,
                SizeScale: AcpbrLightingDirectivePacket.RimBaseSize * (1.0 + 0.3 * shake));

            directives.Add(new AcpbrLightingDirective(
                BeatId: i, Channels: new[] { key, fill, rim }, ColorTempBias: warm));
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={render.MovieId}|beats={render.BeatCount}",
            $"{Ns}/render={render.PacketHashBlake2bHex}",
            $"{Ns}/pattern=3-point|key=sun-warm|fill=sun-cool|rim=area-back-top",
            $"{Ns}/translation=closed-form|deterministic=true",
        };

        var draft = new AcpbrLightingDirectivePacket(
            Schema:                    AcpbrLightingDirectivePacket.SchemaTag,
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

    public static bool Verify(AcpbrLightingDirectivePacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrLightingDirectivePacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 0) return false;
        if (p.Directives is null || p.Directives.Count != p.BeatCount) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrLightingDirectivePacket.MinReasonTraceCount) return false;
        if (p.SourceRenderPacketHashHex?.Length != AcpbrLightingDirectivePacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length      != AcpbrLightingDirectivePacket.HashHexBytes) return false;
        for (int i = 0; i < p.Directives.Count; i++)
        {
            var dr = p.Directives[i];
            if (dr is null) return false;
            if (dr.BeatId != i) return false;
            if (dr.Channels is null || dr.Channels.Count != AcpbrLightingDirectivePacket.ChannelCount) return false;
            for (int j = 0; j < dr.Channels.Count; j++)
            {
                var ch = dr.Channels[j];
                if (ch is null) return false;
                if (!string.Equals(ch.Role, AcpbrLightingDirectivePacket.CanonicalRoles[j], StringComparison.Ordinal)) return false;
                if (ch.Strength < 0.0) return false;
                if (ch.Red < 0.0 || ch.Red > 1.0) return false;
                if (ch.Green < 0.0 || ch.Green > 1.0) return false;
                if (ch.Blue < 0.0 || ch.Blue > 1.0) return false;
                if (ch.SizeScale <= 0.0) return false;
            }
            if (dr.ColorTempBias < -1.0 || dr.ColorTempBias > 1.0) return false;
        }
        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static double Clamp01(double v) => Math.Clamp(v, 0.0, 1.0);

    private static byte[] Canonical(AcpbrLightingDirectivePacket p)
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
                w.WriteNumber("beat", dr.BeatId);
                w.WriteString("temp", dr.ColorTempBias.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteStartArray("channels");
                foreach (var ch in dr.Channels)
                {
                    w.WriteStartObject();
                    w.WriteString("role",  ch.Role);
                    w.WriteString("str",   ch.Strength.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("r",     ch.Red.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("g",     ch.Green.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("b",     ch.Blue.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteString("size",  ch.SizeScale.ToString("F17", CultureInfo.InvariantCulture));
                    w.WriteEndObject();
                }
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
