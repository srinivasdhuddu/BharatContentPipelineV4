// Phase A4 sample — wires A3 (signed speech + PCM) into A4 (signed
// VideoArtifact via FfmpegMuxer). Frames are deterministic synthetic
// blobs (8 bytes per frame) so the sample is reproducible on any host
// regardless of Blender/ffmpeg availability. When ffmpeg is present it
// will try the real mux; on synthetic frames it falls back to the
// tagged placeholder container. Either path is signed.

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Runtime.Mux.V1;
using SharedLibrary.Intelligence.Runtime.Tts.V1;

const string OutputRoot = "samples/phase-a4";
Directory.CreateDirectory(OutputRoot);

BigInteger D = 2753, E = 17, N = 3233;
const string JobId = "job_phase_a4_sample";
const string FixedUtcIso = "2026-05-12T12:00:00Z";
const string Text = "Brother, this is the Phase A four end to end line for the lock plan.";

var opts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

// 1. A3: signed speech + raw PCM bytes.
var (speech, pcm) = PiperRunner.SynthesiseWithPcm(
    JobId, "speech-1", Text,
    voiceName: "en_US-amy-low", languageTag: "en-US",
    fixedUtcIso: FixedUtcIso,
    d: D, eExp: E, n: N);
File.WriteAllText(Path.Combine(OutputRoot, "speech.json"), JsonSerializer.Serialize(speech, opts));
File.WriteAllBytes(Path.Combine(OutputRoot, "speech.pcm"), pcm);

// 2. Build 24 deterministic synthetic frames (1 second of video at 24 fps).
const int Fps = 24;
const int W = 1280, H = 720;
const int FrameCount = 24;
var frames = new List<byte[]>(FrameCount);
for (int i = 0; i < FrameCount; i++)
{
    var b = new byte[8];
    for (int k = 0; k < 8; k++) b[k] = (byte)((i * 31 + k * 7 + JobId.Length) & 0xFF);
    frames.Add(b);
}

// 3. A4: mux frames + PCM into a signed VideoArtifact.
var workDir = Path.Combine(OutputRoot, ".work");
Directory.CreateDirectory(workDir);
var video = FfmpegMuxer.Mux(
    JobId, "video-1", frames, pcm,
    framesPerSecond: Fps, frameWidth: W, frameHeight: H,
    sampleRateHz: speech.SampleRateHz,
    fixedUtcIso: FixedUtcIso, d: D, eExp: E, n: N,
    workDir: workDir);

File.WriteAllText(Path.Combine(OutputRoot, "video.json"), JsonSerializer.Serialize(video, opts));

// Verify signatures both legs.
bool ok =
    SpeechClipSigner.Verify(speech, E, N) &&
    VideoArtifactSigner.Verify(video, E, N);
if (!ok)
{
    Console.Error.WriteLine("PhaseA4Sample|verify-failed");
    Environment.Exit(2);
}

Console.WriteLine($"SPEECH   status={speech.Status}");
Console.WriteLine($"SPEECH   audioHash={speech.AudioBytesHashBlake2b}");
Console.WriteLine($"SPEECH   samples={speech.SampleCount}  durationMs={speech.DurationMillis}");
Console.WriteLine($"VIDEO    status={video.Status}");
Console.WriteLine($"VIDEO    ffmpeg={video.FfmpegVersionLine}");
Console.WriteLine($"VIDEO    frames={video.FrameCount}  fps={video.FramesPerSecond}  durationMs={video.DurationMillis}");
Console.WriteLine($"VIDEO    containerBytes={video.ContainerByteLength}");
Console.WriteLine($"VIDEO    containerHash={video.ContainerBytesHashBlake2b}");
Console.WriteLine($"VIDEO    audioHash={video.AudioBytesHashBlake2b}");
Console.WriteLine($"VIDEO    artifactHash={video.ArtifactHashBlake2b}");
