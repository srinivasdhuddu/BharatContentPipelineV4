// BCOS-D5 — End-to-end facts for JourneyCompiler binding D1..D4.
//
// Fixture: Film #1 "The Man Who Walked Through a Civilization", Sequence S1
// "Chennai Arrival", 4:30 total — 3 beats anchoring Marina + Kapaleeshwarar +
// crowded street. Dual track narration (Telugu poet inner + Ethan English
// diegetic), te-IN-classical / ta-IN cultural lanes, NarratorBridge transition.
//
// Locks:
//   1. Compile returns Ok=true on a clean Film-#1-S1 fixture.
//   2. Compile is deterministic — same input → byte-equal JourneyHash + same
//      VoicePicks + same Telugu canonical bytes.
//   3. JourneyHash matches an independent SequencePlanHasher recomputation.
//   4. Every shot has a non-null resolved VoiceSpeaker (router refused never
//      surfaces silently).
//   5. Refusing the catalog (empty voice catalog) yields Ok=false with the
//      VL.cog.dir.voice.router upstream reason carried through.
//   6. Invalid narrator beat (empty TargetLineTe) yields Ok=false with the
//      VL.cog.dir.lang.te.poetry upstream reason carried through.
//   7. Empty sequence list refused.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class JourneyCompilerTests
{
    private static readonly INativityVoiceRouter Router = new StaticNativityVoiceRouter();

    private static IReadOnlyList<VoiceCatalogEntry> FilmOneCatalog() => new[]
    {
        new VoiceCatalogEntry("sarvam",     "te-poet-classical-01", "te-IN", SpeakerRole.NarratorInner,      "Telugu Poet (Sarvam)"),
        new VoiceCatalogEntry("elevenlabs", "ethan-en-uk-warm",     "en-GB", SpeakerRole.OnScreenLead,       "Ethan English (ElevenLabs)"),
        new VoiceCatalogEntry("indictts",   "tamil-male-warm",      "ta-IN", SpeakerRole.OnScreenSupporting, "Tamil Support (IndicTTS)"),
    };

    private static JourneyScript FilmOneSequenceS1()
    {
        var lanes = new CulturalLaneStack(new[] { "te-IN-classical", "ta-IN", "in-coastal-modern" });

        var narrator = new TeluguNarratorBeat(
            BeatId: "S1-n-arrival",
            SourceLineEn: "When the city opens its doors, the mind opens too.",
            TargetLineTe: "నగరపు తలుపులు తెరుచుకుంటే మనసు తెరిచిపోయింది",
            Cadence: TeluguCadence.Classical8,
            BreathMarks: new[] {
                new BreathMark(8, BreathKind.Short),
                new BreathMark(22, BreathKind.PhraseEnd),
            },
            TargetDurationSec: 8.0,
            ForbidNonNativeScript: true);

        var beats = new[]
        {
            new JourneyBeat(
                BeatId: "S1-b1-marina",
                SceneId: "S1",
                DurationSec: 60.0,
                Role: SpeakerRole.NarratorInner,
                EnvironmentId: "in-tn-chennai-marina",
                Dialogue: null,
                Emotion: "wonder",
                Lighting: "golden-hour",
                Camera: CameraMove.PushIn,
                VoicePreferredLang: "te-IN"),

            new JourneyBeat(
                BeatId: "S1-b2-kapaleeshwarar",
                SceneId: "S1",
                DurationSec: 105.0,
                Role: SpeakerRole.OnScreenLead,
                EnvironmentId: "in-tn-chennai-kapaleeshwarar",
                Dialogue: "The gopuram has been here for a thousand years.",
                Emotion: "reverence",
                Engine: ShotEngine.Cinematic3D,
                ShotType: ShotType.Medium,
                Camera: CameraMove.OrbitLeft,
                Lighting: "temple-incense-haze",
                Bgm: BgmMood.Devotional,
                VoicePreferredLang: "en-GB"),

            new JourneyBeat(
                BeatId: "S1-b3-street",
                SceneId: "S1",
                DurationSec: 105.0,
                Role: SpeakerRole.OnScreenSupporting,
                EnvironmentId: "in-tn-chennai-mylapore-street",
                Dialogue: "வாங்க சார், ஒரு டீ குடிக்கலாம்.",
                Emotion: "warmth",
                ShotType: ShotType.Closeup,
                Camera: CameraMove.Handheld,
                Lighting: "available",
                Bgm: BgmMood.Calm,
                CutToNext: CutStyle.Dissolve,
                VoicePreferredLang: "ta-IN"),
        };

        var seq = new JourneySequence(
            SequenceId: "f1-tnarc-S1-chennai",
            LocationId: "in-tn-chennai",
            DisplayTitle: "Arrival — Chennai",
            ThemeKey: "arrival",
            CulturalLanes: lanes,
            TransitionToNext: SequenceTransition.NarratorBridge,
            NarratorBeat: narrator,
            Beats: beats,
            Notes: "Film #1 sequence S1, 4:30 lock.");

        return new JourneyScript(
            JourneyId: "f1-tnarc-2026",
            ScriptId:  "f1-tnarc-2026-script",
            Sequences: new[] { seq },
            VoiceCatalog: FilmOneCatalog());
    }

    // ─── Facts ──────────────────────────────────────────────────────────

    [Fact]
    public void Compile_FilmOneSequenceS1_Succeeds()
    {
        var r = JourneyCompiler.Compile(FilmOneSequenceS1(), Router);
        r.Ok.Should().BeTrue(r.Reason);
        r.Plan.Should().NotBeNull();
        r.Plan!.Sequences.Should().HaveCount(1);
        r.Plan.ShotPlan.Shots.Should().HaveCount(3);
        r.Plan.TotalDurationSec.Should().BeApproximately(270.0, 1e-9);
        r.Reason.Should().StartWith("VL.cog.dir.journey:ok");
    }

    [Fact]
    public void Compile_IsDeterministic_HashAndPicksAndCanonicalsByteEqual()
    {
        var r1 = JourneyCompiler.Compile(FilmOneSequenceS1(), Router);
        var r2 = JourneyCompiler.Compile(FilmOneSequenceS1(), Router);

        r1.Ok.Should().BeTrue();
        r2.Plan!.JourneyHash.Should().Be(r1.Plan!.JourneyHash);
        r2.TeluguCanonicals.Should().Equal(r1.TeluguCanonicals);
        r2.VoicePicks!.Select(p => (p.ProviderId, p.VoiceId, p.LanguageTag))
          .Should().Equal(r1.VoicePicks!.Select(p => (p.ProviderId, p.VoiceId, p.LanguageTag)));
    }

    [Fact]
    public void Compile_JourneyHash_MatchesIndependentRecomputation()
    {
        var r = JourneyCompiler.Compile(FilmOneSequenceS1(), Router);
        var independent = SequencePlanHasher.Compute(
            r.Plan!.ShotPlan, r.Plan.Sequences, r.Plan.TotalDurationSec);
        independent.Should().Be(r.Plan.JourneyHash);
    }

    [Fact]
    public void Compile_EveryShotHasResolvedVoiceSpeaker_NoSilentNulls()
    {
        var r = JourneyCompiler.Compile(FilmOneSequenceS1(), Router);
        foreach (var s in r.Plan!.ShotPlan.Shots)
            s.VoiceSpeaker.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Compile_RouterRefusal_PropagatesUpstreamReason()
    {
        var script = FilmOneSequenceS1() with { VoiceCatalog = Array.Empty<VoiceCatalogEntry>() };
        var r = JourneyCompiler.Compile(script, Router);

        r.Ok.Should().BeFalse();
        r.Reason.Should().StartWith("VL.cog.dir.journey:voice-route-refused");
        r.Reason.Should().Contain("VL.cog.dir.voice.router:");
    }

    [Fact]
    public void Compile_InvalidNarratorBeat_PropagatesUpstreamReason()
    {
        var bad = FilmOneSequenceS1();
        var seq = bad.Sequences[0];
        var brokenNarrator = seq.NarratorBeat! with { TargetLineTe = "" };
        var fixedScript = bad with {
            Sequences = new[] { seq with { NarratorBeat = brokenNarrator } }
        };
        var r = JourneyCompiler.Compile(fixedScript, Router);

        r.Ok.Should().BeFalse();
        r.Reason.Should().StartWith("VL.cog.dir.journey:narrator-validate-failed");
        r.Reason.Should().Contain("VL.cog.dir.lang.te.poetry:");
    }

    [Fact]
    public void Compile_EmptySequences_Refused()
    {
        var script = FilmOneSequenceS1() with { Sequences = Array.Empty<JourneySequence>() };
        var r = JourneyCompiler.Compile(script, Router);

        r.Ok.Should().BeFalse();
        r.Reason.Should().Contain("empty-sequences");
    }

    [Fact]
    public void Compile_SequenceTargetDurationMatchesSumOfBeatDurations()
    {
        var r = JourneyCompiler.Compile(FilmOneSequenceS1(), Router);
        var seq = r.Plan!.Sequences[0];
        var summed = 0.0;
        for (var i = seq.ShotIndexFromInclusive; i < seq.ShotIndexToExclusive; i++)
            summed += r.Plan.ShotPlan.Shots[i].DurationSec;
        seq.TargetDurationSec.Should().BeApproximately(summed, 1e-9);
    }
}
