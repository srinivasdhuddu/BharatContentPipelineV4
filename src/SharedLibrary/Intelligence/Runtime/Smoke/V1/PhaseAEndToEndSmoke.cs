// Phase A end-to-end smoke — orchestrator.
//
// Runs A1+A2+A3+A4+A5 once and returns a signed PhaseASmokeBundle plus
// the raw artefacts so a caller can write them to disk for the sample.
//
// Deterministic on (jobId, fixedUtcIso, charter triple). 5 seconds at
// 24 fps = 120 frames. Per-frame bytes are produced by the A1
// DeterministicPlaceholderFrame using the same script-hash + jobId
// pattern as BlenderRunner uses on its fallback path, with frame index
// folded in so frames are byte-distinguishable.
//
// Ns: cinema.rcos.runtime.smoke

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Runtime.Action.V1;
using SharedLibrary.Intelligence.Runtime.Asset.V1;
using SharedLibrary.Intelligence.Runtime.Bpy.V1;
using SharedLibrary.Intelligence.Runtime.Mux.V1;
using SharedLibrary.Intelligence.Runtime.Tts.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Smoke.V1;

public static class PhaseAEndToEndSmoke
{
    public const string Ns = "cinema.rcos.runtime.smoke";

    public const int DurationSeconds = 5;
    public const int FramesPerSecond = 24;
    public const int FrameWidth      = 1280;
    public const int FrameHeight     = 720;
    public const int FrameCount      = DurationSeconds * FramesPerSecond; // 120

    public sealed record Result(
        PhaseASmokeBundle Bundle,
        SpeechClip Speech,
        byte[] SpeechPcm,
        ActionClip LipSync,
        AssetLibraryManifest AssetManifest,
        ImmutableArray<string> FrameHashes,
        ImmutableArray<byte[]> FrameBytes,
        VideoArtifact Video,
        byte[] LipSyncScriptBytes);

    public static Result Run(
        string jobId,
        string text,
        string fixedUtcIso,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException($"{Ns}:job-id-empty", nameof(jobId));
        if (string.IsNullOrWhiteSpace(text))  throw new ArgumentException($"{Ns}:text-empty", nameof(text));
        if (string.IsNullOrWhiteSpace(fixedUtcIso)) throw new ArgumentException($"{Ns}:utc-empty", nameof(fixedUtcIso));

        // A5 — asset library.
        var library = SeedAssetLibrary.Build(fixedUtcIso, d, eExp, n);
        // Verify-or-throw the protagonist + battlefield so the smoke also exercises AssetLoader.
        _ = AssetLoader.Load(library.Manifest, library.Payloads, "char-protagonist", eExp, n);
        _ = AssetLoader.Load(library.Manifest, library.Payloads, "env-battlefield", eExp, n);

        // A3 — speech (clip + raw PCM).
        var (speech, pcm) = PiperRunner.SynthesiseWithPcm(
            jobId, "speech-1", text,
            voiceName: "en_US-amy-low", languageTag: "en-US",
            fixedUtcIso: fixedUtcIso,
            d: d, eExp: eExp, n: n);

        // A2 — lipsync ActionClip via the A3 bridge, then Blender script bytes.
        var rig = DefaultBipedRig.Build();
        var lipsync = SpeechToLipSyncBridge.BuildLipSync(speech, rig, "lipsync-1", d, eExp, n);
        var scriptBytes = ActionScriptEmitter.Emit(lipsync, rig);
        var scriptHashHex = Convert.ToHexString(Blake2bHash.Hash(scriptBytes, 32).Digest);

        // A1 — 120 deterministic frames, each seeded by (scriptHash, jobId, frameIndex).
        var frameBytes = ImmutableArray.CreateBuilder<byte[]>(FrameCount);
        var frameHashes = ImmutableArray.CreateBuilder<string>(FrameCount);
        for (int i = 0; i < FrameCount; i++)
        {
            // Fold the frame index into the seed string so each frame is unique
            // yet deterministic for the smoke. The on-disk image format is the
            // same Netpbm-P5 PGM produced by A1's placeholder.
            var perFrameJobId = $"{jobId}#frame={i.ToString("D6", CultureInfo.InvariantCulture)}";
            var bytes = DeterministicPlaceholderFrame.Build(scriptHashHex, perFrameJobId, FrameWidth, FrameHeight);
            frameBytes.Add(bytes);
            frameHashes.Add(Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest));
        }
        var framesImmutable = frameBytes.MoveToImmutable();
        var frameHashesImmutable = frameHashes.MoveToImmutable();

