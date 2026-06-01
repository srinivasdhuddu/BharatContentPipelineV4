// KAN-366 — ReflectionSample
//
// Runs the deterministic multi-pass cinematic compiler on a real Bharat
// scene (Krishna teaching Arjuna at Kurukshetra), then runs the pure
// Reflective Cinema Intelligence analyzer, signs the result with the
// charter triple, and writes three real artefacts to disk:
//
//   samples/kan-366/reflection-report.json
//   samples/kan-366/reflection-receipt.json
//
// Also writes a tampered companion to prove the gate works:
//
//   samples/kan-366/reflection-receipt-flat.json   (flat-emotion scene → fail)
//
// This is the per-commit artefact bar locked in this session: every epic
// ships a watchable / verifiable artefact, not just code.

using System.Collections.Immutable;
using System.Text.Json;
using SharedLibrary.Narrative.Compiler;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Reflection;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Receipts;

const string OutputRoot = "samples/kan-366";
Directory.CreateDirectory(OutputRoot);

// Fixed UTC stamp + durationMs (charter rule #10 — byte-deterministic fixtures).
const string FixedUtcIso = "2026-05-12T12:00:00Z";
const long FixedDurationMs = 3L;

var jsonOpts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
};
jsonOpts.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase));

// ---------------- 1. Real Bharat scene (Kurukshetra teaching). ---------------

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
var compileReq = new MultiPassCompileRequest(
    JobId: "job_kan_366_scene_001",
    PlanId: "plan_kan_366",
    Scene: scene,
    StyleProfile: styleProfile,
    Seed: 20260512L);

var compile = MultiPassCinematicCompiler.Instance.Compile(compileReq, FixedUtcIso, FixedDurationMs);

// ---------------- 2. Reflect (the real RCI primitive). -----------------------

var report = ReflectiveCinemaIntelligence.Instance.Reflect(compile, threshold: 60);
File.WriteAllText(
    Path.Combine(OutputRoot, "reflection-report.json"),
    JsonSerializer.Serialize(report, jsonOpts));

var unsigned = ReflectionReceiptSigner.From(report, FixedUtcIso, FixedDurationMs);
var signed = ReflectionReceiptSigner.Sign(unsigned, ReceiptKeys.D, ReceiptKeys.E, ReceiptKeys.N);
var verified = ReflectionReceiptSigner.Verify(signed, ReceiptKeys.E, ReceiptKeys.N);
File.WriteAllText(
    Path.Combine(OutputRoot, "reflection-receipt.json"),
    JsonSerializer.Serialize(signed, jsonOpts));

Console.WriteLine($"[KAN-366] real-scene total={signed.TotalScore}/100 verdict={signed.Verdict} renderAllowed={signed.RenderAllowed} verified={verified}");

// ---------------- 3. Flat-emotion adversary (proves the gate fails). ---------
//
// Build a synthetic compile result with all beats flat-neutral and identical
// duration → pacing collapse + emotional dishonesty + no climax. Forces a
// "fail" verdict and RenderAllowed = false.

var flatBeats = new List<Beat>();
for (int i = 0; i < 6; i++)
{
    flatBeats.Add(new Beat(
        Id: $"flat_beat_{i}",
        SceneId: "scene_flat",
        OrderInScene: i,
        Kind: BeatKind.Visual,
        DurationSeconds: 5,
        Emotion: "neutral",
        CharacterIds: ImmutableArray<string>.Empty,
        DialogueText: null,
        ActionDescription: null,
        VisualDescription: "flat establishing shot",
        NarrativeNodeId: null));
}
var flatResult = new MultiPassCompileResult(
    JobId: "job_kan_366_adversary_flat",
    PlanId: "plan_kan_366",
    SceneId: "scene_flat",
    StyleProfileName: "Flat",
    Seed: 20260512L,
    Beats: flatBeats,
    Shots: Array.Empty<Shot>(),
    AudioCues: Array.Empty<AudioCue>(),
    TotalDurationSeconds: 30,
    CompiledAtUtcIso: FixedUtcIso,
    DurationMs: FixedDurationMs,
    PassFingerprints: Array.Empty<(string, int, int, int, string, string)>());

var flatReport = ReflectiveCinemaIntelligence.Instance.Reflect(flatResult, threshold: 60);
var flatSigned = ReflectionReceiptSigner.Sign(
    ReflectionReceiptSigner.From(flatReport, FixedUtcIso, FixedDurationMs),
    ReceiptKeys.D, ReceiptKeys.E, ReceiptKeys.N);
var flatVerified = ReflectionReceiptSigner.Verify(flatSigned, ReceiptKeys.E, ReceiptKeys.N);
File.WriteAllText(
    Path.Combine(OutputRoot, "reflection-receipt-flat.json"),
    JsonSerializer.Serialize(flatSigned, jsonOpts));

Console.WriteLine($"[KAN-366] flat-adversary total={flatSigned.TotalScore}/100 verdict={flatSigned.Verdict} renderAllowed={flatSigned.RenderAllowed} verified={flatVerified}");

// ---------------- 4. Honest exit. -------------------------------------------

bool ok = verified && flatVerified && signed.RenderAllowed && !flatSigned.RenderAllowed;
Console.WriteLine($"[KAN-366] gate behaviour proven={ok}");
return ok ? 0 : 1;
