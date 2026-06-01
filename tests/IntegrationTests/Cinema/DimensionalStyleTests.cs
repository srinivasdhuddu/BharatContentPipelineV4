// Phase B substrate — DimensionalStyle exhaustiveness + tag slugs.

using System;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using Xunit;

namespace IntegrationTests.Cinema;

[Trait("Phase", "Cinema-B-Substrate-DimensionalStyle")]
public sealed class DimensionalStyleTests
{
    [Fact]
    public void Has_Exactly_Eight_Members()
    {
        Enum.GetValues<DimensionalStyle>().Length.Should().Be(DimensionalStyleExtensions.ExpectedCount);
        DimensionalStyleExtensions.ExpectedCount.Should().Be(8);
    }

    [Fact]
    public void Tag_Slugs_Match_Matrix_Verbatim()
    {
        DimensionalStyle.Dim3DFull.Tag().Should().Be("dim-3d-full");
        DimensionalStyle.Dim25DParallax.Tag().Should().Be("dim-2.5d-parallax");
        DimensionalStyle.Dim3DPlus25D.Tag().Should().Be("dim-3d-plus-2.5d");
        DimensionalStyle.Dim2DFlat.Tag().Should().Be("dim-2d-flat");
        DimensionalStyle.DimStereo3DSbs.Tag().Should().Be("dim-stereo-3d-sbs");
        DimensionalStyle.DimStereo3DAnaglyph.Tag().Should().Be("dim-stereo-3d-anaglyph");
        DimensionalStyle.DimDepthRgbPair.Tag().Should().Be("dim-depth-rgb-pair");
        DimensionalStyle.DimVolumetricLight.Tag().Should().Be("dim-volumetric-light");
    }

    [Fact]
    public void Parse_RoundTrips_For_Every_Member()
    {
        foreach (var s in Enum.GetValues<DimensionalStyle>())
        {
            DimensionalStyleExtensions.Parse(s.Tag()).Should().Be(s);
        }
    }

    [Fact]
    public void TryParse_Returns_False_On_Unknown_Or_Empty()
    {
        DimensionalStyleExtensions.TryParse("dim-3d", out _).Should().BeFalse();
        DimensionalStyleExtensions.TryParse("", out _).Should().BeFalse();
        DimensionalStyleExtensions.TryParse(null, out _).Should().BeFalse();
    }

    [Fact]
    public void Parse_Throws_On_Unknown_With_Reason_Trace()
    {
        Action a = () => DimensionalStyleExtensions.Parse("dim-nope");
        a.Should().Throw<InvalidOperationException>()
            .WithMessage(DimensionalStyleExtensions.Ns + "|parse|unknown-tag:dim-nope");
    }
}
