using System;
using System.Collections.Immutable;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.Seeds;
using Xunit;

namespace IntegrationTests.Narrative.Script;

public sealed class NarrativePlanTests
{
    private static ScriptScene MakeScene(string planId, int order, string id, int duration) =>
        new(
            Id: id,
            NarrativePlanId: planId,
            OrderInPlan: order,
            Title: id,
            DurationSeconds: duration,
            Phase: NarrativePhase.Setup,
            Emotion: "calm",
            CharacterIds: ImmutableArray<string>.Empty,
            Beats: ImmutableArray<Beat>.Empty,
            NarrativeNodeId: null);

    [Fact]
    public void Create_ComputesTotalDuration_AsSumOfScenes()
    {
        var graph = FishermanStormSeed.Build();
        var planId = "plan-fisherman";
        var scenes = ImmutableArray.Create(
            MakeScene(planId, 0, "s0", 360),
            MakeScene(planId, 1, "s1", 540),
            MakeScene(planId, 2, "s2", 300));

        var plan = NarrativePlan.Create(planId, "Fisherman", "A fisherman lost at sea.", scenes, graph);

        plan.TotalDurationSeconds.Should().Be(360 + 540 + 300);
        plan.Scenes.Should().HaveCount(3);
    }

    [Fact]
    public void Create_RejectsNonContiguousOrder()
    {
        var planId = "plan-x";
        var scenes = ImmutableArray.Create(
            MakeScene(planId, 0, "s0", 60),
            MakeScene(planId, 2, "s1", 60));

        Action act = () => NarrativePlan.Create(
            planId, "x", "x", scenes, FishermanStormSeed.Build());

        act.Should().Throw<ArgumentException>().WithMessage("*contiguous*");
    }

    [Fact]
    public void Create_RejectsMismatchedNarrativePlanId()
    {
        var scenes = ImmutableArray.Create(
            MakeScene("OTHER", 0, "s0", 60));

        Action act = () => NarrativePlan.Create(
            "plan-x", "x", "x", scenes, FishermanStormSeed.Build());

        act.Should().Throw<ArgumentException>()
            .WithMessage("*NarrativePlanId*");
    }
}
