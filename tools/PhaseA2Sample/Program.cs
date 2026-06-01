// Phase A2 sample — produces signed deterministic action clips and the
// Blender Python script for the canonical walk cycle. Used for the
// frozen sample hashes in samples/phase-a2/README.md.

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Runtime.Action.V1;

const string OutputRoot = "samples/phase-a2";
Directory.CreateDirectory(OutputRoot);

BigInteger D = 2753, E = 17, N = 3233;
const string JobId = "job_phase_a2_sample";

var rig = DefaultBipedRig.Build();

var idle    = ActionPrimitives.Idle(JobId, "idle-1",    rig, 24, D, E, N);
var walk    = ActionPrimitives.Walk(JobId, "walk-1",    rig, 48, D, E, N);
var wave    = ActionPrimitives.GestureWave(JobId, "wave-1",  rig, 24, D, E, N);
var point   = ActionPrimitives.GesturePoint(JobId, "point-1", rig, 24, D, E, N);
var env     = ActionPrimitives.SyntheticEnvelope(24, 3);
var lipsync = ActionPrimitives.LipSync(JobId, "lipsync-1", rig, env, D, E, N);
var composed = ActionComposer.Compose(JobId, "idle-then-walk", idle, walk, 8, D, E, N);
var script  = ActionScriptEmitter.Emit(walk, rig);
var scriptHash = ActionScriptEmitter.Hash(script);

var opts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

File.WriteAllText(Path.Combine(OutputRoot, "idle.json"),    JsonSerializer.Serialize(idle, opts));
File.WriteAllText(Path.Combine(OutputRoot, "walk.json"),    JsonSerializer.Serialize(walk, opts));
File.WriteAllText(Path.Combine(OutputRoot, "wave.json"),    JsonSerializer.Serialize(wave, opts));
File.WriteAllText(Path.Combine(OutputRoot, "point.json"),   JsonSerializer.Serialize(point, opts));
File.WriteAllText(Path.Combine(OutputRoot, "lipsync.json"), JsonSerializer.Serialize(lipsync, opts));
File.WriteAllText(Path.Combine(OutputRoot, "composed.json"),JsonSerializer.Serialize(composed, opts));
File.WriteAllBytes(Path.Combine(OutputRoot, "walk.py"), script);

bool ok =
    ActionClipSigner.Verify(idle,     E, N) &&
    ActionClipSigner.Verify(walk,     E, N) &&
    ActionClipSigner.Verify(wave,     E, N) &&
    ActionClipSigner.Verify(point,    E, N) &&
    ActionClipSigner.Verify(lipsync,  E, N) &&
    ActionClipSigner.Verify(composed, E, N);
if (!ok)
{
    Console.Error.WriteLine("PhaseA2Sample|verify-failed");
    Environment.Exit(2);
}

Console.WriteLine($"IDLE     hash={idle.ClipHashBlake2b}");
Console.WriteLine($"WALK     hash={walk.ClipHashBlake2b}");
Console.WriteLine($"WAVE     hash={wave.ClipHashBlake2b}");
Console.WriteLine($"POINT    hash={point.ClipHashBlake2b}");
Console.WriteLine($"LIPSYNC  hash={lipsync.ClipHashBlake2b}");
Console.WriteLine($"COMPOSED hash={composed.ClipHashBlake2b}");
Console.WriteLine($"WALK_PY  hash={scriptHash}");
