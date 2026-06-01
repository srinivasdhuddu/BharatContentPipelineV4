// RCOS-INFRA-4 (KAN-362) — Multi-pass cinematic compiler.
//
// Pure stateless orchestrator. Runs the five passes against the existing
// IBeatFactory + IPerformanceCompiler primitives, then adds three new
// cinema-aware passes (consistency, audio-timing, lock) that did not
// previously have a home.
//
// Reason-trace namespace: cinema.compiler.<axis>

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Compiler;

public sealed class MultiPassCinematicCompiler : IMultiPassCinematicCompiler
{
    private const string Ns = "cinema.compiler";

    public static readonly MultiPassCinematicCompiler Instance =
        new(new DeterministicBeatFactory(), PerformanceCompiler.Instance);

    private readonly IBeatFactory _beats;
    private readonly IPerformanceCompiler _shots;

    public MultiPassCinematicCompiler(IBeatFactory beats, IPerformanceCompiler shots)
    {
        _beats = beats ?? throw new ArgumentNullException(nameof(beats));
        _shots = shots ?? throw new ArgumentNullException(nameof(shots));
    }

    public MultiPassCompileResult Compile(MultiPassCompileRequest request, string nowUtcIso, long durationMs)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Scene);
        ArgumentNullException.ThrowIfNull(request.StyleProfile);
        ArgumentException.ThrowIfNullOrWhiteSpace(nowUtcIso);

        var fps = new List<(string, int, int, int, string, string)>(5);

        // Pass 0 — narrative-validation. Pure structural checks.
        ValidateScene(request.Scene);
        fps.Add(("narrative-validation", 0, 1, 1,
            Blake2bHex(CanonicalJson(new { request.Scene.Id, request.Scene.DurationSeconds, request.Scene.Phase })),
            $"{Ns}.validation: scene {request.Scene.Id} validated"));

        // Pass 1 — beats: SceneIntel → IReadOnlyList<Beat>.
        var beats = _beats.FromScene(request.Scene);
        AssertBeatsCoverScene(request.Scene, beats);
        fps.Add(("beats", 1, 1, beats.Count,
            Blake2bHex(CanonicalJson(beats)),
            $"{Ns}.beats: {beats.Count} beats from scene {request.Scene.Id}"));

        // Pass 2 — shots: Beats + StyleProfile → IReadOnlyList<Shot>.
        var shots = _shots.Compile(beats, request.StyleProfile);
        fps.Add(("shots", 2, beats.Count, shots.Count,
            Blake2bHex(CanonicalJson(shots)),
            $"{Ns}.shots: {shots.Count} shots via style {request.StyleProfile.Name}"));

        // Pass 3 — consistency: Beat ⇆ Shot FK, order, count.
        AssertConsistency(beats, shots);
        fps.Add(("consistency", 3, shots.Count, shots.Count,
            Blake2bHex(CanonicalJson(new { ShotCount = shots.Count, BeatCount = beats.Count })),
            $"{Ns}.consistency: shot⇆beat invariants hold"));

        // Pass 4 — audio-timing: per-shot AudioCue rows.
        var cues = BuildAudioCues(beats, shots);
        fps.Add(("audio-timing", 4, shots.Count, cues.Count,
            Blake2bHex(CanonicalJson(cues)),
            $"{Ns}.audio: {cues.Count} cues"));

        var total = shots.Sum(s => s.DurationSeconds);

        // Pass 5 — lock: fingerprint of the locked tuple of all prior outputs.
        var lockDigest = Blake2bHex(CanonicalJson(new
        {
            beats,
            shots,
            cues,
            request.Scene.Id,
            request.StyleProfile.Name,
            total,
        }));
        fps.Add(("lock", 5, 1, 1, lockDigest, $"{Ns}.lock: performance-ir sealed"));

        return new MultiPassCompileResult(
            JobId: request.JobId,
            PlanId: request.PlanId,
            SceneId: request.Scene.Id,
            StyleProfileName: request.StyleProfile.Name,
            Seed: request.Seed,
            Beats: beats,
            Shots: shots,
            AudioCues: cues,
            TotalDurationSeconds: total,
            CompiledAtUtcIso: nowUtcIso,
            DurationMs: durationMs,
            PassFingerprints: fps);
    }

    private static void ValidateScene(SceneIntel scene)
    {
        if (string.IsNullOrWhiteSpace(scene.Id))
            throw new ArgumentException($"{Ns}.validation: scene id empty");
        if (scene.DurationSeconds <= 0)
            throw new ArgumentException($"{Ns}.validation: scene {scene.Id} duration must be > 0");
        if (string.IsNullOrWhiteSpace(scene.RawScriptText))
            throw new ArgumentException($"{Ns}.validation: scene {scene.Id} has empty raw script");
        if (string.IsNullOrWhiteSpace(scene.Emotion))
            throw new ArgumentException($"{Ns}.validation: scene {scene.Id} emotion empty");
    }

    private static void AssertBeatsCoverScene(SceneIntel scene, IReadOnlyList<Beat> beats)
    {
        if (beats.Count == 0)
            throw new InvalidOperationException($"{Ns}.beats: beat factory returned 0 beats for scene {scene.Id}");
        var sum = beats.Sum(b => b.DurationSeconds);
        if (sum != scene.DurationSeconds)
            throw new InvalidOperationException(
                $"{Ns}.beats: beat duration sum {sum}s != scene {scene.Id} duration {scene.DurationSeconds}s");
        foreach (var b in beats)
        {
            if (b.SceneId != scene.Id)
                throw new InvalidOperationException($"{Ns}.beats: beat {b.Id} FK mismatch (got {b.SceneId}, want {scene.Id})");
            if (b.DurationSeconds <= 0)
                throw new InvalidOperationException($"{Ns}.beats: beat {b.Id} duration {b.DurationSeconds} <= 0");
        }
    }

    private static void AssertConsistency(IReadOnlyList<Beat> beats, IReadOnlyList<Shot> shots)
    {
        // One shot per beat in current contract; OrderInBeat == 0.
        if (shots.Count != beats.Count)
            throw new InvalidOperationException(
                $"{Ns}.consistency: shot count {shots.Count} != beat count {beats.Count}");
        var beatIds = new HashSet<string>(beats.Select(b => b.Id));
        foreach (var s in shots)
        {
            if (!beatIds.Contains(s.BeatId))
                throw new InvalidOperationException($"{Ns}.consistency: shot {s.Id} references unknown beat {s.BeatId}");
            if (s.DurationSeconds <= 0)
                throw new InvalidOperationException($"{Ns}.consistency: shot {s.Id} duration {s.DurationSeconds} <= 0");
            if (s.OrderInBeat != 0)
                throw new InvalidOperationException($"{Ns}.consistency: shot {s.Id} OrderInBeat {s.OrderInBeat} != 0 (multi-shot beats reserved)");
        }
    }

    private static IReadOnlyList<AudioCue> BuildAudioCues(IReadOnlyList<Beat> beats, IReadOnlyList<Shot> shots)
    {
        var beatById = beats.ToDictionary(b => b.Id);
        var cues = new List<AudioCue>(shots.Count);
        foreach (var s in shots)
        {
            var beat = beatById[s.BeatId];
            var kind = beat.Kind switch
            {
                BeatKind.Dialogue => "dialogue",
                BeatKind.Action => "ambience",
                BeatKind.Transition => "score",
                BeatKind.Establishing => "score",
                _ => "silence",
            };
            cues.Add(new AudioCue(
                ShotId: s.Id,
                BeatId: s.BeatId,
                StartSeconds: 0,
                EndSeconds: s.DurationSeconds,
                Kind: kind,
                Text: beat.DialogueText ?? string.Empty));
        }
        return cues;
    }

    private static byte[] CanonicalJson<T>(T value)
    {
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict,
        };
        opts.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(w, value, opts);
        }
        return ms.ToArray();
    }

    private static string Blake2bHex(byte[] bytes)
    {
        var h = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(h.Digest);
    }
}
