// Phase B substrate — StoryCategory exhaustiveness + tag stability.

using System;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using Xunit;

namespace IntegrationTests.Cinema;

[Trait("Phase", "Cinema-B-Substrate-StoryCategory")]
public sealed class StoryCategoryTests
{
    [Fact]
    public void Has_Exactly_Thirteen_Members()
    {
        Enum.GetValues<StoryCategory>().Length.Should().Be(StoryCategoryExtensions.ExpectedCount);
        StoryCategoryExtensions.ExpectedCount.Should().Be(13);
    }

    [Fact]
    public void Tag_Is_T_Prefixed_And_Stable()
    {
        StoryCategory.T1NewsShortForm.Tag().Should().Be("T1");
        StoryCategory.T7KrishnaArjunaMythology.Tag().Should().Be("T7");
        StoryCategory.T13HeroShotRealism.Tag().Should().Be("T13");
    }

    [Fact]
    public void Parse_RoundTrips_For_Every_Member()
    {
        foreach (var c in Enum.GetValues<StoryCategory>())
        {
            StoryCategoryExtensions.Parse(c.Tag()).Should().Be(c);
        }
    }

    [Fact]
    public void TryParse_Returns_False_On_Unknown_Or_Empty()
    {
        StoryCategoryExtensions.TryParse("T0", out _).Should().BeFalse();
        StoryCategoryExtensions.TryParse("T14", out _).Should().BeFalse();
        StoryCategoryExtensions.TryParse("", out _).Should().BeFalse();
        StoryCategoryExtensions.TryParse(null, out _).Should().BeFalse();
    }

    [Fact]
    public void Parse_Throws_On_Unknown_With_Reason_Trace()
    {
        Action a = () => StoryCategoryExtensions.Parse("T99");
        a.Should().Throw<InvalidOperationException>()
            .WithMessage(StoryCategoryExtensions.Ns + "|parse|unknown-tag:T99");
    }
}
