using FluentAssertions;
using SharedLibrary.Narrative.Conversation;
using Xunit;

namespace IntegrationTests.Narrative.Conversation;

/// <summary>BNOS Commit 5 — tests for <see cref="ConversationGraph.Create"/> validation.</summary>
public class ConversationGraphTests
{
    private static DialogueTurn T(string id, string speaker = "a", int dur = 4, double intensity = 0.5) =>
        new(id, BeatId: "b", SpeakerCharacterId: speaker, Text: "x", Emotion: "calm",
            EmotionIntensity: intensity, DurationSeconds: dur);

    [Fact]
    public void Create_With_Valid_Linear_Chain_Succeeds()
    {
        var turns = new[] { T("a"), T("b") };
        var edges = new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Sequential) };

        var g = ConversationGraph.Create(turns, edges);

        g.Turns.Should().HaveCount(2);
        g.Edges.Should().HaveCount(1);
    }

    [Fact]
    public void Create_Rejects_Duplicate_Turn_Id()
    {
        var act = () => ConversationGraph.Create(new[] { T("a"), T("a") }, System.Array.Empty<ConversationEdge>());
        act.Should().Throw<System.ArgumentException>().WithMessage("*Duplicate*");
    }

    [Fact]
    public void Create_Rejects_Self_Loop()
    {
        var act = () => ConversationGraph.Create(
            new[] { T("a") },
            new[] { new ConversationEdge("a", "a", ConversationEdgeKind.Sequential) });
        act.Should().Throw<System.ArgumentException>().WithMessage("*Self-loop*");
    }

    [Fact]
    public void Create_Rejects_Dangling_Edge()
    {
        var act = () => ConversationGraph.Create(
            new[] { T("a") },
            new[] { new ConversationEdge("a", "ghost", ConversationEdgeKind.Sequential) });
        act.Should().Throw<System.ArgumentException>().WithMessage("*ghost*");
    }

    [Fact]
    public void Create_Rejects_Multiple_Inbound_Edges()
    {
        var act = () => ConversationGraph.Create(
            new[] { T("a"), T("b"), T("c") },
            new[]
            {
                new ConversationEdge("a", "c", ConversationEdgeKind.Sequential),
                new ConversationEdge("b", "c", ConversationEdgeKind.Sequential),
            });
        act.Should().Throw<System.ArgumentException>().WithMessage("*more than one inbound*");
    }

    [Fact]
    public void Create_Rejects_Cycle()
    {
        var turns = new[] { T("a"), T("b"), T("c") };
        // Build a chain a->b, b->c — then we'd need c->a to cycle, but c->a violates single-inbound on a only
        // if we drop the existing root status. Use a cycle that avoids multi-inbound: a->b, b->a.
        var edges = new[]
        {
            new ConversationEdge("a", "b", ConversationEdgeKind.Sequential),
            new ConversationEdge("b", "a", ConversationEdgeKind.Sequential),
        };
        var act = () => ConversationGraph.Create(turns, edges);
        act.Should().Throw<System.ArgumentException>().WithMessage("*Cycle*");
    }

    [Fact]
    public void Create_Rejects_Overlap_With_Zero_Offset()
    {
        var act = () => ConversationGraph.Create(
            new[] { T("a", dur: 5), T("b") },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Overlap, OffsetSeconds: 0) });
        act.Should().Throw<System.ArgumentException>().WithMessage("*Overlap*");
    }

    [Fact]
    public void Create_Rejects_Interrupt_With_Offset_Equal_To_From_Duration()
    {
        var act = () => ConversationGraph.Create(
            new[] { T("a", dur: 5), T("b") },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Interrupt, OffsetSeconds: 5) });
        act.Should().Throw<System.ArgumentException>().WithMessage("*Interrupt*");
    }

    [Fact]
    public void Create_Rejects_Reaction_With_Negative_Offset()
    {
        var act = () => ConversationGraph.Create(
            new[] { T("a"), T("b") },
            new[] { new ConversationEdge("a", "b", ConversationEdgeKind.Reaction, OffsetSeconds: -1) });
        act.Should().Throw<System.ArgumentException>().WithMessage("*Reaction*");
    }

    [Fact]
    public void Create_Rejects_NonPositive_Duration()
    {
        var act = () => ConversationGraph.Create(new[] { T("a", dur: 0) }, System.Array.Empty<ConversationEdge>());
        act.Should().Throw<System.ArgumentException>().WithMessage("*DurationSeconds*");
    }

    [Fact]
    public void Create_Rejects_Intensity_Out_Of_Unit_Interval()
    {
        var act = () => ConversationGraph.Create(new[] { T("a", intensity: 1.5) }, System.Array.Empty<ConversationEdge>());
        act.Should().Throw<System.ArgumentException>().WithMessage("*EmotionIntensity*");
    }
}
