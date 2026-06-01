// KAN-362 — MultiPassCompileSample
//
// Runs the deterministic multi-pass cinematic compiler against a real
// Bharat scene fixture (Krishna teaching Arjuna at Kurukshetra) and
// writes three real artefacts to disk:
//
//   samples/kan-362/scene-001.script-ir.json
//   samples/kan-362/scene-001.performance-ir.json
//   samples/kan-362/receipts/scene-001.receipt.json
//
// This is the per-commit artefact bar locked in this session: every
// epic ships a watchable / verifiable artefact, not just code.

using System.Collections.Immutable;
using System.Text.Json;
using SharedLibrary.Narrative.Compiler;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Receipts;

const string OutputRoot = "samples/kan-362";
Directory.CreateDirectory(OutputRoot);
Directory.CreateDirectory(Path.Combine(OutputRoot, "receipts"));

var scene = new SceneIntel(
    Id: "scene_001_kurukshetra_teaching",
    Title: "Krishna Teaches Arjuna on the Battlefield",
    DurationSeconds: 32,
    Phase: NarrativePhase.RisingConflict,
    Emotion: "reverent",
    Characters: ImmutableArray.Create("krishna", "arjuna"),
    RawScriptText:
        "The two armies stand silent across the field of Kurukshetra. " +
        "Arjuna lowers his bow. " +
        "\"I cannot fight them, Krishna. They are my own.\" " +
        "Krishna meets his eyes, unhurried, kind. " +
        "\"You grieve for those who need no grief. The wise mourn neither the living nor the dead.\" " +
        "The wind drops. The conch falls silent.",
    NarrativeNodeId: "node_001");

var styleProfile = StyleProfileLoader.LoadEmbedded(StyleProfileLoader.IndianEpicDrama);

var request = new MultiPassCompileRequest(
    JobId: "job_kan_362_scene_001",
    PlanId: "plan_kan_362",
    Scene: scene,
    StyleProfile: styleProfile,
    Seed: 20260504L);

// Fixed UTC stamp (charter rule #10) for byte-deterministic fixtures.
const string FixedUtcIso = "2026-05-04T12:00:00Z";
const long FixedDurationMs = 7L;

var result = MultiPassCinematicCompiler.Instance.Compile(request, FixedUtcIso, FixedDurationMs);

var jsonOpts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
};
jsonOpts.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase));

// 1. Script IR fixture (the input).
File.WriteAllText(
    Path.Combine(OutputRoot, "scene-001.script-ir.json"),
    JsonSerializer.Serialize(scene, jsonOpts));

// 2. Performance IR (the compiler output).
File.WriteAllText(
    Path.Combine(OutputRoot, "scene-001.performance-ir.json"),
    JsonSerializer.Serialize(result, jsonOpts));

// 3. Signed CompilerPerformanceReceipt (the trust artefact).
var receipt = new CompilerPerformanceReceipt(
    Schema: CompilerPerformanceReceiptSigner.Schema,
    JobId: result.JobId,
    PlanId: result.PlanId,
    SceneId: result.SceneId,
    StyleProfileName: result.StyleProfileName,
    Seed: result.Seed,
    BeatCount: result.Beats.Count,
    ShotCount: result.Shots.Count,
    TotalDurationSeconds: result.TotalDurationSeconds,
    CompiledAtUtcIso: result.CompiledAtUtcIso,
    DurationMs: result.DurationMs,
    Passes: result.PassFingerprints
        .Select(p => new CompilerPassFingerprint(
            PassName: p.PassName,
            Order: p.Order,
            InputCount: p.InputCount,
            OutputCount: p.OutputCount,
            OutputDigestBlake2bHex: p.OutputDigestBlake2bHex,
            Reason: p.Reason))
        .ToList(),
    ContentHashBlake2b: "",
    SignatureHex: "");

var signed = CompilerPerformanceReceiptSigner.Sign(
    receipt,
    ReceiptKeys.D,
    ReceiptKeys.E,
    ReceiptKeys.N);

File.WriteAllText(
    Path.Combine(OutputRoot, "receipts", "scene-001.receipt.json"),
    JsonSerializer.Serialize(signed, jsonOpts));

var verified = CompilerPerformanceReceiptSigner.Verify(
    signed, ReceiptKeys.E, ReceiptKeys.N);

Console.WriteLine($"[KAN-362] scene={scene.Id} beats={result.Beats.Count} shots={result.Shots.Count} total={result.TotalDurationSeconds}s verified={verified}");
Console.WriteLine($"[KAN-362] wrote: {OutputRoot}/scene-001.script-ir.json");
Console.WriteLine($"[KAN-362] wrote: {OutputRoot}/scene-001.performance-ir.json");
Console.WriteLine($"[KAN-362] wrote: {OutputRoot}/receipts/scene-001.receipt.json");

return verified ? 0 : 1;
