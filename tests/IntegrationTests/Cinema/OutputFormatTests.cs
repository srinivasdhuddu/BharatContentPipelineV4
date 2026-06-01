// Phase B substrate — OutputFormat exhaustiveness, tiering and Cycles policy.

using System;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using Xunit;

namespace IntegrationTests.Cinema;

[Trait("Phase", "Cinema-B-Substrate-OutputFormat")]
public sealed class OutputFormatTests
{
    [Fact]
    public void Has_Exactly_ThirtyOne_Members_F0_Through_F30()
    {
        var all = Enum.GetValues<OutputFormat>();
        all.Length.Should().Be(OutputFormatExtensions.ExpectedCount);
        OutputFormatExtensions.ExpectedCount.Should().Be(31);
        all.Min(f => (int)f).Should().Be(0);
        all.Max(f => (int)f).Should().Be(30);
    }

    [Fact]
    public void F0_Is_Slideshow_All_Others_Real_Performance()
    {
        OutputFormat.F0Slideshow.DefaultContractTag().Should().Be(PerformanceContractTag.Slideshow);
        foreach (var f in Enum.GetValues<OutputFormat>())
        {
            if (f == OutputFormat.F0Slideshow) continue;
            f.DefaultContractTag().Should().Be(PerformanceContractTag.RealPerformance);
        }
    }

    [Fact]
    public void Cycles_Hero_Pass_Is_Allowed_Only_For_F13_F14_F18_F20()
    {
        var allowed = Enum.GetValues<OutputFormat>().Where(f => f.AllowsCyclesHeroPass()).ToArray();
        allowed.Should().BeEquivalentTo(new[]
        {
            OutputFormat.F13PsychologicalFracture,
            OutputFormat.F14HyperReality,
            OutputFormat.F18RitualCinema,
            OutputFormat.F20CosmicScale,
        });
    }

    [Fact]
    public void Tier_Buckets_Are_Per_Matrix()
    {
        OutputFormat.F0Slideshow.MatrixTier().Should().Be(0);
        OutputFormat.F1FullThreeDRuntime.MatrixTier().Should().Be(1);
        OutputFormat.F8DreamConsciousness.MatrixTier().Should().Be(1);
        OutputFormat.F9MassiveBattlefield.MatrixTier().Should().Be(2);
        OutputFormat.F14HyperReality.MatrixTier().Should().Be(2);
        OutputFormat.F15SingleTakeLiving.MatrixTier().Should().Be(3);
        OutputFormat.F22MythicSymbol.MatrixTier().Should().Be(3);
        OutputFormat.F23LivingDocumentary.MatrixTier().Should().Be(4);
        OutputFormat.F30LivingMythEngine.MatrixTier().Should().Be(4);
    }

    [Fact]
    public void Parse_RoundTrips_For_Every_Member()
    {
        foreach (var f in Enum.GetValues<OutputFormat>())
        {
            OutputFormatExtensions.Parse(f.Tag()).Should().Be(f);
        }
    }

    [Fact]
    public void TryParse_Returns_False_On_Unknown_Or_Empty()
    {
        OutputFormatExtensions.TryParse("F31", out _).Should().BeFalse();
        OutputFormatExtensions.TryParse("F-1", out _).Should().BeFalse();
        OutputFormatExtensions.TryParse("", out _).Should().BeFalse();
        OutputFormatExtensions.TryParse(null, out _).Should().BeFalse();
    }

    [Fact]
    public void Parse_Throws_On_Unknown_With_Reason_Trace()
    {
        Action a = () => OutputFormatExtensions.Parse("F99");
        a.Should().Throw<InvalidOperationException>()
            .WithMessage(OutputFormatExtensions.Ns + "|parse|unknown-tag:F99");
    }
}
