using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Conversation;
using Xunit;

namespace IntegrationTests.Narrative.Audio;

/// <summary>BNOS Commit 6 — tests for <see cref="PhonemeAligner"/>.</summary>
public class PhonemeAlignerTests
{
    private static readonly IPhonemeAligner Aligner = PhonemeAligner.Instance;

    private static DialogueTurn Turn(string id = "turn_0", int dur = 5) =>
        new(id, BeatId: "b", SpeakerCharacterId: "arjun", Text: "hello",
            Emotion: "calm", EmotionIntensity: 0.5, DurationSeconds: dur);

    private static IReadOnlyList<Phoneme> Phs(params (string p, double t, double d)[] items) =>
        items.Select(x => new Phoneme(x.p, x.t, x.d)).ToList();

    [Fact]
    public void Align_LastPhoneme_End_Becomes_ActualDuration_Ceil()
    {
        var aligned = Aligner.Align(Turn(dur: 5),
            Phs(("H", 0, 0.5), ("E", 0.5, 0.5), ("L", 1.0, 6.7))); // ends at 7.7s

        aligned.ActualDurationSeconds.Should().Be(8); // ceil(7.7)
        aligned.OriginalDurationSeconds.Should().Be(5);
        aligned.DurationDeltaSeconds.Should().Be(3);
        aligned.TurnId.Should().Be("turn_0");
        aligned.Phonemes.Should().HaveCount(3);
    }

    [Fact]
    public void Align_Sub_Second_Total_Rounds_Up_To_One()
    {
        var aligned = Aligner.Align(Turn(dur: 1),
            Phs(("X", 0, 0.4)));

        aligned.ActualDurationSeconds.Should().Be(1);
    }

    [Fact]
    public void Align_Exact_Integer_End_Preserved()
    {
        var aligned = Aligner.Align(Turn(dur: 5),
            Phs(("A", 0, 1.0), ("B", 1.0, 2.0))); // ends exactly at 3.0

        aligned.ActualDurationSeconds.Should().Be(3);
        aligned.DurationDeltaSeconds.Should().Be(-2);
    }

    [Fact]
    public void Align_Empty_Phonemes_Throws()
    {
        var act = () => Aligner.Align(Turn(), Phs());
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Align_Null_Turn_Throws()
    {
        var act = () => Aligner.Align(null!, Phs(("A", 0, 1)));
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Align_Null_Phonemes_Throws()
    {
        var act = () => Aligner.Align(Turn(), null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Align_Negative_T_Throws()
    {
        var act = () => Aligner.Align(Turn(), Phs(("A", -0.1, 1)));
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Align_NonPositive_PhonemeDuration_Throws()
    {
        var act = () => Aligner.Align(Turn(), Phs(("A", 0, 0.0)));
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Align_NonMonotonic_T_Throws()
    {
        var act = () => Aligner.Align(Turn(), Phs(("A", 1.0, 0.5), ("B", 0.5, 0.5)));
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Align_Is_Deterministic()
    {
        var ph = Phs(("A", 0, 1), ("B", 1, 1.4));
        var a = Aligner.Align(Turn(), ph);
        var b = Aligner.Align(Turn(), ph);
        a.Should().Be(b);
    }

    [Fact]
    public void ApplyAlignmentsToTurns_Replaces_Duration_When_Alignment_Present()
    {
        var t1 = Turn("t1", dur: 5);
        var t2 = Turn("t2", dur: 5);
        var aligned = new AlignedTurn("t1", Phs(("A", 0, 1)), 9, 5, 4);
        var map = new Dictionary<string, AlignedTurn> { ["t1"] = aligned };

        var result = Aligner.ApplyAlignmentsToTurns(new[] { t1, t2 }, map);

        result.Should().HaveCount(2);
        result[0].DurationSeconds.Should().Be(9);
        result[0].Id.Should().Be("t1");
        result[0].Text.Should().Be(t1.Text); // other fields preserved
        result[0].SpeakerCharacterId.Should().Be(t1.SpeakerCharacterId);
        result[1].Should().Be(t2); // untouched
    }

    [Fact]
    public void ApplyAlignmentsToTurns_Preserves_Order()
    {
        var t1 = Turn("t1", dur: 5);
        var t2 = Turn("t2", dur: 5);
        var t3 = Turn("t3", dur: 5);
        var map = new Dictionary<string, AlignedTurn>
        {
            ["t2"] = new AlignedTurn("t2", Phs(("A", 0, 1)), 11, 5, 6),
        };

        var result = Aligner.ApplyAlignmentsToTurns(new[] { t1, t2, t3 }, map);

        result.Select(t => t.Id).Should().Equal("t1", "t2", "t3");
    }

    [Fact]
    public void ApplyAlignmentsToTurns_Null_Inputs_Throw()
    {
        var act1 = () => Aligner.ApplyAlignmentsToTurns(null!, new Dictionary<string, AlignedTurn>());
        var act2 = () => Aligner.ApplyAlignmentsToTurns(Array.Empty<DialogueTurn>(), null!);
        act1.Should().Throw<ArgumentNullException>();
        act2.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Aligned_Turns_Reschedule_To_Phoneme_True_Wall_Clock()
    {
        // Two sequential turns (b precedes a's end) authored at 5s each.
        var a = Turn("a", dur: 5);
        var b = Turn("b", dur: 5);
        var graphTurns = new[] { a, b };

        // a actually took 8 seconds; b took 3.
        var alignments = new Dictionary<string, AlignedTurn>
        {
            ["a"] = new AlignedTurn("a", Phs(("X", 0, 7.5)), 8, 5, 3),
            ["b"] = new AlignedTurn("b", Phs(("Y", 0, 2.1)), 3, 5, -2),
        };

        var rescheduled = Aligner.ApplyAlignmentsToTurns(graphTurns, alignments);

        var graph = ConversationGraph.Create(
            rescheduled,
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Sequential) });
        var schedule = ConversationScheduler.Instance.Schedule(graph);

        var ar = schedule.Turns.Single(x => x.TurnId == "a");
        var br = schedule.Turns.Single(x => x.TurnId == "b");
        ar.StartSeconds.Should().Be(0);
        ar.EndSeconds.Should().Be(8);     // <-- aligned, not the authored 5
        br.StartSeconds.Should().Be(8);
        br.EndSeconds.Should().Be(11);    // 8 + aligned 3
    }
}
