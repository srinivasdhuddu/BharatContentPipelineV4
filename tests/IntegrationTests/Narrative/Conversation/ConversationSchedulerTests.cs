using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Conversation;
using Xunit;

namespace IntegrationTests.Narrative.Conversation;

/// <summary>BNOS Commit 5 — tests for <see cref="ConversationScheduler"/>.</summary>
public class ConversationSchedulerTests
{
    private static DialogueTurn T(string id, string speaker = "a", int dur = 4, double intensity = 0.5) =>
        new(id, BeatId: "b", SpeakerCharacterId: speaker, Text: "x", Emotion: "calm",
            EmotionIntensity: intensity, DurationSeconds: dur);

    private static ConversationSchedule Run(DialogueTurn[] turns, ConversationEdge[] edges) =>
        ConversationScheduler.Instance.Schedule(ConversationGraph.Create(turns, edges));

    private static ScheduledTurn ById(ConversationSchedule s, string id) =>
        s.Turns.Single(t => t.TurnId == id);

    [Fact]
    public void Single_Root_Turn_Starts_At_Zero()
    {
        var s = Run(new[] { T("a", dur: 5) }, System.Array.Empty<ConversationEdge>());

        ById(s, "a").StartSeconds.Should().Be(0);
        ById(s, "a").EndSeconds.Should().Be(5);
        ById(s, "a").DurationSeconds.Should().Be(5);
        ById(s, "a").WasTruncated.Should().BeFalse();
        ById(s, "a").WasShiftedForCollision.Should().BeFalse();
    }

    [Fact]
    public void Sequential_Edge_Starts_At_From_End()
    {
        var s = Run(
            new[] { T("a", "alice", dur: 4), T("b", "bob", dur: 3) },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Sequential) });

        ById(s, "a").StartSeconds.Should().Be(0);
        ById(s, "a").EndSeconds.Should().Be(4);
        ById(s, "b").StartSeconds.Should().Be(4);
        ById(s, "b").EndSeconds.Should().Be(7);
    }

    [Fact]
    public void Reaction_Edge_Adds_Gap_After_From_End()
    {
        var s = Run(
            new[] { T("a", "alice", dur: 4), T("b", "bob", dur: 3) },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Reaction, OffsetSeconds: 2) });

        ById(s, "b").StartSeconds.Should().Be(6); // 4 + 2
    }

    [Fact]
    public void Overlap_Edge_Starts_Inside_From()
    {
        // Both speakers (different) so no collision. Both keep natural durations.
        var s = Run(
            new[] { T("a", "alice", dur: 6), T("b", "bob", dur: 4) },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Overlap, OffsetSeconds: 2) });

        ById(s, "a").StartSeconds.Should().Be(0);
        ById(s, "a").EndSeconds.Should().Be(6);
        ById(s, "a").WasTruncated.Should().BeFalse();
        ById(s, "b").StartSeconds.Should().Be(2);
        ById(s, "b").EndSeconds.Should().Be(6);
    }

    [Fact]
    public void Interrupt_Edge_Truncates_Predecessor()
    {
        var s = Run(
            new[] { T("a", "alice", dur: 6), T("b", "bob", dur: 3) },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Interrupt, OffsetSeconds: 2) });

        ById(s, "a").DurationSeconds.Should().Be(2);
        ById(s, "a").EndSeconds.Should().Be(2);
        ById(s, "a").OriginalDurationSeconds.Should().Be(6);
        ById(s, "a").WasTruncated.Should().BeTrue();
        ById(s, "b").StartSeconds.Should().Be(2);
        ById(s, "b").EndSeconds.Should().Be(5);
    }

    [Fact]
    public void Same_Speaker_Collision_Resolver_Picks_Higher_Intensity()
    {
        // a and b are by the SAME speaker. Overlap edge would normally let them share time;
        // collision resolver shifts the lower-intensity one (a, intensity 0.3) past the higher (b, 0.9).
        var s = Run(
            new[]
            {
                T("a", "alice", dur: 5, intensity: 0.3),
                T("b", "alice", dur: 4, intensity: 0.9),
            },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Overlap, OffsetSeconds: 2) });

        // a starts 0..5, b starts 2..6 -> collision. b wins (higher intensity), a shifts to 6..11.
        ById(s, "b").StartSeconds.Should().Be(2);
        ById(s, "b").EndSeconds.Should().Be(6);
        ById(s, "b").WasShiftedForCollision.Should().BeFalse();
        ById(s, "a").StartSeconds.Should().Be(6);
        ById(s, "a").EndSeconds.Should().Be(11);
        ById(s, "a").WasShiftedForCollision.Should().BeTrue();
    }

    [Fact]
    public void Different_Speakers_Are_Allowed_To_Overlap()
    {
        var s = Run(
            new[]
            {
                T("a", "alice", dur: 5, intensity: 0.3),
                T("b", "bob",   dur: 4, intensity: 0.9),
            },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Overlap, OffsetSeconds: 2) });

        ById(s, "a").WasShiftedForCollision.Should().BeFalse();
        ById(s, "b").WasShiftedForCollision.Should().BeFalse();
        ById(s, "a").StartSeconds.Should().Be(0);
        ById(s, "b").StartSeconds.Should().Be(2);
    }

    [Fact]
    public void Schedule_Is_Sorted_By_Start_Then_TurnId()
    {
        var s = Run(
            new[] { T("z"), T("a"), T("m") },
            System.Array.Empty<ConversationEdge>());

        var ids = s.Turns.Select(t => t.TurnId).ToArray();
        ids.Should().Equal("a", "m", "z"); // all start at 0; tie-break on id ascending
    }

    [Fact]
    public void Schedule_Is_Deterministic()
    {
        var turns = new[]
        {
            T("a", "alice", dur: 4, intensity: 0.4),
            T("b", "bob",   dur: 3, intensity: 0.6),
            T("c", "alice", dur: 2, intensity: 0.5),
        };
        var edges = new[]
        {
            new ConversationEdge("a", "b", ConversationEdgeKind.Reaction, OffsetSeconds: 1),
            new ConversationEdge("b", "c", ConversationEdgeKind.Sequential),
        };
        var x = Run(turns, edges);
        var y = Run(turns, edges);

        y.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void Three_Turn_Reaction_Chain_Schedules_Correctly()
    {
        var s = Run(
            new[]
            {
                T("a", "alice", dur: 3),
                T("b", "bob",   dur: 4),
                T("c", "alice", dur: 2),
            },
            new[]
            {
                new ConversationEdge("a", "b", ConversationEdgeKind.Sequential),
                new ConversationEdge("b", "c", ConversationEdgeKind.Reaction, OffsetSeconds: 1),
            });

        // a: 0..3, b: 3..7, c: 8..10 (reaction +1 from b.End)
        ById(s, "a").StartSeconds.Should().Be(0);
        ById(s, "b").StartSeconds.Should().Be(3);
        ById(s, "c").StartSeconds.Should().Be(8);
        ById(s, "c").EndSeconds.Should().Be(10);
    }

    [Fact]
    public void Schedule_Throws_On_Null_Graph()
    {
        var act = () => ConversationScheduler.Instance.Schedule(null!);
        act.Should().Throw<System.ArgumentNullException>();
    }

    [Fact]
    public void Empty_Graph_Yields_Empty_Schedule()
    {
        var g = ConversationGraph.Create(System.Array.Empty<DialogueTurn>(), System.Array.Empty<ConversationEdge>());
        var s = ConversationScheduler.Instance.Schedule(g);
        s.Turns.Should().BeEmpty();
    }
}
