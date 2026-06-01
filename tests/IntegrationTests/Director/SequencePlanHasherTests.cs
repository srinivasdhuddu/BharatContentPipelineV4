// BCOS-D1 — Determinism + sensitivity facts for SequencePlanHasher.
//
// Locks (without any service or infra):
//   1. Hash format: lowercase hex, exactly 64 chars (SHA-256).
//   2. Same input → byte-identical hash across calls.
//   3. Mutation of any sequence-level field flips the hash.
//   4. Mutation of any inner ShotEntry propagates through to the outer hash
//      (because the embedded ShotPlanHasher is mixed in).
//   5. Sequence reordering changes the hash (order matters — this is a
//      journey, not a set).
//   6. NarratorBeat presence vs null is hash-distinct.
//   7. CulturalLaneStack ordering matters (rotation flips hash).

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class SequencePlanHasherTests
{
    // ─────────────────────────────────────────────────────────────────────
    // Helpers — minimal builders so each fact stays focused.
    // ─────────────────────────────────────────────────────────────────────

    private static ShotEntry Shot(int idx, string beatId = "b1", string sceneId = "s1") =>
        new(
            Index: idx,
            BeatId: beatId,
            SceneId: sceneId,
            Engine: ShotEngine.Parallax2_5D,
            Shot: ShotType.Wide,
            Lens: Lens.Standard35mm,
            Camera: CameraMove.PushIn,
            Lighting: "golden-hour",
            DurationSec: 4.5,
            VoiceSpeaker: "ethan-en",
            LipSync: false,
            Emotion: "wonder",
            BgmMood: BgmMood.Reflective,
            CutToNext: CutStyle.Dissolve,
            EnvironmentId: "in-tn-chennai-marina",
            Characters: new[] { "ethan" },
            Dialogue: null,
            Notes: null);

    private static ShotPlan Plan(params ShotEntry[] shots) =>
        new(
            PlanId: "plan-x",
            ScriptId: "script-x",
            TotalDurationSec: shots.Sum(s => s.DurationSec),
            Shots: shots,
            CognitiveBundleHash: "ignored-by-hasher");

    private static CulturalLaneStack Lanes(params string[] lanes) =>
        new(lanes);

    private static SequenceNarratorBeat NarratorBeat(
        string lang = "te-IN",
        string cadence = "classical8",
        string line = "నగరపు తెరుచుకుంటే మనసు తెరిచిపోయింది",
        double dur = 6.0) =>
        new(lang, cadence, line, dur);

    private static SequenceEntry Seq(
        int index,
        string id,
        int from,
        int toExclusive,
        SequenceNarratorBeat? narrator = null,
        CulturalLaneStack? lanes = null,
        SequenceTransition transition = SequenceTransition.NarratorBridge,
        string theme = "arrival") =>
        new(
            Index: index,
            SequenceId: id,
            LocationId: "in-tn-" + id,
            DisplayTitle: "Sequence " + id,
            ThemeKey: theme,
            CulturalLanes: lanes ?? Lanes("te-IN-classical", "ta-IN"),
            ShotIndexFromInclusive: from,
            ShotIndexToExclusive: toExclusive,
            TargetDurationSec: 270.0,
            NarratorBeat: narrator,
            TransitionToNext: transition,
            Notes: null);

    // ─────────────────────────────────────────────────────────────────────
    // Facts.
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void Hash_IsHexLowercase64Chars_MatchingShotPlanHasherFormat()
    {
        var plan = Plan(Shot(0), Shot(1));
        var seqs = new[] { Seq(0, "S1", 0, 2) };
        var h = SequencePlanHasher.Compute(plan, seqs, 9.0);

        h.Should().HaveLength(64);
        h.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void Hash_IsDeterministic_AcrossRepeatedCallsWithSameInput()
    {
        var plan = Plan(Shot(0), Shot(1));
        var seqs = new[] { Seq(0, "S1", 0, 2, NarratorBeat()) };

        var h1 = SequencePlanHasher.Compute(plan, seqs, 9.0);
        var h2 = SequencePlanHasher.Compute(plan, seqs, 9.0);

        h2.Should().Be(h1);
    }

    [Fact]
    public void Hash_FlipsWhenAnyInnerShotEntryFieldChanges()
    {
        // Locks: a per-shot edit propagates through SequencePlanHasher because
        // the embedded ShotPlanHasher result is part of the canonical body.
        var plan1 = Plan(Shot(0));
        var plan2 = Plan(Shot(0) with { DurationSec = 4.6 });
        var seqs = new[] { Seq(0, "S1", 0, 1) };

        var h1 = SequencePlanHasher.Compute(plan1, seqs, 4.5);
        var h2 = SequencePlanHasher.Compute(plan2, seqs, 4.6);

        h2.Should().NotBe(h1);
    }

    [Fact]
    public void Hash_FlipsWhenSequenceLevelFieldChanges()
    {
        var plan = Plan(Shot(0), Shot(1));
        var seqsA = new[] { Seq(0, "S1", 0, 2, theme: "arrival") };
        var seqsB = new[] { Seq(0, "S1", 0, 2, theme: "encounter") };

        var hA = SequencePlanHasher.Compute(plan, seqsA, 9.0);
        var hB = SequencePlanHasher.Compute(plan, seqsB, 9.0);

        hB.Should().NotBe(hA);
    }

    [Fact]
    public void Hash_FlipsWhenSequencesAreReordered_BecauseJourneyOrderMatters()
    {
        var plan = Plan(Shot(0), Shot(1), Shot(2), Shot(3));
        var s1 = Seq(0, "S1", 0, 2);
        var s2 = Seq(1, "S2", 2, 4) with { TransitionToNext = SequenceTransition.HardBoundary };

        var inOrder    = new[] { s1, s2 };
        var outOfOrder = new[] { s2, s1 };

        var hOrdered    = SequencePlanHasher.Compute(plan, inOrder, 18.0);
        var hReordered  = SequencePlanHasher.Compute(plan, outOfOrder, 18.0);

        hReordered.Should().NotBe(hOrdered);
    }

    [Fact]
    public void Hash_FlipsWhenNarratorBeatPresentVsNull()
    {
        var plan = Plan(Shot(0));
        var withBeat    = new[] { Seq(0, "S1", 0, 1, NarratorBeat()) };
        var withoutBeat = new[] { Seq(0, "S1", 0, 1, null) };

        var h1 = SequencePlanHasher.Compute(plan, withBeat,    4.5);
        var h2 = SequencePlanHasher.Compute(plan, withoutBeat, 4.5);

        h2.Should().NotBe(h1);
    }

    [Fact]
    public void Hash_FlipsWhenCulturalLaneOrderChanges_BecauseStackOrderIsSemantic()
    {
        var plan = Plan(Shot(0));
        var lanesAB = Lanes("te-IN-classical", "ta-IN");
        var lanesBA = Lanes("ta-IN", "te-IN-classical");

        var h1 = SequencePlanHasher.Compute(plan, new[] { Seq(0, "S1", 0, 1, lanes: lanesAB) }, 4.5);
        var h2 = SequencePlanHasher.Compute(plan, new[] { Seq(0, "S1", 0, 1, lanes: lanesBA) }, 4.5);

        h2.Should().NotBe(h1);
    }

    [Fact]
    public void Hash_FlipsWhenTransitionToNextChanges()
    {
        var plan = Plan(Shot(0));
        var seqsA = new[] { Seq(0, "S1", 0, 1, transition: SequenceTransition.NarratorBridge) };
        var seqsB = new[] { Seq(0, "S1", 0, 1, transition: SequenceTransition.HardBoundary) };

        var hA = SequencePlanHasher.Compute(plan, seqsA, 4.5);
        var hB = SequencePlanHasher.Compute(plan, seqsB, 4.5);

        hB.Should().NotBe(hA);
    }
}
