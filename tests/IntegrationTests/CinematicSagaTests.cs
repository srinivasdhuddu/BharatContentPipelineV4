using System.Linq;
using SharedLibrary.Cinematic3D;
using SharedLibrary.Parallax;
using Xunit;

namespace IntegrationTests;

public class CharacterIdentityRegistryTests
{
    [Fact]
    public void Resolve_Same_Inputs_Yield_Same_IdentityHash()
    {
        var a = CharacterIdentityRegistry.Resolve("scholar", "modern");
        var b = CharacterIdentityRegistry.Resolve("scholar", "modern");
        Assert.Equal(a.IdentityHash, b.IdentityHash);
        Assert.Equal(a.Features, b.Features);
    }

    [Fact]
    public void Different_Archetype_Or_Outfit_Yield_Different_Hash()
    {
        var a = CharacterIdentityRegistry.Resolve("scholar", "modern");
        var b = CharacterIdentityRegistry.Resolve("scholar", "uniform");
        var c = CharacterIdentityRegistry.Resolve("merchant", "modern");
        Assert.NotEqual(a.IdentityHash, b.IdentityHash);
        Assert.NotEqual(a.IdentityHash, c.IdentityHash);
    }

    [Fact]
    public void All_Returns_Twelve_Distinct_Identities()
    {
        var all = CharacterIdentityRegistry.All();
        Assert.Equal(12, all.Count);
        Assert.Equal(12, all.Select(x => x.IdentityHash).Distinct().Count());
    }

    [Fact]
    public void DriftScore_Same_Identity_Is_Zero()
    {
        var a = CharacterIdentityRegistry.Resolve("athlete", "uniform");
        Assert.Equal(0.0, CharacterIdentityRegistry.DriftScore(a, a), 12);
    }

    [Fact]
    public void DriftScore_Different_Identity_Is_Positive_And_Bounded()
    {
        var a = CharacterIdentityRegistry.Resolve("athlete", "uniform");
        var b = CharacterIdentityRegistry.Resolve("merchant", "traditional");
        double d = CharacterIdentityRegistry.DriftScore(a, b);
        Assert.True(d > 0);
        Assert.True(d <= 1.0);
    }

    [Fact]
    public void Unknown_Archetype_Or_Outfit_Throws()
    {
        Assert.Throws<System.ArgumentException>(() => CharacterIdentityRegistry.Resolve("ninja", "modern"));
        Assert.Throws<System.ArgumentException>(() => CharacterIdentityRegistry.Resolve("scholar", "spacesuit"));
    }
}

public class LightingPresetsTests
{
    [Fact]
    public void All_Named_Presets_Are_Resolvable_And_Hashed()
    {
        foreach (var name in LightingPresets.Names)
        {
            var p = LightingPresets.Get(name);
            Assert.Equal(name, p.Name);
            Assert.False(string.IsNullOrEmpty(p.Hash));
        }
    }

    [Fact]
    public void Different_Presets_Have_Different_Hashes()
    {
        var a = LightingPresets.Get("three-point");
        var b = LightingPresets.Get("rim");
        Assert.NotEqual(a.Hash, b.Hash);
    }
}

public class ShotLanguageSelectorTests
{
    [Fact]
    public void Train_Is_Deterministic_And_Picks_Sensible_Shots()
    {
        var p1 = ShotLanguageSelector.Train();
        var p2 = ShotLanguageSelector.Train();
        Assert.Equal(p1.GreedyAction, p2.GreedyAction);
        Assert.Equal(4, p1.StateToShot.Count);
        // Reveal state should not pick "wide" (low reward).
        Assert.NotEqual("wide", p1.StateToShot[2]);
    }

    [Fact]
    public void RoleForShot_Maps_Buckets_Monotonically()
    {
        Assert.Equal(0, ShotLanguageSelector.RoleForShot(0, 8));   // intro
        Assert.Equal(3, ShotLanguageSelector.RoleForShot(7, 8));   // resolution
    }
}

public class CinematicSagaTests
{
    private static CinematicRequest Req(int seed, bool hybrid) => new(
        JobId: "cine-x", Seed: seed,
        Prompts: new[] { "intro", "body-a", "body-b", "outro" },
        Archetype: "scholar", Outfit: "modern",
        LightingName: "three-point", Hybrid: hybrid,
        Width: 320, Height: 180, Fps: 24);

    private static CinematicSaga Build()
        => new(new FakeBlenderRunner(), new ParallaxSaga(new FakeDepthEstimator()));

    [Fact]
    public void Plan_Same_Seed_Produces_Identical_ManifestHash_3D_Mode()
    {
        var s = Build();
        var a = s.Plan(Req(1234, hybrid: false));
        var b = s.Plan(Req(1234, hybrid: false));
        Assert.Equal(a.ManifestHash, b.ManifestHash);
        Assert.Equal("3d", a.Mode);
        Assert.Null(a.BackgroundParallaxHash);
    }

    [Fact]
    public void Plan_Hybrid_Embeds_Parallax_Background_Hash()
    {
        var s = Build();
        var m = s.Plan(Req(1234, hybrid: true));
        Assert.Equal("3d+2.5d", m.Mode);
        Assert.False(string.IsNullOrEmpty(m.BackgroundParallaxHash));
    }

    [Fact]
    public void Plan_Different_Seed_Or_Mode_Produces_Different_Hash()
    {
        var s = Build();
        var a = s.Plan(Req(1234, hybrid: false));
        var b = s.Plan(Req(9999, hybrid: false));
        var c = s.Plan(Req(1234, hybrid: true));
        Assert.NotEqual(a.ManifestHash, b.ManifestHash);
        Assert.NotEqual(a.ManifestHash, c.ManifestHash);
    }

    [Fact]
    public void Plan_Persists_Single_Character_Across_All_Shots_Zero_Drift()
    {
        var s = Build();
        var m = s.Plan(Req(1, hybrid: false));
        Assert.All(m.Shots, x => Assert.Equal("scholar:modern", x.CharacterId));
        Assert.Equal(0.0, m.IdentityDriftMax, 12);
    }

    [Fact]
    public void Plan_Reasons_Carry_Cinematic_Namespace_And_Quality_Gate()
    {
        var s = Build();
        var m = s.Plan(Req(1, hybrid: true));
        Assert.Contains(m.Reasons, r => r.Contains("VL.cog.cine.saga"));
        Assert.Contains(m.Reasons, r => r.Contains("qualityGate"));
        Assert.Contains(m.Reasons, r => r.Contains("intrinsics"));
    }

    [Fact]
    public void Plan_Intrinsics_Match_Width_Height_Center()
    {
        var s = Build();
        var m = s.Plan(Req(7, hybrid: false));
        Assert.Equal(160.0, m.Intrinsics.K[0, 2]);   // cx = w/2
        Assert.Equal(90.0,  m.Intrinsics.K[1, 2]);   // cy = h/2
    }
}
