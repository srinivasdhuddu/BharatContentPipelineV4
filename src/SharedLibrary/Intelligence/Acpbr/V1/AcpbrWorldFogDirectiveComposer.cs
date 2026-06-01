// Bharat Cinema OS · Tier 9.3 · ACPBR World Fog Directive Composer.
// Closed-form: signed AcpbrRenderInstructionPacket → signed
// AcpbrWorldFogDirectivePacket. Volumetric atmosphere modulated by physics:
//   density = clamp((1 - sanctity_proxy) * chaos_proxy * 0.025, [0, 0.025])
//     where sanctity_proxy = clamp(bloom/2,[0,1]), chaos_proxy = clamp(shake/0.5,[0,1]).
//   Fog color shifts cool on negative warmth, warm on positive warmth.
// Mode tag derived from density bucket.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrWorldFogDirectiveComposer
{
    public const string Ns = "cinema.acpbr.world.fog";

    public static AcpbrWorldFogDirectivePacket Compose(
        AcpbrRenderInstructionPacket render,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (render is null) throw new InvalidOperationException(Reason("render-null"));
        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));

        var directives = new List<AcpbrWorldFogDirective>((int)render.BeatCount);
        for (int i = 0; i < render.BeatCount; i++)
        {
            var ins = render.Instructions[i];
            if (ins is null) throw new InvalidOperationException(Reason($"instruction-null|beat={i}"));
            if (ins.BeatId != i) throw new InvalidOperationException(Reason($"beat-misalign|beat={i}"));

            double sanctityProxy = Math.Clamp(ins.BloomStrength / 2.0, 0.0, 1.0);
            double chaosProxy    = Math.Clamp(ins.CameraShakeAmplitude / 0.5, 0.0, 1.0);
            double density = Math.Clamp((1.0 - sanctityProxy) * chaosProxy * AcpbrWorldFogDirectivePacket.DensityMax,
                                        AcpbrWorldFogDirectivePacket.DensityMin,
                                        AcpbrWorldFogDirectivePacket.DensityMax);

            double warm = ins.WorldAmbientWarmth; // [-1, 1]
            double r = Clamp01(0.70 + 0.20 * warm);
            double g = Clamp01(0.72 + 0.05 * warm);
            double b = Clamp01(0.80 - 0.20 * warm);

            directives.Add(new AcpbrWorldFogDirective(
                BeatId: i, Density: density, Red: r, Green: g, Blue: b,
                Mode: AcpbrWorldFogDirectivePacket.ModeFor(density)));
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={render.MovieId}|beats={render.BeatCount}",
            $"{Ns}/render={render.PacketHashBlake2bHex}",
            $"{Ns}/density=closed-form|kernel=(1-sanctity)*chaos*0.025",
            $"{Ns}/mode-buckets=off<{AcpbrWorldFogDirectivePacket.ModeHazeMin}|haze<{AcpbrWorldFogDirectivePacket.ModeSoftMin}|soft<{AcpbrWorldFogDirectivePacket.ModeHeavyMin}|heavy>=...",
        };

        var draft = new AcpbrWorldFogDirectivePacket(
            Schema:                    AcpbrWorldFogDirectivePacket.SchemaTag,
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

    public static bool Verify(AcpbrWorldFogDirectivePacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrWorldFogDirectivePacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 0) return false;
        if (p.Directives is null || p.Directives.Count != p.BeatCount) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrWorldFogDirectivePacket.MinReasonTraceCount) return false;
        if (p.SourceRenderPacketHashHex?.Length != AcpbrWorldFogDirectivePacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length      != AcpbrWorldFogDirectivePacket.HashHexBytes) return false;
        for (int i = 0; i < p.Directives.Count; i++)
        {
            var dr = p.Directives[i];
            if (dr is null) return false;
            if (dr.BeatId != i) return false;
            if (dr.Density < AcpbrWorldFogDirectivePacket.DensityMin || dr.Density > AcpbrWorldFogDirectivePacket.DensityMax) return false;
            if (dr.Red < 0.0 || dr.Red > 1.0 || dr.Green < 0.0 || dr.Green > 1.0 || dr.Blue < 0.0 || dr.Blue > 1.0) return false;
            if (!string.Equals(dr.Mode, AcpbrWorldFogDirectivePacket.ModeFor(dr.Density), StringComparison.Ordinal)) return false;
        }
        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static double Clamp01(double v) => Math.Clamp(v, 0.0, 1.0);

    private static byte[] Canonical(AcpbrWorldFogDirectivePacket p)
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
                w.WriteString("dens",   dr.Density.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("r",      dr.Red.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("g",      dr.Green.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("b",      dr.Blue.ToString("F17", CultureInfo.InvariantCulture));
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
