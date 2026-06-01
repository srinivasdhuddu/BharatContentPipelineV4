using System;
using FluentAssertions;
using NarrativeService.Services.Audience;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Seeds;
using SharedLibrary.Narrative.State;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.NarrativeService.Audience;

/// <summary>BNOS Phase I §H-4 — pins the pure trace collector.</summary>
public sealed class AudienceTraceCollectorTests
{
    private static readonly Guid PlanId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid JobId  = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static System.Collections.Generic.IReadOnlyList<NarrativeState> RunVm(SharedLibrary.Narrative.Graph.NarrativeGraph graph)
    {
        var vm = new NarrativeVm();
        return vm.Run(graph).Trajectory;
    }

    [Fact]
    public void Collect_Empty_Trajectory_Returns_Empty()
    {
        var sim = new DeterministicAudienceSimulator();
        var graph = FishermanStormSeed.Build();
        var items = AudienceTraceCollector.Collect(sim, graph,
            System.Array.Empty<NarrativeState>(), PlanId, JobId);
        items.Should().BeEmpty();
    }

    [Fact]
    public void Collect_Produces_One_Item_Per_VM_Step()
    {
        var sim = new DeterministicAudienceSimulator();
        var graph = FishermanStormSeed.Build();
        var traj  = RunVm(graph);

        var items = AudienceTraceCollector.Collect(sim, graph, traj, PlanId, JobId);

        items.Should().HaveCount(traj.Count);
        for (var i = 0; i < items.Count; i++)
        {
            items[i].StepIndex.Should().Be(i);
            items[i].NarrativePlanId.Should().Be(PlanId);
            items[i].JobId.Should().Be(JobId);
            items[i].SimulatorName.Should().Be("deterministic-audience-v1");
            items[i].Engagement.Should().BeInRange(0d, 1d);
            items[i].EmotionalResonance.Should().BeInRange(0d, 1d);
            items[i].CognitiveLoad.Should().BeInRange(0d, 1d);
            items[i].Fatigue.Should().BeInRange(0d, 1d);
        }
    }

    [Fact]
    public void Collect_Step_CurrentTime_Matches_Trajectory()
    {
        var sim = new DeterministicAudienceSimulator();
        var graph = FishermanStormSeed.Build();
        var traj  = RunVm(graph);

        var items = AudienceTraceCollector.Collect(sim, graph, traj, PlanId, JobId);
        for (var i = 0; i < items.Count; i++)
            items[i].CurrentTimeSeconds.Should().Be(traj[i].CurrentTimeSeconds);
    }

    [Fact]
    public void Collect_Is_Deterministic()
    {
        var sim = new DeterministicAudienceSimulator();
        var graph = FishermanStormSeed.Build();
        var traj  = RunVm(graph);

        var a = AudienceTraceCollector.Collect(sim, graph, traj, PlanId, JobId);
        var b = AudienceTraceCollector.Collect(sim, graph, traj, PlanId, JobId);
        a.Should().BeEquivalentTo(b);
    }

    [Fact]
    public void Collect_Throws_On_Empty_PlanId()
    {
        var sim = new DeterministicAudienceSimulator();
        var graph = FishermanStormSeed.Build();
        var traj  = RunVm(graph);
        Action act = () => AudienceTraceCollector.Collect(sim, graph, traj, Guid.Empty, JobId);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Collect_Throws_On_Null_Simulator()
    {
        var graph = FishermanStormSeed.Build();
        var traj  = RunVm(graph);
        Action act = () => AudienceTraceCollector.Collect(null!, graph, traj, PlanId, JobId);
        act.Should().Throw<ArgumentNullException>();
    }
}
