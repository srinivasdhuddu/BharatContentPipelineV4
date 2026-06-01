// Bharat Cinema OS · Tier 5.1 · BRF Phase 25 lock gate.
//
// Env: RUN_BRF_PHASE25_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.BrfPhase25LockGate;

public sealed class BrfPhase25LokaQuarantineLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_BRF_PHASE25_LOCK") == "1";

    // Canonical 12-loka mapping derived from §7.1 (file 13). Two-rasa
    // dominance pairs split equally; "bhakti" (not in the 9 classical
    // EmotionFieldIds) substitutes to Shanta (closest devotional rasa).
    // Two anchors otherwise tied (Himalaya/Kailasa, Lanka/Patala) are
    // tilted 0.5/0.5 → 0.6/0.4 to keep them distinguishable.
    private static IReadOnlyDictionary<EmotionFieldId, double> Vec(params (EmotionFieldId k, double v)[] kvs)
    {
        var d = new Dictionary<EmotionFieldId, double>();
        foreach (var ef in Enum.GetValues<EmotionFieldId>()) d[ef] = 0.0;
        foreach (var (k, v) in kvs) d[k] = v;
        return d;
    }

    private static LokaAnchor Anchor(LokaAnchorId loka, IReadOnlyDictionary<EmotionFieldId, double> rasa,
        double fbias = 0.0, double pbias = 0.0, string terrain = "default-archetype",
        LanguageNativityLane lane = LanguageNativityLane.Lane01)
        => LokaAnchorSigner.Mint(loka, rasa, fbias, pbias, terrain, lane, D, E, N);

    private static IReadOnlyList<LokaAnchor> BuildAllTwelve() => new List<LokaAnchor>
    {
        Anchor(LokaAnchorId.Vrindavan,   Vec((EmotionFieldId.Shringara, 0.5), (EmotionFieldId.Shanta,    0.5)), +0.4, -0.2, "pastoral-grove",     LanguageNativityLane.Lane03),
        Anchor(LokaAnchorId.Ayodhya,     Vec((EmotionFieldId.Vira,      0.5), (EmotionFieldId.Shanta,    0.5)), +0.2, +0.1, "court-fortress",     LanguageNativityLane.Lane02),
        Anchor(LokaAnchorId.Kurukshetra, Vec((EmotionFieldId.Rudra,     0.5), (EmotionFieldId.Vira,      0.5)), -0.3, +0.7, "battlefield-plain",  LanguageNativityLane.Lane02),
        Anchor(LokaAnchorId.Mathura,     Vec((EmotionFieldId.Hasya,     0.5), (EmotionFieldId.Rudra,     0.5)),  0.0, +0.3, "urban-marketplace",  LanguageNativityLane.Lane03),
        Anchor(LokaAnchorId.Himalaya,    Vec((EmotionFieldId.Shanta,    0.5), (EmotionFieldId.Adbhuta,   0.5)), +0.6, -0.4, "peak-range",         LanguageNativityLane.Lane05),
        Anchor(LokaAnchorId.Kailasa,     Vec((EmotionFieldId.Shanta,    0.6), (EmotionFieldId.Adbhuta,   0.4)), +0.8, -0.5, "cosmic-throne-peak", LanguageNativityLane.Lane05),
        Anchor(LokaAnchorId.Vaikuntha,   Vec((EmotionFieldId.Shanta,    1.0)),                                  +0.9, -0.6, "paradise-vault",     LanguageNativityLane.Lane06),
        Anchor(LokaAnchorId.Lanka,       Vec((EmotionFieldId.Rudra,     0.5), (EmotionFieldId.Bhaya,     0.5)), -0.5, +0.6, "fortress-grandeur",  LanguageNativityLane.Lane07),
        Anchor(LokaAnchorId.Patala,      Vec((EmotionFieldId.Bhaya,     0.6), (EmotionFieldId.Rudra,     0.4)), -0.7, +0.5, "underworld-cave",    LanguageNativityLane.Lane08),
        Anchor(LokaAnchorId.Vana,        Vec((EmotionFieldId.Karuna,    0.5), (EmotionFieldId.Adbhuta,   0.5)),  0.0, -0.1, "forest-wild",        LanguageNativityLane.Lane09),
        Anchor(LokaAnchorId.Grama,       Vec((EmotionFieldId.Hasya,     0.5), (EmotionFieldId.Shanta,    0.5)), +0.1,  0.0, "village-hearth",     LanguageNativityLane.Lane10),
        Anchor(LokaAnchorId.Utsava,      Vec((EmotionFieldId.Hasya,     0.5), (EmotionFieldId.Shringara, 0.5)), +0.3, +0.2, "festival-square",    LanguageNativityLane.Lane11),
    };

    // ---- ungated structural pins ----

    [Fact] public void Schema_Tags_Pinned()
    {
        LokaAnchor   .SchemaTag.Should().Be("cinema.world.brf.anchor.v1");
        LokaManifest .SchemaTag.Should().Be("cinema.world.brf.loka.manifest.v1");
        LokaAnchor   .RasaChannelCount.Should().Be(9);
        LokaAnchor   .L1Target.Should().Be(1.0);
        LokaManifest .AnchorCardinality.Should().Be(12);
    }

    [Fact] public void Namespaces_Pinned()
    {
        LokaAnchorSigner  .Ns.Should().Be("cinema.world.brf.anchor");
        LokaManifestSigner.Ns.Should().Be("cinema.world.brf.loka.manifest");
    }

    [Fact] public void TwelveLokas_Contiguous_Ordinals_1_to_12()
    {
        Enum.GetValues<LokaAnchorId>().Select(v => (int)v).OrderBy(x => x)
            .Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12);
    }

    // ---- env-gated facts ----

    [Fact] public void Mint_And_Verify_SingleAnchor_RoundTrip()
    {
        if (!Active) return;
        var a = Anchor(LokaAnchorId.Vrindavan,
            Vec((EmotionFieldId.Shringara, 0.5), (EmotionFieldId.Shanta, 0.5)));
        LokaAnchorSigner.Verify(a, E, N).Should().BeTrue();
        a.Ordinal.Should().Be(1);
    }

    [Fact] public void Rasa_L1_Off_Rejected()
    {
        if (!Active) return;
        Action act = () => Anchor(LokaAnchorId.Vrindavan,
            Vec((EmotionFieldId.Shringara, 0.4), (EmotionFieldId.Shanta, 0.5))); // 0.9
        act.Should().Throw<InvalidOperationException>().WithMessage("*rasa-l1*");
    }

    [Fact] public void Rasa_MissingChannel_Rejected()
    {
        if (!Active) return;
        var bad = new Dictionary<EmotionFieldId, double>
        {
            [EmotionFieldId.Shringara] = 1.0,
            // 8 others missing
        };
        Action act = () => Anchor(LokaAnchorId.Vrindavan, bad);
        act.Should().Throw<InvalidOperationException>().WithMessage("*rasa-count*");
    }

    [Fact] public void Rasa_Channel_Negative_Rejected()
    {
        if (!Active) return;
        Action act = () => Anchor(LokaAnchorId.Vrindavan,
            Vec((EmotionFieldId.Shringara, 1.2), (EmotionFieldId.Shanta, -0.2)));
        act.Should().Throw<InvalidOperationException>().WithMessage("*rasa-oor*");
    }

    [Fact] public void Bias_OutOfRange_Rejected()
    {
        if (!Active) return;
        Action act = () => Anchor(LokaAnchorId.Vrindavan,
            Vec((EmotionFieldId.Shringara, 0.5), (EmotionFieldId.Shanta, 0.5)),
            fbias: 1.5);
        act.Should().Throw<InvalidOperationException>().WithMessage("*fieldBias-oor*");
    }

    [Fact] public void Terrain_Blank_Rejected()
    {
        if (!Active) return;
        Action act = () => Anchor(LokaAnchorId.Vrindavan,
            Vec((EmotionFieldId.Shringara, 0.5), (EmotionFieldId.Shanta, 0.5)),
            terrain: "");
        act.Should().Throw<InvalidOperationException>().WithMessage("*terrain-ref-blank*");
    }

    [Fact] public void Tamper_RasaValue_BreaksVerify()
    {
        if (!Active) return;
        var a = Anchor(LokaAnchorId.Vrindavan,
            Vec((EmotionFieldId.Shringara, 0.5), (EmotionFieldId.Shanta, 0.5)));
        var swapped = new Dictionary<EmotionFieldId, double>(a.RasaDominance)
        {
            [EmotionFieldId.Shringara] = 0.6,
            [EmotionFieldId.Shanta]    = 0.4,
        };
        var bad = a with { RasaDominance = swapped };
        LokaAnchorSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_FieldBias_BreaksVerify()
    {
        if (!Active) return;
        var a = Anchor(LokaAnchorId.Kurukshetra,
            Vec((EmotionFieldId.Rudra, 0.5), (EmotionFieldId.Vira, 0.5)),
            fbias: -0.3);
        var bad = a with { FieldBias = +0.3 };
        LokaAnchorSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void All_Twelve_Lokas_Mint_And_Verify()
    {
        if (!Active) return;
        var all = BuildAllTwelve();
        all.Count.Should().Be(12);
        for (int i = 0; i < 12; i++)
        {
            all[i].Ordinal.Should().Be(i + 1);
            LokaAnchorSigner.Verify(all[i], E, N).Should().BeTrue($"anchor {i + 1} ({all[i].Loka}) must verify");
        }
    }

    [Fact] public void Manifest_RoundTrip_TwelveAnchors()
    {
        if (!Active) return;
        var m = LokaManifestSigner.Mint(BuildAllTwelve(), D, E, N);
        LokaManifestSigner.Verify(m, E, N).Should().BeTrue();
        m.Anchors.Count.Should().Be(12);
    }

    [Fact] public void Manifest_Refuses_Duplicate_Loka()
    {
        if (!Active) return;
        var twelve = BuildAllTwelve().ToList();
        twelve[1] = LokaAnchorSigner.Mint(LokaAnchorId.Vrindavan,
            Vec((EmotionFieldId.Shringara, 0.5), (EmotionFieldId.Shanta, 0.5)),
            0.0, 0.0, "pastoral-grove", LanguageNativityLane.Lane03, D, E, N) with { Ordinal = 2 };
        Action act = () => LokaManifestSigner.Mint(twelve, D, E, N);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact] public void Manifest_Refuses_Wrong_Cardinality()
    {
        if (!Active) return;
        var eleven = BuildAllTwelve().Take(11).ToList();
        Action act = () => LokaManifestSigner.Mint(eleven, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*anchor-count*");
    }

    [Fact] public void Manifest_Tamper_AnchorOrder_BreaksVerify()
    {
        if (!Active) return;
        var m = LokaManifestSigner.Mint(BuildAllTwelve(), D, E, N);
        // Swap anchor 0 and anchor 1 in the list — manifest's stored
        // ordinals will no longer match positions.
        var shuffled = m.Anchors.ToList();
        (shuffled[0], shuffled[1]) = (shuffled[1], shuffled[0]);
        var bad = m with { Anchors = shuffled };
        LokaManifestSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Signature_Tamper_BreaksVerify()
    {
        if (!Active) return;
        var a = Anchor(LokaAnchorId.Lanka,
            Vec((EmotionFieldId.Rudra, 0.5), (EmotionFieldId.Bhaya, 0.5)));
        var bad = a with { SignatureHex = "DEADBEEF" };
        LokaAnchorSigner.Verify(bad, E, N).Should().BeFalse();
    }
}
