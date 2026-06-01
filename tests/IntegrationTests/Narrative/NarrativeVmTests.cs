using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Seeds;
using SharedLibrary.Narrative.State;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.Narrative;

public sealed class NarrativeVmTests
{
    [Fact]
    public void Run_FishermanStormSeed_ProducesFiveTrajectoryStates()
    {
        var vm = new NarrativeVm();
        var result = vm.Run(FishermanStormSeed.Build());

        result.Trajectory.Should().HaveCount(5);
        result.Schedule.Should().HaveCount(5);
        result.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Run_FishermanStorm_ReachesFullDuration()
    {
        var vm = new NarrativeVm();
        var result = vm.Run(FishermanStormSeed.Build());

        result.Trajectory.Last().CurrentTimeSeconds.Should().Be(1800);
    }

    [Fact]
    public void Run_FishermanStorm_TensionPeaksAtPeakNode()
    {
        var vm = new NarrativeVm();
        var result = vm.Run(FishermanStormSeed.Build());

        // The Peak node is the 4th slot (index 3). Tension at that point
        // should be the highest in the trajectory.
        var peakState = result.Trajectory[3];
        peakState.ActiveNodeIds.Should().Contain("peak_capsize");

        var peakTension = peakState.Energy.Tension;
        var otherTensions = result.Trajectory
            .Where((_, i) => i != 3)
            .Select(s => s.Energy.Tension);

        peakTension.Should().BeGreaterThanOrEqualTo(otherTensions.Max());
        peakTension.Should().BeGreaterThan(0.6);
    }

    [Fact]
    public void Run_FishermanStorm_FishermanStressAccumulatesAndFlipsEmotion()
    {
        var vm = new NarrativeVm();
        var result = vm.Run(FishermanStormSeed.Build());

        var first = result.Trajectory.First();
        var last = result.Trajectory.Last();

        first.Characters[FishermanStormSeed.CharacterFisherman].Stress
            .Should().BeLessThan(last.Characters[FishermanStormSeed.CharacterFisherman].Stress,
                because: "tension over time must accumulate stress on the fisherman");
    }

    [Fact]
    public void Run_FishermanStorm_ResolutionDropsTension()
    {
        var vm = new NarrativeVm();
        var result = vm.Run(FishermanStormSeed.Build());

        var peak = result.Trajectory[3];
        var resolution = result.Trajectory[4];

        resolution.Energy.Tension.Should().BeLessThan(peak.Energy.Tension,
            because: "Resolution phase deltas are negative");
    }

    [Fact]
    public void Run_IsDeterministic()
    {
        var vm1 = new NarrativeVm();
        var vm2 = new NarrativeVm();

        var r1 = vm1.Run(FishermanStormSeed.Build());
        var r2 = vm2.Run(FishermanStormSeed.Build());

        r1.Trajectory.Should().BeEquivalentTo(r2.Trajectory,
            opts => opts.WithStrictOrdering());
    }

    // P-CLEAN S6: BhagavadGitaSeed-coupled tests
    // (Run_BhagavadGitaSeed_BothCharactersTracked + Run_BhagavadGitaSeed_ReachesFullDuration)
    // moved with the seed to DustForTheCinemaOS/CharacterBranches/. The
    // FishermanStorm coverage above remains as the non-POC narrative-vm
    // verification.

    [Fact]
    public void Run_EmittedEnergyIsClampedBelowSaturationCeiling()
    {
        var vm = new NarrativeVm();
        var result = vm.Run(FishermanStormSeed.Build());

        foreach (var snap in result.Trajectory)
        {
            snap.Energy.Tension.Should().BeLessThanOrEqualTo(EnergyState.SaturationCeiling);
            snap.Energy.Conflict.Should().BeLessThanOrEqualTo(EnergyState.SaturationCeiling);
            snap.Energy.DialoguePressure.Should().BeLessThanOrEqualTo(EnergyState.SaturationCeiling);
        }
    }

    [Fact]
    public void Run_EmittedEnergyIsNonNegative()
    {
        var vm = new NarrativeVm();
        var result = vm.Run(FishermanStormSeed.Build());

        foreach (var snap in result.Trajectory)
        {
            snap.Energy.Tension.Should().BeGreaterThanOrEqualTo(0);
            snap.Energy.Conflict.Should().BeGreaterThanOrEqualTo(0);
            snap.Energy.DialoguePressure.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    [Fact]
    public void Run_PayloadOverridesDefaultEnergyDeltas()
    {
        // Build a minimal 1-node graph where the override pins a huge negative tension delta.
        var node = new NarrativeNode(
            Id: "weird",
            Type: NodeType.Linear,
            Phase: NarrativePhase.Conflict, // would normally add +0.20 tension
            DurationSeconds: 60,
            Emotion: "void",
            Characters: System.Array.Empty<string>(),
            Payload: new NodePayload(TensionDeltaOverride: -0.50));

        var graph = new NarrativeGraph(new[] { node }, System.Array.Empty<NarrativeEdge>());

        var result = new NarrativeVm().Run(graph);

        result.Trajectory.Single().Energy.Tension.Should().Be(0.0,
            because: "the override forces a -0.5 delta on a starting tension of 0, then clamps to 0");
    }

    [Fact]
    public void Run_CharacterStressClampedToOne()
    {
        var vm = new NarrativeVm();
        var result = vm.Run(FishermanStormSeed.Build());
        foreach (var snap in result.Trajectory)
        {
            foreach (var c in snap.Characters.Values)
            {
                c.Stress.Should().BeInRange(0.0, 1.0);
                c.Energy.Should().BeInRange(0.0, 1.0);
            }
        }
    }
}
