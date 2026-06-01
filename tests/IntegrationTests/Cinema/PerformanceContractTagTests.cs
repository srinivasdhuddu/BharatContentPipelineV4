// Phase B substrate — PerformanceContractTag exhaustiveness, tag slugs,
// parse round-trip, reject-unknown. Closes P1.1 DoD gap for the missing
// dedicated test file.

using System;
using FluentAssertions;
using SharedLibrary.Intelligence.NoIllusion.V1;
using Xunit;

namespace IntegrationTests.Cinema;

[Trait("Phase", "Cinema-B-Substrate-PerformanceContractTag")]
public sealed class PerformanceContractTagTests
{
    [Fact]
    public void Has_Exactly_Two_Members()
    {
        Enum.GetValues<PerformanceContractTag>().Length.Should().Be(PerformanceContractTagExtensions.ExpectedCount);
        PerformanceContractTagExtensions.ExpectedCount.Should().Be(2);
    }

    [Fact]
    public void Tag_Slugs_Are_Stable()
    {
        PerformanceContractTag.Slideshow.Tag().Should().Be("slideshow");
        PerformanceContractTag.RealPerformance.Tag().Should().Be("real-performance");
    }

    [Fact]
    public void Parse_RoundTrips_For_Every_Member()
    {
        foreach (var t in Enum.GetValues<PerformanceContractTag>())
        {
            PerformanceContractTagExtensions.Parse(t.Tag()).Should().Be(t);
        }
    }

    [Fact]
    public void TryParse_Returns_False_On_Unknown_Or_Empty()
    {
        PerformanceContractTagExtensions.TryParse("zoom", out _).Should().BeFalse();
        PerformanceContractTagExtensions.TryParse("", out _).Should().BeFalse();
        PerformanceContractTagExtensions.TryParse(null, out _).Should().BeFalse();
    }

    [Fact]
    public void Parse_Throws_On_Unknown_With_Reason_Trace()
    {
        Action a = () => PerformanceContractTagExtensions.Parse("nope");
        a.Should().Throw<InvalidOperationException>()
            .WithMessage(PerformanceContractTagExtensions.Ns + "|parse|unknown-tag:nope");
    }

    [Fact]
    public void Cast_Of_Unknown_Int_Throws_From_Tag()
    {
        var rogue = (PerformanceContractTag)999;
        Action a = () => rogue.Tag();
        a.Should().Throw<InvalidOperationException>()
            .WithMessage(PerformanceContractTagExtensions.Ns + "|unknown-contract");
    }
}
