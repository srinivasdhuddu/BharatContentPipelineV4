// BCOS-D5 — Bharat Cinema OS journey compiler.
//
// Composes D1..D4 primitives into a single deterministic emission for a
// journey film. Pure-static, no IO, no clock. The fixture-fed JourneyScript
// in this file is what Film #1 sequence S1 (Chennai 4:30) is built on
// in tests; production data flows through the same record shapes.
//
// Reason-trace namespace: VL.cog.dir.journey
//
// Charter contract:
//   * Sealed records, primary-ctor only.
//   * Pure-static compile entry point.
//   * Refuses (does not throw) when D2 validation or D3 routing refuse —
//     surfaces the upstream namespaced reason verbatim and returns a
//     CompileResult with Ok=false.
//   * Determinism: same input → byte-identical SequencePlan.JourneyHash.

using System.Text.Json.Serialization;

namespace SharedLibrary.Director;

// ─── Input fixture shape ─────────────────────────────────────────────────

/// <summary>One beat-row of the input journey script. Maps 1:1 to a ShotEntry.</summary>
public sealed record JourneyBeat(
    [property: JsonPropertyName("beatId")] string BeatId,
    [property: JsonPropertyName("sceneId")] string SceneId,
    [property: JsonPropertyName("durationSec")] double DurationSec,
    [property: JsonPropertyName("role")] SpeakerRole Role,
    [property: JsonPropertyName("environmentId")] string? EnvironmentId,
    [property: JsonPropertyName("dialogue")] string? Dialogue,
    [property: JsonPropertyName("emotion")] string Emotion = "wonder",
    [property: JsonPropertyName("engine")] ShotEngine Engine = ShotEngine.Parallax2_5D,
    [property: JsonPropertyName("shotType")] ShotType ShotType = ShotType.Wide,
    [property: JsonPropertyName("lens")] Lens Lens = Lens.Standard35mm,
    [property: JsonPropertyName("camera")] CameraMove Camera = CameraMove.Static,
    [property: JsonPropertyName("lighting")] string Lighting = "available",
    [property: JsonPropertyName("bgm")] BgmMood Bgm = BgmMood.Reflective,
    [property: JsonPropertyName("cutToNext")] CutStyle CutToNext = CutStyle.HardCut,
    [property: JsonPropertyName("voicePreferredLang")] string VoicePreferredLang = "te-IN"
);

/// <summary>One sequence definition in the input journey script.</summary>
public sealed record JourneySequence(
    [property: JsonPropertyName("sequenceId")] string SequenceId,
    [property: JsonPropertyName("locationId")] string LocationId,
    [property: JsonPropertyName("displayTitle")] string DisplayTitle,
    [property: JsonPropertyName("themeKey")] string ThemeKey,
    [property: JsonPropertyName("culturalLanes")] CulturalLaneStack CulturalLanes,
    [property: JsonPropertyName("transitionToNext")] SequenceTransition TransitionToNext,
    [property: JsonPropertyName("narratorBeat")] TeluguNarratorBeat? NarratorBeat,
    [property: JsonPropertyName("beats")] IReadOnlyList<JourneyBeat> Beats,
    [property: JsonPropertyName("notes")] string? Notes = null
);

/// <summary>Top-level input: a complete journey film script in a single record.</summary>
public sealed record JourneyScript(
    [property: JsonPropertyName("journeyId")] string JourneyId,
    [property: JsonPropertyName("scriptId")] string ScriptId,
    [property: JsonPropertyName("sequences")] IReadOnlyList<JourneySequence> Sequences,
    [property: JsonPropertyName("voiceCatalog")] IReadOnlyList<VoiceCatalogEntry> VoiceCatalog
);

// ─── Output record ──────────────────────────────────────────────────────

/// <summary>Compiled journey emission. Holds the SequencePlan (with embedded
/// ShotPlan), the per-sequence canonical Telugu narrator bytes, the per-shot
/// voice picks, and the combined namespaced reason trace.</summary>
public sealed record JourneyCompileResult(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("plan")] SequencePlan? Plan,
    [property: JsonPropertyName("teluguCanonicals")] IReadOnlyList<string>? TeluguCanonicals,
    [property: JsonPropertyName("voicePicks")] IReadOnlyList<VoicePick>? VoicePicks,
    [property: JsonPropertyName("reason")] string Reason
);

// ─── Compiler ────────────────────────────────────────────────────────────

public static class JourneyCompiler
{
    private const string Ns = "VL.cog.dir.journey";

