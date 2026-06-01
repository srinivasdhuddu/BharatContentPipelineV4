// Bharat Cinema OS · Tier 5.2 · BRF Phase 26 lock gate.
//
// Env: RUN_BRF_PHASE26_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using Xunit;

namespace StackDiscipline.BrfPhase26LockGate;

public sealed class BrfPhase26TerrainArchetypeLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_BRF_PHASE26_LOCK") == "1";

    private static IReadOnlyDictionary<ReactionHandleSlot, string> AllSlots(string prefix = "v")
    {
        var d = new Dictionary<ReactionHandleSlot, string>();
        foreach (var s in Enum.GetValues<ReactionHandleSlot>())
            d[s] = $"{prefix}-{(int)s}";
        return d;
    }

    private static TerrainArchetype Mint(TerrainArchetypeId a)
        => TerrainArchetypeSigner.Mint(a, $"geo-{(int)a}", $"scatter-{(int)a}", AllSlots(), D, E, N);

    private static IReadOnlyList<TerrainArchetype> AllTwentyFour()
        => Enum.GetValues<TerrainArchetypeId>().OrderBy(a => (int)a).Select(Mint).ToList();

    // ---- ungated pins ----

    [Fact] public void Schema_Tags_Pinned()
    {
        TerrainArchetype       .SchemaTag.Should().Be("cinema.world.brf.archetype.v1");
        SurfaceSkin            .SchemaTag.Should().Be("cinema.world.brf.skin.v1");
        TerrainArchetypeLibrary.SchemaTag.Should().Be("cinema.world.brf.archetype.library.v1");
        TerrainArchetype       .HardCeiling.Should().Be(24);
        TerrainArchetype       .ReactionSlotCount.Should().Be(8);
        TerrainArchetypeLibrary.ArchetypeRequired.Should().Be(24);
    }

    [Fact] public void Namespaces_Pinned()
    {
        TerrainArchetypeSigner       .Ns.Should().Be("cinema.world.brf.archetype");
        SurfaceSkinSigner            .Ns.Should().Be("cinema.world.brf.skin");
        TerrainArchetypeLibrarySigner.Ns.Should().Be("cinema.world.brf.archetype.library");
    }

    [Fact] public void TwentyFour_Archetypes_Contiguous_1_to_24()
    {
        var ords = Enum.GetValues<TerrainArchetypeId>().Select(v => (int)v).OrderBy(x => x).ToList();
        ords.Should().Equal(Enumerable.Range(1, 24));
        ords.Count.Should().Be(TerrainArchetype.HardCeiling);
    }

    [Fact] public void Eight_ReactionSlots_Contiguous()
    {
        Enum.GetValues<ReactionHandleSlot>().Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3, 4, 5, 6, 7, 8);
    }

    // ---- env-gated ----

    [Fact] public void Archetype_RoundTrip_Mint_Verify()
    {
        if (!Active) return;
        var a = Mint(TerrainArchetypeId.Grove);
        TerrainArchetypeSigner.Verify(a, E, N).Should().BeTrue();
        a.Ordinal.Should().Be((int)TerrainArchetypeId.Grove);
    }

    [Fact] public void All_TwentyFour_Mint_And_Verify()
    {
        if (!Active) return;
        var all = AllTwentyFour();
        all.Count.Should().Be(24);
        for (int i = 0; i < 24; i++)
        {
            all[i].Ordinal.Should().Be(i + 1);
            TerrainArchetypeSigner.Verify(all[i], E, N).Should().BeTrue();
        }
    }

    [Fact] public void Reaction_MissingSlot_Rejected()
    {
        if (!Active) return;
        var partial = AllSlots().Where(p => p.Key != ReactionHandleSlot.ReverbTailMs)
                                 .ToDictionary(p => p.Key, p => p.Value);
        Action act = () => TerrainArchetypeSigner.Mint(TerrainArchetypeId.Cave, "g", "s", partial, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*reactions-count*");
    }

    [Fact] public void Reaction_BlankValue_Rejected()
    {
        if (!Active) return;
        var bad = AllSlots().ToDictionary(p => p.Key, p => p.Value);
        bad[ReactionHandleSlot.LightTemperature] = "";
        Action act = () => TerrainArchetypeSigner.Mint(TerrainArchetypeId.Cave, "g", "s", bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*reactions-blank*");
    }

    [Fact] public void Geometry_Blank_Rejected()
    {
        if (!Active) return;
        Action act = () => TerrainArchetypeSigner.Mint(TerrainArchetypeId.Cave, "", "s", AllSlots(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*geometry-blank*");
    }

    [Fact] public void Tamper_Geometry_BreaksVerify()
    {
        if (!Active) return;
        var a = Mint(TerrainArchetypeId.Ocean);
        var bad = a with { GeometrySkeletonRef = "tampered" };
        TerrainArchetypeSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Skin_RoundTrip()
    {
        if (!Active) return;
        var s = SurfaceSkinSigner.Mint("skin-monsoon", TerrainArchetypeId.Forest,
            "0a1f00|1a3010|2a5020", "lut/monsoon.lut", "ambient/monsoon.wav", D, E, N);
        SurfaceSkinSigner.Verify(s, E, N).Should().BeTrue();
    }

    [Fact] public void Library_RoundTrip_TwentyFour_Plus_Skins()
    {
        if (!Active) return;
        var skins = new List<SurfaceSkin>
        {
            SurfaceSkinSigner.Mint("skin-dawn", TerrainArchetypeId.Grove, "ffe|fcc|cc8", "lut/dawn", "amb/dawn", D, E, N),
            SurfaceSkinSigner.Mint("skin-dusk", TerrainArchetypeId.Grove, "411|612|832", "lut/dusk", "amb/dusk", D, E, N),
        };
        var lib = TerrainArchetypeLibrarySigner.Mint(AllTwentyFour(), skins, D, E, N);
        TerrainArchetypeLibrarySigner.Verify(lib, E, N).Should().BeTrue();
    }

    [Fact] public void Library_Refuses_TwentyThree()
    {
        if (!Active) return;
        var twentyThree = AllTwentyFour().Take(23).ToList();
        Action act = () => TerrainArchetypeLibrarySigner.Mint(twentyThree, new List<SurfaceSkin>(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*archetype-count*");
    }

    [Fact] public void Library_Refuses_DuplicateArchetype()
    {
        if (!Active) return;
        var list = AllTwentyFour().ToList();
        // Replace index 5 with a duplicate of index 0 (same archetype),
        // forcing a duplicate even after fixing ordinals.
        var dup = TerrainArchetypeSigner.Mint(list[0].Archetype, "g", "s", AllSlots(), D, E, N);
        list[5] = dup with { Ordinal = 6 };
        Action act = () => TerrainArchetypeLibrarySigner.Mint(list, new List<SurfaceSkin>(), D, E, N);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact] public void Library_Tamper_BreaksVerify()
    {
        if (!Active) return;
        var lib = TerrainArchetypeLibrarySigner.Mint(AllTwentyFour(), new List<SurfaceSkin>(), D, E, N);
        var tampered = lib.Archetypes.ToList();
        tampered[0] = tampered[0] with { GeometrySkeletonRef = "evil" };
        var bad = lib with { Archetypes = tampered };
        TerrainArchetypeLibrarySigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Phase25_AnchorTerrain_Resolves_To_Phase26_Archetype()
    {
        if (!Active) return;
        // Phase-25 anchor uses loose ref "underworld-cave" → must
        // resolve to Cave via name-substring matcher (Law 15 additive
        // wiring; Phase-25 signatures untouched).
        var rasa = Enum.GetValues<SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId>()
            .ToDictionary(k => k, _ => 0.0);
        rasa[SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId.Bhaya] = 0.6;
        rasa[SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId.Rudra] = 0.4;
        var anchor = LokaAnchorSigner.Mint(LokaAnchorId.Patala, rasa, -0.7, +0.5,
            "underworld-cave", SharedLibrary.Intelligence.Taxonomy.V1.LanguageNativityLane.Lane08, D, E, N);

        TerrainArchetypeLibrarySigner.TryResolveAnchorTerrain(anchor, out var resolved).Should().BeTrue();
        resolved.Should().Be(TerrainArchetypeId.Cave);
    }

    [Fact] public void Phase25_AnchorTerrain_Unknown_Returns_False()
    {
        if (!Active) return;
        var rasa = Enum.GetValues<SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId>()
            .ToDictionary(k => k, _ => 0.0);
        rasa[SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId.Shanta] = 1.0;
        var anchor = LokaAnchorSigner.Mint(LokaAnchorId.Vaikuntha, rasa, 0.9, -0.6,
            "ineffable-foo", SharedLibrary.Intelligence.Taxonomy.V1.LanguageNativityLane.Lane06, D, E, N);
        TerrainArchetypeLibrarySigner.TryResolveAnchorTerrain(anchor, out _).Should().BeFalse();
    }
}
