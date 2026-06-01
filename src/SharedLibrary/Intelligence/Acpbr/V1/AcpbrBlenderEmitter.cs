// Bharat Cinema OS · Tier 10.1 · Blender Script Emitter.
// Closed-form text emitter. Per beat we produce a deterministic Python
// snippet that:
//   - sets eevee samples + bloom strength
//   - configures 3-point lighting per the lighting directive
//   - configures world fog density + color per the fog directive
//   - records camera shake amplitude + dolly pull factor for the runner
// No bpy calls happen here. Script is just text — Blender side will
// consume it later in the Stage-2 master epic.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrBlenderEmitter
{
    public const string Ns = "cinema.acpbr.blender.emit";

    public static AcpbrBlenderEmitPacket Emit(
        AcpbrBeatSceneAssemblyPacket scene,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (scene is null) throw new InvalidOperationException(Reason("scene-null"));
        if (!AcpbrBeatSceneAssembler.Verify(scene, eExp, n))
            throw new InvalidOperationException(Reason("scene-unverified"));

        var scripts = new List<AcpbrBlenderBeatScript>((int)scene.BeatCount);
        for (int i = 0; i < scene.BeatCount; i++)
        {
            var s = scene.Scenes[i];
            scripts.Add(new AcpbrBlenderBeatScript(i, RenderPython(scene.MovieId, s)));
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={scene.MovieId}|beats={scene.BeatCount}",
            $"{Ns}/scene={scene.PacketHashBlake2bHex}",
            $"{Ns}/stage=1-no-pixels|consumer=blender-headless",
        };

        var draft = new AcpbrBlenderEmitPacket(
            Schema:                     AcpbrBlenderEmitPacket.SchemaTag,
            MovieId:                    scene.MovieId,
            BeatCount:                  scene.BeatCount,
            Scripts:                    scripts,
            ReasonTrace:                reasons,
            SourceSceneAssemblyHashHex: scene.PacketHashBlake2bHex,
            PacketHashBlake2bHex:       "",
            SignatureHex:               "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            PacketHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrBlenderEmitPacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrBlenderEmitPacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 0) return false;
        if (p.Scripts is null || p.Scripts.Count != p.BeatCount) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrBlenderEmitPacket.MinReasonTraceCount) return false;
        if (p.SourceSceneAssemblyHashHex?.Length != AcpbrBlenderEmitPacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length       != AcpbrBlenderEmitPacket.HashHexBytes) return false;
        for (int i = 0; i < p.Scripts.Count; i++)
        {
            var s = p.Scripts[i];
            if (s is null) return false;
            if (s.BeatId != i) return false;
            if (string.IsNullOrEmpty(s.PythonText)) return false;
        }
        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static string RenderPython(string movieId, AcpbrBeatScene s)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb  = new StringBuilder(2048);
        sb.Append("# cinema-os beat script | movie=").Append(movieId).Append(" beat=").Append(s.BeatId).Append('\n');
        sb.Append("# stage=1 (no-pixels) | schema=").Append(AcpbrBlenderEmitPacket.SchemaTag).Append('\n');
        sb.Append("import bpy\n");
        sb.Append("scene = bpy.context.scene\n");
        sb.Append("scene.render.engine = 'BLENDER_EEVEE_NEXT'\n");
        sb.Append("scene.eevee.taa_render_samples = 64\n");
        // Render knobs
        sb.Append("# render-knobs\n");
        sb.Append("FRAME_DUR_MUL = ").Append(s.Render.FrameDurationMultiplier.ToString("F6", inv)).Append('\n');
        sb.Append("BLOOM_STRENGTH = ").Append(s.Render.BloomStrength.ToString("F6", inv)).Append('\n');
        sb.Append("WORLD_AMBIENT_WARMTH = ").Append(s.Render.WorldAmbientWarmth.ToString("F6", inv)).Append('\n');
        sb.Append("CAMERA_SHAKE = ").Append(s.Render.CameraShakeAmplitude.ToString("F6", inv)).Append('\n');
        sb.Append("CAMERA_DOLLY_PULL = ").Append(s.Render.CameraDollyPullFactor.ToString("F6", inv)).Append('\n');
        sb.Append("SUBJECT_SCALE_PULSE = ").Append(s.Render.SubjectScalePulseFactor.ToString("F6", inv)).Append('\n');
        sb.Append("PRIMARY_ACTION = '").Append(s.Render.PrimaryAction).Append("'\n");
        // Lighting
        sb.Append("# lighting (KEY,FILL,RIM)\n");
        for (int k = 0; k < s.Lighting.Channels.Count; k++)
        {
            var c = s.Lighting.Channels[k];
            sb.Append("LIGHT_").Append(c.Role.ToUpperInvariant())
              .Append(" = dict(role='").Append(c.Role)
              .Append("', strength=").Append(c.Strength.ToString("F6", inv))
              .Append(", rgb=(").Append(c.Red.ToString("F6", inv)).Append(',')
                                .Append(c.Green.ToString("F6", inv)).Append(',')
                                .Append(c.Blue.ToString("F6", inv)).Append(')')
              .Append(", size=").Append(c.SizeScale.ToString("F6", inv))
              .Append(")\n");
        }
        sb.Append("COLOR_TEMP_BIAS = ").Append(s.Lighting.ColorTempBias.ToString("F6", inv)).Append('\n');
        // Fog
        sb.Append("# fog\n");
        sb.Append("FOG_DENSITY = ").Append(s.Fog.Density.ToString("F6", inv)).Append('\n');
        sb.Append("FOG_RGB = (").Append(s.Fog.Red.ToString("F6", inv)).Append(',')
                                .Append(s.Fog.Green.ToString("F6", inv)).Append(',')
                                .Append(s.Fog.Blue.ToString("F6", inv)).Append(")\n");
        sb.Append("FOG_MODE = '").Append(s.Fog.Mode).Append("'\n");
        sb.Append("# end-beat\n");
        return sb.ToString();
    }

    private static byte[] Canonical(AcpbrBlenderEmitPacket p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", p.Schema);
            w.WriteString("movie",  p.MovieId);
            w.WriteNumber("beats",  p.BeatCount);
            w.WriteString("scene",  p.SourceSceneAssemblyHashHex);
            w.WriteStartArray("scripts");
            foreach (var s in p.Scripts)
            {
                w.WriteStartObject();
                w.WriteNumber("beat", s.BeatId);
                w.WriteString("py",   s.PythonText);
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
