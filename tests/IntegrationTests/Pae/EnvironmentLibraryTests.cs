// Bharat Cinema OS - PAE - EnvironmentLibrary §3.3a tests.
//
// Mirrors the MaterialLibrary test surface. Coverage:
//   Resolve returns each locked archetype with the canonical name.
//   All() returns the five ids in declared order.
//   Out-of-range cast throws rcos.env|unknown-archetype.
//   RecipeHash is stable, 64-hex-chars, pairwise distinct.
//   Per-archetype invariants documented in the §3.3 prose:
//     ForestPond has negative ground elevation (pond cutout).
//     PalaceHall has zero fog and indoor sky tint (dark blue).
//     VillageSquare has the highest prop density.
//     MountainValley has the largest ground extent.

using System;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Environment-Library")]
public sealed class EnvironmentLibraryTests
{
    [Theory]
    [InlineData(EnvironmentArchetypeId.ForestPond, "forest-pond")]
    [InlineData(EnvironmentArchetypeId.VillageSquare, "village-square")]
    [InlineData(EnvironmentArchetypeId.TempleCourtyard, "temple-courtyard")]
    [InlineData(EnvironmentArchetypeId.PalaceHall, "palace-hall")]
    [InlineData(EnvironmentArchetypeId.MountainValley, "mountain-valley")]
    public void Resolve_ReturnsLockedArchetype(EnvironmentArchetypeId id, string expectedName)
    {
        var r = EnvironmentLibrary.Resolve(id);
        r.Id.Should().Be(id);
        r.Name.Should().Be(expectedName);
        r.Schema.Should().Be(EnvironmentRecipe.SchemaTag);
    }

    [Fact]
    public void All_ReturnsFiveArchetypesInDeclaredOrder()
    {
        var ids = EnvironmentLibrary.All();
        ids.Should().HaveCount(5);
        ids[0].Should().Be(EnvironmentArchetypeId.ForestPond);
        ids[1].Should().Be(EnvironmentArchetypeId.VillageSquare);
        ids[2].Should().Be(EnvironmentArchetypeId.TempleCourtyard);
        ids[3].Should().Be(EnvironmentArchetypeId.PalaceHall);
        ids[4].Should().Be(EnvironmentArchetypeId.MountainValley);
    }

    [Fact]
    public void Resolve_UnknownArchetype_Throws()
    {
        Action act = () => EnvironmentLibrary.Resolve((EnvironmentArchetypeId)999);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("rcos.env|unknown-archetype*");
    }

    [Fact]
    public void RecipeHash_IsStable()
    {
        foreach (var id in EnvironmentLibrary.All())
        {
            var h1 = EnvironmentLibrary.RecipeHash(id);
            var h2 = EnvironmentLibrary.RecipeHash(id);
            h2.Should().Be(h1);
        }
    }

    [Fact]
    public void RecipeHash_IsSixtyFourHexChars()
    {
        foreach (var id in EnvironmentLibrary.All())
        {
            var h = EnvironmentLibrary.RecipeHash(id);
            h.Should().HaveLength(64);
            h.Should().MatchRegex("^[0-9A-Fa-f]{64}$");
        }
    }

    [Fact]
    public void RecipeHash_DistinctAcrossAllFiveArchetypes()
    {
        var hashes = EnvironmentLibrary.All()
            .Select(EnvironmentLibrary.RecipeHash)
            .ToArray();
        hashes.Distinct().Should().HaveCount(5);
    }

    [Fact]
    public void ForestPond_HasNegativeGroundElevation()
    {
        var r = EnvironmentLibrary.Resolve(EnvironmentArchetypeId.ForestPond);
        r.GroundElevationCm.Should().BeLessThan(0,
            "the pond cutout requires a sunken ground plane");
    }

    [Fact]
    public void PalaceHall_HasZeroFogAndDarkSkyTint()
    {
        var r = EnvironmentLibrary.Resolve(EnvironmentArchetypeId.PalaceHall);
        r.FogDensityMilli.Should().Be(0, "indoor hall has no atmospheric fog");
        // Dark indoor backdrop — sum of RGB channels is small.
        (r.SkyTintR + r.SkyTintG + r.SkyTintB).Should().BeLessThan(120);
    }

    [Fact]
    public void VillageSquare_HasHighestPropDensity()
    {
        var villageDensity = EnvironmentLibrary
            .Resolve(EnvironmentArchetypeId.VillageSquare)
            .PropDensityPerHundredM2;
        foreach (var id in EnvironmentLibrary.All())
        {
            if (id == EnvironmentArchetypeId.VillageSquare) continue;
            EnvironmentLibrary.Resolve(id).PropDensityPerHundredM2
                .Should().BeLessThan(villageDensity);
        }
    }

    [Fact]
    public void MountainValley_HasLargestGroundExtent()
    {
        var mountainExtent = EnvironmentLibrary
            .Resolve(EnvironmentArchetypeId.MountainValley)
            .GroundExtentCm;
        foreach (var id in EnvironmentLibrary.All())
        {
            if (id == EnvironmentArchetypeId.MountainValley) continue;
            EnvironmentLibrary.Resolve(id).GroundExtentCm
                .Should().BeLessThan(mountainExtent);
        }
    }
}
