using FluentAssertions;
using SharedLibrary.Narrative.Seeds;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.Narrative;

public sealed class TensionCollapseValidatorTests
{
    [Fact]
    public void Validator_DoesNotFire_WhenStoryStaysAboveFloor()
    {
        var vm = new NarrativeVm();
        var validators = new INarrativeValidator[] { new TensionCollapseValidator() };

        var run = () => vm.Run(FishermanStormSeed.Build(), validators);

        run.Should().NotThrow(because: "the canonical fisherman seed sustains tension");
    }

    [Fact]
    public void Validator_HardFails_OnCollapsedSeed()
    {
        var vm = new NarrativeVm();
        var validators = new INarrativeValidator[] { new TensionCollapseValidator() };

        var run = () => vm.Run(FishermanStormSeed.BuildCollapsed(), validators);

        run.Should()
           .Throw<NarrativeVmException>()
           .Where(ex => ex.ValidatorLabel == "tension-collapse")
           .WithMessage("*tension collapse*");
    }

    [Fact]
    public void Validator_RespectsCustomThresholds()
    {
        // A very strict validator (Tension floor = 0.99) trips on the canonical seed.
        var vm = new NarrativeVm();
        var validators = new INarrativeValidator[]
        {
            new TensionCollapseValidator(tensionFloor: 0.99, afterSeconds: 100),
        };

        var run = () => vm.Run(FishermanStormSeed.Build(), validators);

        run.Should().Throw<NarrativeVmException>();
    }

    [Fact]
    public void Validator_CarriesNodeIdAndTimeOnException()
    {
        var vm = new NarrativeVm();
        var validators = new INarrativeValidator[] { new TensionCollapseValidator() };

        try
        {
            vm.Run(FishermanStormSeed.BuildCollapsed(), validators);
            Assert.Fail("Expected NarrativeVmException was not thrown.");
        }
        catch (NarrativeVmException ex)
        {
            ex.NodeId.Should().NotBeNullOrEmpty();
            ex.CurrentTimeSeconds.Should().BeGreaterThan(900);
        }
    }
}
