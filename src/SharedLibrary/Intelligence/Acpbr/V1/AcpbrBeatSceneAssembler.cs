// Bharat Cinema OS · Tier 9.4 · BeatSceneAssembler.
// Welds the three downstream packets (render, lighting, fog) into one
// per-beat signed envelope. Fail-closed on every cross-packet
// hash/movie/beat mismatch.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrBeatSceneAssembler
{
    public const string Ns = "cinema.acpbr.beat.scene";

    public static AcpbrBeatSceneAssemblyPacket Assemble(
        AcpbrRenderInstructionPacket   render,
        AcpbrLightingDirectivePacket   lighting,
        AcpbrWorldFogDirectivePacket   fog,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (render   is null) throw new InvalidOperationException(Reason("render-null"));
        if (lighting is null) throw new InvalidOperationException(Reason("lighting-null"));
        if (fog      is null) throw new InvalidOperationException(Reason("fog-null"));

        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));
        if (!AcpbrLightingDirectiveComposer.Verify(lighting, eExp, n))
            throw new InvalidOperationException(Reason("lighting-unverified"));
        if (!AcpbrWorldFogDirectiveComposer.Verify(fog, eExp, n))
            throw new InvalidOperationException(Reason("fog-unverified"));

        if (lighting.SourceRenderPacketHashHex != render.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("lighting-source-mismatch"));
        if (fog.SourceRenderPacketHashHex      != render.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("fog-source-mismatch"));

        if (lighting.MovieId   != render.MovieId)   throw new InvalidOperationException(Reason("lighting-movie-mismatch"));
        if (fog.MovieId        != render.MovieId)   throw new InvalidOperationException(Reason("fog-movie-mismatch"));
        if (lighting.BeatCount != render.BeatCount) throw new InvalidOperationException(Reason("lighting-beats-mismatch"));
        if (fog.BeatCount      != render.BeatCount) throw new InvalidOperationException(Reason("fog-beats-mismatch"));

        var scenes = new List<AcpbrBeatScene>((int)render.BeatCount);
        for (int i = 0; i < render.BeatCount; i++)
        {
            var ri = render.Instructions[i];
            var li = lighting.Directives[i];
            var fi = fog.Directives[i];
            if (ri is null) throw new InvalidOperationException(Reason($"render-instruction-null|beat={i}"));
            if (li is null) throw new InvalidOperationException(Reason($"lighting-directive-null|beat={i}"));
            if (fi is null) throw new InvalidOperationException(Reason($"fog-directive-null|beat={i}"));
            if (ri.BeatId != i || li.BeatId != i || fi.BeatId != i)
                throw new InvalidOperationException(Reason($"beat-misalign|beat={i}"));
            scenes.Add(new AcpbrBeatScene(i, ri, li, fi));
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={render.MovieId}|beats={render.BeatCount}",
            $"{Ns}/render={render.PacketHashBlake2bHex}",
            $"{Ns}/lighting={lighting.PacketHashBlake2bHex}",
            $"{Ns}/fog={fog.PacketHashBlake2bHex}",
        };

        var draft = new AcpbrBeatSceneAssemblyPacket(
            Schema:                       AcpbrBeatSceneAssemblyPacket.SchemaTag,
            MovieId:                      render.MovieId,
            BeatCount:                    render.BeatCount,
            Scenes:                       scenes,
            ReasonTrace:                  reasons,
            SourceRenderPacketHashHex:    render.PacketHashBlake2bHex,
            SourceLightingPacketHashHex:  lighting.PacketHashBlake2bHex,
            SourceFogPacketHashHex:       fog.PacketHashBlake2bHex,
            PacketHashBlake2bHex:         "",
            SignatureHex:                 "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            PacketHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrBeatSceneAssemblyPacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrBeatSceneAssemblyPacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 0) return false;
        if (p.Scenes is null || p.Scenes.Count != p.BeatCount) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrBeatSceneAssemblyPacket.MinReasonTraceCount) return false;
        if (p.SourceRenderPacketHashHex?.Length   != AcpbrBeatSceneAssemblyPacket.HashHexBytes) return false;
        if (p.SourceLightingPacketHashHex?.Length != AcpbrBeatSceneAssemblyPacket.HashHexBytes) return false;
        if (p.SourceFogPacketHashHex?.Length      != AcpbrBeatSceneAssemblyPacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length        != AcpbrBeatSceneAssemblyPacket.HashHexBytes) return false;
        for (int i = 0; i < p.Scenes.Count; i++)
        {
            var s = p.Scenes[i];
            if (s is null) return false;
            if (s.BeatId != i) return false;
            if (s.Render is null || s.Lighting is null || s.Fog is null) return false;
            if (s.Render.BeatId != i || s.Lighting.BeatId != i || s.Fog.BeatId != i) return false;
        }
        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(AcpbrBeatSceneAssemblyPacket p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   p.Schema);
            w.WriteString("movie",    p.MovieId);
            w.WriteNumber("beats",    p.BeatCount);
            w.WriteString("render",   p.SourceRenderPacketHashHex);
            w.WriteString("lighting", p.SourceLightingPacketHashHex);
            w.WriteString("fog",      p.SourceFogPacketHashHex);
            w.WriteStartArray("scenes");
            foreach (var s in p.Scenes)
            {
                w.WriteStartObject();
                w.WriteNumber("beat",  s.BeatId);
                w.WriteNumber("r",     s.Render.BeatId);
                w.WriteNumber("l",     s.Lighting.BeatId);
                w.WriteNumber("f",     s.Fog.BeatId);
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