    public static JourneyCompileResult Compile(JourneyScript script, INativityVoiceRouter router)
    {
        if (script.Sequences.Count == 0)
            return Fail("empty-sequences");

        // Step 1 — flatten beats into ShotEntry list, capturing sequence ranges.
        var shots = new List<ShotEntry>();
        var ranges = new List<(int from, int toExclusive)>(script.Sequences.Count);
        var totalDur = 0.0;

        foreach (var seq in script.Sequences)
        {
            var from = shots.Count;
            for (var i = 0; i < seq.Beats.Count; i++)
            {
                var b = seq.Beats[i];
                shots.Add(new ShotEntry(
                    Index: shots.Count,
                    BeatId: b.BeatId,
                    SceneId: b.SceneId,
                    Engine: b.Engine,
                    Shot: b.ShotType,
                    Lens: b.Lens,
                    Camera: b.Camera,
                    Lighting: b.Lighting,
                    DurationSec: b.DurationSec,
                    VoiceSpeaker: null,            // resolved below from VoicePick
                    LipSync: b.Role == SpeakerRole.OnScreenLead || b.Role == SpeakerRole.OnScreenSupporting,
                    Emotion: b.Emotion,
                    BgmMood: b.Bgm,
                    CutToNext: b.CutToNext,
                    EnvironmentId: b.EnvironmentId,
                    Characters: Array.Empty<string>(),
                    Dialogue: b.Dialogue,
                    Notes: null));
                totalDur += b.DurationSec;
            }
            ranges.Add((from, shots.Count));
        }

        // Step 2 — validate Telugu narrator beats (D2). Refuse on first failure.
        var canonicals = new List<string>(script.Sequences.Count);
        for (var s = 0; s < script.Sequences.Count; s++)
        {
            var seq = script.Sequences[s];
            if (seq.NarratorBeat is null)
            {
                canonicals.Add("");
                continue;
            }
            var v = TeluguBeatCanonicalizer.Validate(seq.NarratorBeat);
            if (!v.Ok) return Fail($"narrator-validate-failed seq={seq.SequenceId} upstream={v.Reason}");
            canonicals.Add(TeluguBeatCanonicalizer.Canonicalize(seq.NarratorBeat));
        }

        // Step 3 — route every beat through D3. Refuse on first refusal.
        var picks = new List<VoicePick>(shots.Count);
        for (var s = 0; s < script.Sequences.Count; s++)
        {
            var seq = script.Sequences[s];
            var (from, toExclusive) = ranges[s];
            for (var i = from; i < toExclusive; i++)
            {
                var beatRow = seq.Beats[i - from];
                var req = new VoicePickRequest(
                    ShotIndex: i,
                    BeatId: beatRow.BeatId,
                    Role: beatRow.Role,
                    PreferredLanguageTag: beatRow.VoicePreferredLang,
                    CulturalLanes: seq.CulturalLanes);
                var r = router.Resolve(req, script.VoiceCatalog);
                if (!r.Ok || r.Pick is null)
                    return Fail($"voice-route-refused shot={i} upstream={r.Reason}");
                picks.Add(r.Pick);
            }
        }

        // Step 4 — patch ShotEntry.VoiceSpeaker with the resolved voice id.
        for (var i = 0; i < shots.Count; i++)
            shots[i] = shots[i] with { VoiceSpeaker = picks[i].VoiceId };

        // Step 5 — assemble ShotPlan + SequencePlan + JourneyHash.
        var shotPlan = new ShotPlan(
            PlanId: script.JourneyId + "-shotplan",
            ScriptId: script.ScriptId,
            TotalDurationSec: totalDur,
            Shots: shots,
            CognitiveBundleHash: ShotPlanHasher.Compute(script.ScriptId, totalDur, shots));

        var sequenceEntries = new List<SequenceEntry>(script.Sequences.Count);
        var seqDur = new double[script.Sequences.Count];
        for (var s = 0; s < script.Sequences.Count; s++)
        {
            var (from, toExclusive) = ranges[s];
            var d = 0.0;
            for (var i = from; i < toExclusive; i++) d += shots[i].DurationSec;
            seqDur[s] = d;
        }
        for (var s = 0; s < script.Sequences.Count; s++)
        {
            var seq = script.Sequences[s];
            var (from, toExclusive) = ranges[s];
            sequenceEntries.Add(new SequenceEntry(
                Index: s,
                SequenceId: seq.SequenceId,
                LocationId: seq.LocationId,
                DisplayTitle: seq.DisplayTitle,
                ThemeKey: seq.ThemeKey,
                CulturalLanes: seq.CulturalLanes,
                ShotIndexFromInclusive: from,
                ShotIndexToExclusive: toExclusive,
                TargetDurationSec: seqDur[s],
                NarratorBeat: ToSequenceNarratorBeat(seq.NarratorBeat),
                TransitionToNext: seq.TransitionToNext,
                Notes: seq.Notes));
        }

        var journeyHash = SequencePlanHasher.Compute(shotPlan, sequenceEntries, totalDur);
        var plan = new SequencePlan(
            JourneyId: script.JourneyId,
            ShotPlan: shotPlan,
            Sequences: sequenceEntries,
            TotalDurationSec: totalDur,
            JourneyHash: journeyHash);

        return new JourneyCompileResult(
            Ok: true,
            Plan: plan,
            TeluguCanonicals: canonicals,
            VoicePicks: picks,
            Reason: $"{Ns}:ok shots={shots.Count} sequences={sequenceEntries.Count}");
    }

    private static JourneyCompileResult Fail(string axis) =>
        new(Ok: false, Plan: null, TeluguCanonicals: null, VoicePicks: null,
            Reason: $"{Ns}:{axis}");

    /// <summary>Adapt the upstream Telugu beat (validated by D2) into the
    /// SequencePlan's narrator slot (D1). The canonical Telugu line + cadence
    /// are what the sequence hash mixes in — full prosody/breath fidelity
    /// remains on the upstream TeluguNarratorBeat and is hashed separately
    /// via TeluguBeatCanonicalizer for cache keys.</summary>
    private static SequenceNarratorBeat? ToSequenceNarratorBeat(TeluguNarratorBeat? te)
    {
        if (te is null) return null;
        return new SequenceNarratorBeat(
            LanguageTag: "te-IN",
            CadenceKey: te.Cadence.ToString().ToLowerInvariant(),
            TargetLine: te.TargetLineTe,
            TargetDurationSec: te.TargetDurationSec);
    }
}
