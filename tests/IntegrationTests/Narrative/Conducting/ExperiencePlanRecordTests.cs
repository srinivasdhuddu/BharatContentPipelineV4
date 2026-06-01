using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Conversation;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.Narrative.Conducting;

/// <summary>BNOS Commit 7 — tests for the <see cref="ExperiencePlan"/> + <see cref="ConductionRequest"/> records.</summary>
public class ExperiencePlanRecordTests
{
    [Fact]
    public void ExperiencePlan_Holds_All_Layer_Outputs()
    {
        var p = new ExperiencePlan(
            PlanId: "plan_1",
            StyleProfileName: "Hollywood",
            ExecutionSlots: System.Array.Empty<ExecutionSlot>(),
            Shots: System.Array.Empty<Shot>(),
            ConversationSchedule: null,
            TotalDurationSeconds: 42);

        p.PlanId.Should().Be("plan_1");
        p.StyleProfileName.Should().Be("Hollywood");
        p.ExecutionSlots.Should().BeEmpty();
        p.Shots.Should().BeEmpty();
        p.ConversationSchedule.Should().BeNull();
        p.TotalDurationSeconds.Should().Be(42);
    }

    [Fact]
    public void ExperiencePlan_Records_Are_Value_Equal()
    {
        var a = new ExperiencePlan("p", "S", System.Array.Empty<ExecutionSlot>(), System.Array.Empty<Shot>(), null, 0);
        var b = new ExperiencePlan("p", "S", System.Array.Empty<ExecutionSlot>(), System.Array.Empty<Shot>(), null, 0);
        a.Should().Be(b);
    }

    [Fact]
    public void ConductionRequest_Defaults_ConversationGraph_And_Alignments_To_Null()
    {
        var plan = TestNarrativePlanBuilder.Linear("p1");
        var req = new ConductionRequest(plan, System.Array.Empty<Beat>(), "Hollywood");
        req.ConversationGraph.Should().BeNull();
        req.AlignmentsByTurnId.Should().BeNull();
    }

    [Fact]
    public void ConductionRequest_Carries_Optional_Conversation_Graph_And_Alignments()
    {
        var plan = TestNarrativePlanBuilder.Linear("p1");
        var convo = ConversationGraph.Create(
            new[] { new DialogueTurn("t0", "b", "a", "x", "calm", 0.5, 3) },
            System.Array.Empty<ConversationEdge>());
        var alignments = new Dictionary<string, AlignedTurn>
        {
            ["t0"] = new AlignedTurn("t0", new[] { new Phoneme("X", 0, 1) }, 7, 3, 4)
        };

        var req = new ConductionRequest(plan, System.Array.Empty<Beat>(), "Hollywood", convo, alignments);

        req.ConversationGraph.Should().BeSameAs(convo);
        req.AlignmentsByTurnId.Should().NotBeNull();
        req.AlignmentsByTurnId!["t0"].ActualDurationSeconds.Should().Be(7);
    }
}