        var framesMerkle = ComputeFramesMerkle(frameHashesImmutable);

        // A4 — mux the 120 frames + the A3 PCM into a signed VideoArtifact.
        var video = FfmpegMuxer.Mux(
            jobId, "video-1",
            framePngBytes: framesImmutable,
            pcm16LeMono: pcm,
            framesPerSecond: FramesPerSecond,
            frameWidth: FrameWidth, frameHeight: FrameHeight,
            sampleRateHz: speech.SampleRateHz,
            fixedUtcIso: fixedUtcIso,
            d: d, eExp: eExp, n: n);

        // Cross-bind: bundle seed echoes every leg's primary hash.
        var seed = Encoding.UTF8.GetBytes(
            $"{Ns}:smoke|{jobId}|{fixedUtcIso}|fps={FramesPerSecond}|dur={DurationSeconds}|" +
            $"asset={library.Manifest.AssetsMerkleRootBlake2b}|" +
            $"speech={speech.ClipHashBlake2b}|" +
            $"lipsync={lipsync.ClipHashBlake2b}|" +
            $"frames={framesMerkle}|" +
            $"video={video.ArtifactHashBlake2b}");
        var seedHash = Convert.ToHexString(Blake2bHash.Hash(seed, 32).Digest);

        var unsigned = new PhaseASmokeBundle(
            Schema: PhaseASmokeBundle.SchemaTag,
            JobId: jobId,
            ProducedAtUtcIso: fixedUtcIso,

            AssetLibraryManifestHash: library.Manifest.ManifestHashBlake2b,
            AssetLibraryMerkleRoot:   library.Manifest.AssetsMerkleRootBlake2b,
            AssetLibraryAssetCount:   library.Manifest.AssetCount,

            SpeechClipHash:       speech.ClipHashBlake2b,
            SpeechAudioBytesHash: speech.AudioBytesHashBlake2b,
            SpeechSampleCount:    speech.SampleCount,
            SpeechSampleRateHz:   speech.SampleRateHz,

            LipSyncClipHash:  lipsync.ClipHashBlake2b,
            LipSyncFrameCount: lipsync.FrameCount,

            FramesMerkleRootBlake2b: framesMerkle,
            FrameCount: FrameCount,
            FramesPerSecond: FramesPerSecond,
            FrameWidth:  FrameWidth,
            FrameHeight: FrameHeight,
            DurationSeconds: DurationSeconds,

            VideoArtifactHash:        video.ArtifactHashBlake2b,
            VideoContainerHash:       video.ContainerBytesHashBlake2b,
            VideoContainerByteLength: video.ContainerByteLength,
            VideoStatus:              video.Status.ToString(),

            SeedHashBlake2b: seedHash,
            BundleHashBlake2b: "", SignatureHex: "");

        var signed = PhaseASmokeBundleSigner.Sign(unsigned, d, eExp, n);

        return new Result(
            Bundle: signed,
            Speech: speech, SpeechPcm: pcm,
            LipSync: lipsync,
            AssetManifest: library.Manifest,
            FrameHashes: frameHashesImmutable,
            FrameBytes: framesImmutable,
            Video: video,
            LipSyncScriptBytes: scriptBytes);
    }

    /// <summary>
    /// Stable Merkle: concat each frame's hex hash in declared order with
    /// a "|" separator, hash the joined UTF-8 bytes. Same pattern as
    /// AssetLibraryManifestSigner.ComputeMerkleRoot — order is part of the bind.
    /// </summary>
    public static string ComputeFramesMerkle(ImmutableArray<string> frameHashes)
    {
        if (frameHashes.IsDefaultOrEmpty) throw new InvalidOperationException($"{Ns}|frames-empty");
        var sb = new StringBuilder();
        foreach (var h in frameHashes) sb.Append(h).Append('|');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }
}
