// BCOS-D10 — JourneyRuntimeHost facts.
//
// Locks:
//   1. Clean fixture composes Ok=true with non-empty JourneyRunHash.
//   2. JourneyRunHash is deterministic (replay byte-equal).
//   3. JourneyRunHash matches independent JourneyRunHasher recomputation.
//   4. Any field flip in the script propagates to JourneyRunHash.
//   5. Compile refusal surfaces "{Ns}|refuse:compile:<upstream>" + Ok=false.
//   6. Router refusal (Tier-E clamp violation via 2 Cinematic3D shots)
//      surfaces "{Ns}|refuse:route:<upstream>" + Ok=false + Route reported.
//   7. Character refusal (missing lock) surfaces
//      "{Ns}|refuse:character:<upstream>" + Ok=false + per-shot outcomes reported.
//   8. Atlas hit and miss verdicts surface in JourneyRun.AtlasVerdicts.
//   9. Null args throw.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class JourneyRuntimeHostTests
{
    private const string Ns = "VL.cog.dir.journey.runtime";
    private static readonly INativityVoiceRouter Router = new StaticNativityVoiceRouter();
    private static readonly DateTimeOffset T = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    // ─── Fixtures ──────────────────────────────────────────────────────

    private static IReadOnlyList<VoiceCatalogEntry> Catalog() => new[]
    {
        new VoiceCatalogEntry("sarvam",     "te-poet-classical-01", "te-IN", SpeakerRole.NarratorInner,      "Telugu Poet"),
        new VoiceCatalogEntry("elevenlabs", "ethan-en-uk-warm",     "en-GB", SpeakerRole.OnScreenLead,       "Ethan English"),
        new VoiceCatalogEntry("indictts",   "tamil-male-warm",      "ta-IN", SpeakerRole.OnScreenSupporting, "Tamil Support"),
    };

    private static TeluguNarratorBeat Narrator() => new(
        BeatId: "S1-n",
        SourceLineEn: "City opens.",
        TargetLineTe: "నగరపు తలుపులు తెరుచుకుంటున్నాయి",
        Cadence: TeluguCadence.Classical8,
        BreathMarks: new[] { new BreathMark(8, BreathKind.PhraseEnd) },
        TargetDurationSec: 8.0,
        ForbidNonNativeScript: true);

    private static JourneyScript CleanScript()
    {
        var lanes = new CulturalLaneStack(new[] { "te-IN-classical", "ta-IN" });
        var beats = new[]
        {
            new JourneyBeat("S1-b1", "S1", 60.0, SpeakerRole.NarratorInner,
                EnvironmentId: "in-tn-chennai-marina", Dialogue: null,
                Engine: ShotEngine.Parallax2_5D, VoicePreferredLang: "te-IN"),
            new JourneyBeat("S1-b2", "S1", 105.0, SpeakerRole.OnScreenLead,
                EnvironmentId: "in-tn-chennai-kapaleeshwarar",
                Dialogue: "Thousand years.",
                Engine: ShotEngine.Cinematic3D, VoicePreferredLang: "en-GB"),
        };
        var seq = new JourneySequence(
            SequenceId: "f1-S1", LocationId: "in-tn-chennai",
            DisplayTitle: "Arrival", ThemeKey: "arrival",
            CulturalLanes: lanes,
            TransitionToNext: SequenceTransition.NarratorBridge,
            NarratorBeat: Narrator(), Beats: beats);
        return new JourneyScript(
            JourneyId: "f1", ScriptId: "f1-script",
            Sequences: new[] { seq }, VoiceCatalog: Catalog());
    }

    private static ICharacterBakeStore EmptyCharStore() => new InMemoryCharacterBakeStore();

    // ─── Facts ─────────────────────────────────────────────────────────

    [Fact]
    public void Clean_Fixture_Composes_OkWithHash()
    {
        var run = JourneyRuntimeHost.Compose(
            CleanScript(), Router,
            atlasStore: new InMemoryAtlasStore(),
            characterStore: EmptyCharStore());

        run.Ok.Should().BeTrue(run.Reason);
        run.JourneyRunHash.Length.Should().Be(64);
        run.JourneyRunHash.Should().MatchRegex("^[0-9a-f]{64}$");
        run.Route!.Ok.Should().BeTrue();
        run.Route.ShotOutcomes.Should().HaveCount(2);
        run.Reason.Should().StartWith($"{Ns}|ok:shots=2:sequences=1:tierE=1");
    }

    [Fact]
    public void JourneyRunHash_IsDeterministic_ReplayByteEqual()
    {
        var a = JourneyRuntimeHost.Compose(CleanScript(), Router,
            new InMemoryAtlasStore(), EmptyCharStore());
        var b = JourneyRuntimeHost.Compose(CleanScript(), Router,
            new InMemoryAtlasStore(), EmptyCharStore());
        a.JourneyRunHash.Should().Be(b.JourneyRunHash);
        a.Reason.Should().Be(b.Reason);
    }

    [Fact]
    public void JourneyRunHash_MatchesIndependent_Recomputation()
    {
        var run = JourneyRuntimeHost.Compose(CleanScript(), Router,
            new InMemoryAtlasStore(), EmptyCharStore());
        var independent = JourneyRunHasher.Compute(
            run.Compile.Plan!.JourneyHash, run.Route!, run.AtlasVerdicts, run.CharacterOutcomes);
        independent.Should().Be(run.JourneyRunHash);
    }

    [Fact]
    public void AnyField_Flip_Propagates_To_RunHash()
    {
        var a = JourneyRuntimeHost.Compose(CleanScript(), Router,
            new InMemoryAtlasStore(), EmptyCharStore());

        // Flip the second beat's duration by 1 second; hash must change.
        var script = CleanScript();
        var seq    = script.Sequences[0];
        var beat2  = seq.Beats[1] with { DurationSec = 106.0 };
        var newBeats = new[] { seq.Beats[0], beat2 };
        var newSeq = seq with { Beats = newBeats };
        var flipped = script with { Sequences = new[] { newSeq } };

        var b = JourneyRuntimeHost.Compose(flipped, Router,
            new InMemoryAtlasStore(), EmptyCharStore());

        b.Ok.Should().BeTrue();
        b.JourneyRunHash.Should().NotBe(a.JourneyRunHash);
    }

    [Fact]
    public void Compile_Refusal_Surfaces_With_Ns_Prefix()
    {
        var broken = CleanScript() with { VoiceCatalog = Array.Empty<VoiceCatalogEntry>() };
        var run = JourneyRuntimeHost.Compose(broken, Router,
            new InMemoryAtlasStore(), EmptyCharStore());

        run.Ok.Should().BeFalse();
        run.Reason.Should().StartWith($"{Ns}|refuse:compile:");
        run.Route.Should().BeNull();
        run.JourneyRunHash.Should().Be("");
    }

    [Fact]
    public void Route_Refusal_TierE_Clamp_Surfaces_With_Ns_Prefix()
    {
        // Two Cinematic3D shots → Tier-E count = 2 → router refuses.
        var lanes = new CulturalLaneStack(new[] { "te-IN-classical" });
        var beats = new[]
        {
            new JourneyBeat("S1-b1", "S1", 30.0, SpeakerRole.OnScreenLead,
                EnvironmentId: "x", Dialogue: "a",
                Engine: ShotEngine.Cinematic3D, VoicePreferredLang: "en-GB"),
            new JourneyBeat("S1-b2", "S1", 30.0, SpeakerRole.OnScreenLead,
                EnvironmentId: "x", Dialogue: "b",
                Engine: ShotEngine.Cinematic3D, VoicePreferredLang: "en-GB"),
        };
        var seq = new JourneySequence(
            "S1", "loc", "t", "th", lanes,
            SequenceTransition.NarratorBridge, NarratorBeat: Narrator(),
            Beats: beats);
        var script = new JourneyScript("j", "s", new[] { seq }, Catalog());

        var run = JourneyRuntimeHost.Compose(script, Router,
            new InMemoryAtlasStore(), EmptyCharStore());

        run.Ok.Should().BeFalse();
        run.Reason.Should().StartWith($"{Ns}|refuse:route:");
        run.Reason.Should().Contain("tier-e-clamp-violated");
        run.Route.Should().NotBeNull();
        run.Route!.TierEShotCount.Should().Be(2);
        run.JourneyRunHash.Should().Be("");
    }

    [Fact]
    public void Character_Refusal_MissingLock_Surfaces_With_Ns_Prefix()
    {
        var script = CleanScript();
        var beatChars = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["S1-b2"] = new[] { "ethan-caldwell" }   // not in store
        };

        var run = JourneyRuntimeHost.Compose(script, Router,
            atlasStore: new InMemoryAtlasStore(),
            characterStore: EmptyCharStore(),
            beatCharacters: beatChars);

        run.Ok.Should().BeFalse();
        run.Reason.Should().StartWith($"{Ns}|refuse:character:");
        run.Reason.Should().Contain("missing-lock:ethan-caldwell");
        run.CharacterOutcomes.Should().HaveCount(2);
        run.CharacterOutcomes[0].Ok.Should().BeTrue();   // no chars on b1
        run.CharacterOutcomes[1].Ok.Should().BeFalse();
    }

    [Fact]
    public void Atlas_Hit_And_Miss_Surface_In_Verdicts()
    {
        var script = CleanScript();
        var key = new LocationAtlasKey("in-tn-chennai", "sdxl-1.0", 42,
            LocationAngle.E, LocationDaypart.Day);
        var entry = new LocationAtlasEntry(
            key, "/baked/mp4", "/baked/png", T);
        var atlasKeys = new Dictionary<string, LocationAtlasKey>(StringComparer.Ordinal)
        {
            ["f1-S1"] = key
        };

        var hitRun = JourneyRuntimeHost.Compose(script, Router,
            atlasStore: new InMemoryAtlasStore(new[] { entry }),
            characterStore: EmptyCharStore(),
            sequenceAtlasKeys: atlasKeys);
        hitRun.Ok.Should().BeTrue();
        hitRun.AtlasVerdicts.Should().HaveCount(1);
        hitRun.AtlasVerdicts[0].Outcome.Should().Be(AtlasLookupOutcome.Hit);

        var missRun = JourneyRuntimeHost.Compose(script, Router,
            atlasStore: new InMemoryAtlasStore(),
            characterStore: EmptyCharStore(),
            sequenceAtlasKeys: atlasKeys);
        missRun.Ok.Should().BeTrue();
        missRun.AtlasVerdicts.Should().HaveCount(1);
        missRun.AtlasVerdicts[0].Outcome.Should().Be(AtlasLookupOutcome.Miss);

        // Atlas verdict participates in run-hash.
        hitRun.JourneyRunHash.Should().NotBe(missRun.JourneyRunHash);
    }

    [Fact]
    public void Null_Args_Throw()
    {
        var script = CleanScript();
        var atlas  = new InMemoryAtlasStore();
        var chars  = EmptyCharStore();

        ((Action)(() => JourneyRuntimeHost.Compose(null!, Router, atlas, chars)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => JourneyRuntimeHost.Compose(script, null!, atlas, chars)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => JourneyRuntimeHost.Compose(script, Router, null!, chars)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => JourneyRuntimeHost.Compose(script, Router, atlas, null!)))
            .Should().Throw<ArgumentNullException>();
    }
}
