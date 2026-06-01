// Bharat Cinema OS · Tier 10.3 · Movie Delivery Manifest Composer.
// Top-level seal binding the entire ACPBR pipeline into one signed deliverable.
// Verifies every input packet AND every cross-packet hash linkage before sealing.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Movie.V5;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrMovieDeliveryManifestComposer
{
    public const string Ns = "cinema.acpbr.movie.delivery";

    public static AcpbrMovieDeliveryManifest Compose(
        MovieCompositionV5                v5,
        AcpbrRenderInstructionPacket      render,
        AcpbrLightingDirectivePacket      lighting,
        AcpbrWorldFogDirectivePacket      fog,
        AcpbrBeatSceneAssemblyPacket      scene,
        AcpbrBlenderEmitPacket            blender,
        AcpbrAudioScoreDirectivePacket    audio,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (v5       is null) throw new InvalidOperationException(Reason("v5-null"));
        if (render   is null) throw new InvalidOperationException(Reason("render-null"));
        if (lighting is null) throw new InvalidOperationException(Reason("lighting-null"));
        if (fog      is null) throw new InvalidOperationException(Reason("fog-null"));
        if (scene    is null) throw new InvalidOperationException(Reason("scene-null"));
        if (blender  is null) throw new InvalidOperationException(Reason("blender-null"));
        if (audio    is null) throw new InvalidOperationException(Reason("audio-null"));

        if (!MovieComposerV5.Verify(v5, eExp, n))
            throw new InvalidOperationException(Reason("v5-unverified"));
        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));
        if (!AcpbrLightingDirectiveComposer.Verify(lighting, eExp, n))
            throw new InvalidOperationException(Reason("lighting-unverified"));
        if (!AcpbrWorldFogDirectiveComposer.Verify(fog, eExp, n))
            throw new InvalidOperationException(Reason("fog-unverified"));
        if (!AcpbrBeatSceneAssembler.Verify(scene, eExp, n))
            throw new InvalidOperationException(Reason("scene-unverified"));
        if (!AcpbrBlenderEmitter.Verify(blender, eExp, n))
            throw new InvalidOperationException(Reason("blender-unverified"));
        if (!AcpbrAudioScoreDirectiveComposer.Verify(audio, eExp, n))
            throw new InvalidOperationException(Reason("audio-unverified"));

        // Movie-id alignment across the chain
        string mid = v5.MovieId;
        if (render.MovieId   != mid) throw new InvalidOperationException(Reason("movie-mismatch|render"));
        if (lighting.MovieId != mid) throw new InvalidOperationException(Reason("movie-mismatch|lighting"));
        if (fog.MovieId      != mid) throw new InvalidOperationException(Reason("movie-mismatch|fog"));
        if (scene.MovieId    != mid) throw new InvalidOperationException(Reason("movie-mismatch|scene"));
        if (blender.MovieId  != mid) throw new InvalidOperationException(Reason("movie-mismatch|blender"));
        if (audio.MovieId    != mid) throw new InvalidOperationException(Reason("movie-mismatch|audio"));

        long beats = render.BeatCount;
        if (lighting.BeatCount != beats) throw new InvalidOperationException(Reason("beats-mismatch|lighting"));
        if (fog.BeatCount      != beats) throw new InvalidOperationException(Reason("beats-mismatch|fog"));
        if (scene.BeatCount    != beats) throw new InvalidOperationException(Reason("beats-mismatch|scene"));
        if (blender.BeatCount  != beats) throw new InvalidOperationException(Reason("beats-mismatch|blender"));
        if (audio.BeatCount    != beats) throw new InvalidOperationException(Reason("beats-mismatch|audio"));

        // Cross-hash linkage (forge-resistant)
        if (lighting.SourceRenderPacketHashHex != render.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|lighting->render"));
        if (fog.SourceRenderPacketHashHex      != render.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|fog->render"));
        if (audio.SourceRenderPacketHashHex    != render.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|audio->render"));
        if (scene.SourceRenderPacketHashHex   != render.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|scene->render"));
        if (scene.SourceLightingPacketHashHex != lighting.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|scene->lighting"));
        if (scene.SourceFogPacketHashHex      != fog.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|scene->fog"));
        if (blender.SourceSceneAssemblyHashHex != scene.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|blender->scene"));

        var reasons = new List<string>
        {
            $"{Ns}/movie={mid}|beats={beats}",
            $"{Ns}/v5={v5.CompositionV5HashBlake2bHex}",
            $"{Ns}/render={render.PacketHashBlake2bHex}",
            $"{Ns}/scene={scene.PacketHashBlake2bHex}",
            $"{Ns}/audio={audio.PacketHashBlake2bHex}",
        };

        var draft = new AcpbrMovieDeliveryManifest(
            Schema:                   AcpbrMovieDeliveryManifest.SchemaTag,
            MovieId:                  mid,
            BeatCount:                beats,
            MovieV5HashHex:           v5.CompositionV5HashBlake2bHex,
            RenderPacketHashHex:      render.PacketHashBlake2bHex,
            LightingPacketHashHex:    lighting.PacketHashBlake2bHex,
            FogPacketHashHex:         fog.PacketHashBlake2bHex,
            BeatSceneAssemblyHashHex: scene.PacketHashBlake2bHex,
            BlenderEmitHashHex:       blender.PacketHashBlake2bHex,
            AudioScoreHashHex:        audio.PacketHashBlake2bHex,
            ReasonTrace:              reasons,
            ManifestHashBlake2bHex:   "",
            SignatureHex:             "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ManifestHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrMovieDeliveryManifest m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (m.Schema != AcpbrMovieDeliveryManifest.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(m.MovieId)) return false;
        if (m.BeatCount < 0) return false;
        if (m.ReasonTrace is null || m.ReasonTrace.Count < AcpbrMovieDeliveryManifest.MinReasonTraceCount) return false;
        string[] hashes =
        {
            m.MovieV5HashHex, m.RenderPacketHashHex, m.LightingPacketHashHex, m.FogPacketHashHex,
            m.BeatSceneAssemblyHashHex, m.BlenderEmitHashHex, m.AudioScoreHashHex, m.ManifestHashBlake2bHex,
        };
        foreach (var h in hashes)
            if (h?.Length != AcpbrMovieDeliveryManifest.HashHexBytes) return false;
        var draft = m with { ManifestHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(AcpbrMovieDeliveryManifest m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   m.Schema);
            w.WriteString("movie",    m.MovieId);
            w.WriteNumber("beats",    m.BeatCount);
            w.WriteString("v5",       m.MovieV5HashHex);
            w.WriteString("render",   m.RenderPacketHashHex);
            w.WriteString("lighting", m.LightingPacketHashHex);
            w.WriteString("fog",      m.FogPacketHashHex);
            w.WriteString("scene",    m.BeatSceneAssemblyHashHex);
            w.WriteString("blender",  m.BlenderEmitHashHex);
            w.WriteString("audio",    m.AudioScoreHashHex);
            w.WriteStartArray("reasons");
            foreach (var r in m.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
