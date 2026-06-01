// Phase A end-to-end smoke sample — runs A1+A2+A3+A4+A5 in one shot,
// writes every artefact to samples/phase-a-smoke/, prints frozen hashes.

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Runtime.Smoke.V1;

const string OutputRoot = "samples/phase-a-smoke";
Directory.CreateDirectory(OutputRoot);
var framesDir = Path.Combine(OutputRoot, "frames");
Directory.CreateDirectory(framesDir);

BigInteger D = 2753, E = 17, N = 3233;
const string JobId = "job_phase_a_smoke";
const string FixedUtcIso = "2026-05-12T12:00:00Z";
const string Text = "Brother this is the Phase A end to end smoke line for the lock plan.";

var opts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

var r = PhaseAEndToEndSmoke.Run(JobId, Text, FixedUtcIso, D, E, N);

if (!PhaseASmokeBundleSigner.Verify(r.Bundle, E, N))
{
    Console.Error.WriteLine("PhaseASmoke|bundle-verify-failed");
    Environment.Exit(2);
}

File.WriteAllText(Path.Combine(OutputRoot, "bundle.json"), JsonSerializer.Serialize(r.Bundle, opts));
File.WriteAllText(Path.Combine(OutputRoot, "asset-manifest.json"), JsonSerializer.Serialize(r.AssetManifest, opts));
File.WriteAllText(Path.Combine(OutputRoot, "speech.json"), JsonSerializer.Serialize(r.Speech, opts));
File.WriteAllBytes(Path.Combine(OutputRoot, "speech.pcm"), r.SpeechPcm);
File.WriteAllText(Path.Combine(OutputRoot, "lipsync.json"), JsonSerializer.Serialize(r.LipSync, opts));
File.WriteAllBytes(Path.Combine(OutputRoot, "lipsync.py"), r.LipSyncScriptBytes);
File.WriteAllText(Path.Combine(OutputRoot, "video.json"), JsonSerializer.Serialize(r.Video, opts));

// Write only the first + last frame to keep the sample small; full
// frame stream is reproducible by re-running the smoke.
File.WriteAllBytes(Path.Combine(framesDir, "frame_000000.pgm"), r.FrameBytes[0]);
File.WriteAllBytes(Path.Combine(framesDir, $"frame_{(r.FrameBytes.Length - 1):D6}.pgm"), r.FrameBytes[^1]);

// Frame-hashes index file (signed inside bundle via Merkle root).
using (var fw = new StreamWriter(Path.Combine(OutputRoot, "frame-hashes.txt")))
{
    for (int i = 0; i < r.FrameHashes.Length; i++)
        fw.WriteLine($"{i:D6} {r.FrameHashes[i]}");
}

Console.WriteLine($"SMOKE    bundleHash   = {r.Bundle.BundleHashBlake2b}");
Console.WriteLine($"SMOKE    seedHash     = {r.Bundle.SeedHashBlake2b}");
Console.WriteLine($"SMOKE    duration     = {r.Bundle.DurationSeconds}s @ {r.Bundle.FramesPerSecond} fps = {r.Bundle.FrameCount} frames");
Console.WriteLine($"SMOKE    framesMerkle = {r.Bundle.FramesMerkleRootBlake2b}");
Console.WriteLine($"A5 ASSET manifestHash = {r.Bundle.AssetLibraryManifestHash}");
Console.WriteLine($"A5 ASSET merkleRoot   = {r.Bundle.AssetLibraryMerkleRoot}");
Console.WriteLine($"A3 SPEECH clipHash    = {r.Bundle.SpeechClipHash}");
Console.WriteLine($"A3 SPEECH audioHash   = {r.Bundle.SpeechAudioBytesHash}");
Console.WriteLine($"A2 LIPSYN clipHash    = {r.Bundle.LipSyncClipHash}");
Console.WriteLine($"A4 VIDEO  artifact    = {r.Bundle.VideoArtifactHash}");
Console.WriteLine($"A4 VIDEO  container   = {r.Bundle.VideoContainerHash}");
Console.WriteLine($"A4 VIDEO  status      = {r.Bundle.VideoStatus}");
