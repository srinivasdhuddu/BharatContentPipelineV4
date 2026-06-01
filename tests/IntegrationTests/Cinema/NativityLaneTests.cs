// Phase B substrate — NativityLane exhaustiveness + tag stability.

using System;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using Xunit;

namespace IntegrationTests.Cinema;

[Trait("Phase", "Cinema-B-Substrate-NativityLane")]
public sealed class NativityLaneTests
{
    [Fact]
    public void Has_Exactly_Seventeen_Members()
    {
        Enum.GetValues<NativityLane>().Length.Should().Be(NativityLaneExtensions.ExpectedCount);
        NativityLaneExtensions.ExpectedCount.Should().Be(17);
    }

    [Fact]
    public void Tag_Is_Zero_Padded_N_Prefixed()
    {
        NativityLane.N01Telugu.Tag().Should().Be("N01");
        NativityLane.N09Punjabi.Tag().Should().Be("N09");
        NativityLane.N12EnglishIN.Tag().Should().Be("N12");
        NativityLane.N17Nepali.Tag().Should().Be("N17");
    }

    [Fact]
    public void Parse_RoundTrips_For_Every_Member()
    {
        foreach (var l in Enum.GetValues<NativityLane>())
        {
            NativityLaneExtensions.Parse(l.Tag()).Should().Be(l);
        }
    }

    [Fact]
    public void TryParse_Returns_False_On_Unknown_Or_Empty()
    {
        NativityLaneExtensions.TryParse("N00", out _).Should().BeFalse();
        NativityLaneExtensions.TryParse("N18", out _).Should().BeFalse();
        NativityLaneExtensions.TryParse("N1", out _).Should().BeFalse();
        NativityLaneExtensions.TryParse("", out _).Should().BeFalse();
        NativityLaneExtensions.TryParse(null, out _).Should().BeFalse();
    }

    [Fact]
    public void Parse_Throws_On_Unknown_With_Reason_Trace()
    {
        Action a = () => NativityLaneExtensions.Parse("N42");
        a.Should().Throw<InvalidOperationException>()
            .WithMessage(NativityLaneExtensions.Ns + "|parse|unknown-tag:N42");
    }
}
