// Phase A3 sample — synthesises a signed SpeechClip (placeholder PCM on
// this host since Piper is absent), bridges it to a signed LipSync
// ActionClip, emits the Blender Python and runs it through BlenderRunner.

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Runtime.Action.V1;
using SharedLibrary.Intelligence.Runtime.Bpy.V1;
using SharedLibrary.Intelligence.Runtime.Tts.V1;

const string OutputRoot = "samples/phase-a3";
Directory.CreateDirectory(OutputRoot);

BigInteger D = 2753, E = 17, N = 3233;
const string JobId = "job_phase_a3_sample";
const string FixedUtcIso = "2026-05-12T12:00:00Z";
const string Text = "Brother, this is the Phase A three speech line for the lock plan.";

var opts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

var (speech, pcm) = PiperRunner.SynthesiseWithPcm(
    JobId, "speech-1", Text,
    voiceName: "en_US-amy-low", languageTag: "en-US",
    fixedUtcIso: FixedUtcIso,
    d: D, eExp: E, n: N);

File.WriteAllText(Path.Combine(OutputRoot, "speech.json"), JsonSerializer.Serialize(speech, opts));
File.WriteAllBytes(Path.Combine(OutputRoot, "speech.pcm"), pcm);

var rig = DefaultBipedRig.Build();
var lip = SpeechToLipSyncBridge.BuildLipSync(speech, rig, "lipsync-1", D, E, N);
File.WriteAllText(Path.Combine(OutputRoot, "lipsync.json"), JsonSerializer.Serialize(lip, opts));

var script = ActionScriptEmitter.Emit(lip, rig);
File.WriteAllBytes(Path.Combine(OutputRoot, "lipsync.py"), script);
var scriptHash = ActionScriptEmitter.Hash(script);

var artifact = BlenderRunner.Render(JobId, script, FixedUtcIso, D, E, N);
File.WriteAllText(Path.Combine(OutputRoot, "render.json"), JsonSerializer.Serialize(artifact, opts));

bool ok =
    SpeechClipSigner.Verify(speech, E, N) &&
    ActionClipSigner.Verify(lip, E, N) &&
    RenderedArtifactSigner.Verify(artifact, E, N);
if (!ok)
{
    Console.Error.WriteLine("PhaseA3Sample|verify-failed");
    Environment.Exit(2);
}

Console.WriteLine($"SPEECH   status={speech.Status}");
Console.WriteLine($"SPEECH   hash={speech.ClipHashBlake2b}");
Console.WriteLine($"SPEECH   audioHash={speech.AudioBytesHashBlake2b}");
Console.WriteLine($"SPEECH   frames={speech.FrameCount}  durationMs={speech.DurationMillis}");
Console.WriteLine($"LIPSYNC  hash={lip.ClipHashBlake2b}");
Console.WriteLine($"LIPSYNC_PY hash={scriptHash}");
Console.WriteLine($"RENDER   status={artifact.Status}");
Console.WriteLine($"RENDER   hash={artifact.ArtifactHashBlake2b}");
