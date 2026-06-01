// Bharat Cinema OS · N10 sub-step N10.9 · AntarangaLockGate.
//
// 12 facts G-N10-1..G-N10-12. Charter RSA D=2753, E=17, N=3233.
// Env RUN_N10_LOCK=1. Family audit cinema.antaranga|world-violation.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Antaranga.V1.World;
using Xunit;

namespace StackDiscipline.N10;

public sealed class AntarangaLockGate
{
    private const string EnvFlag = "RUN_N10_LOCK";
    private const string Ns      = "n10.antaranga.world.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ---- helpers ---------------------------------------------------------

    private static WorldSoulManifest SignedVrindavanLikeManifest()
    {
        var affinities = new List<SoulAffinity>
        {
            new("char-krishna", 9900),
            new("char-radha",   9900),
            new("char-yashoda", 9800),
            new("char-ravana",  0),
        };
        var m = WorldSoulManifestSigner.Assemble(
            lokaId:                   LokaCatalogue.Vrindavan,
            rasaDominantCsv:          "sringara:6000;bhakti:3000;hasya:1000",
            rasaForbiddenCsv:         "bibhatsa;bhayanaka",
            affinities:               affinities,
            maxConcurrentSouls:       60,
            supportsAntarangaDescent: false);
        return WorldSoulManifestSigner.Sign(m, D, E, N);
    }

    private static ResonanceState SignedArjunaResonance()
    {
        var r = ResonanceStateSigner.Assemble(
            soulId:             "char-arjuna",
            rasaHistoryCsv:     "bhayanaka:4000;karuna:5000;shanta:1000",
            unresolvedVerbsCsv: "karana-raudra-v0,karana-shanta-v0",
            relationshipsCsv:   "char-bhishma:8500,char-drona:9000,char-krishna:9700");
        return ResonanceStateSigner.Sign(r, D, E, N);
    }

    private static AntarangaScene DeriveAndSign(ResonanceState res, string lane = "lane-classical", long seed = 4242L)
    {
        var s = AntarangaGenerator.Derive(res, lane, seed);
        return AntarangaSceneSigner.Sign(s, D, E, N);
    }

    // ---- G-N10-1 (ungated) pins -----------------------------------------

    [Fact]
    public void G_N10_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N10_LOCK");
        Ns.Should().Be("n10.antaranga.world.lock");
        WorldSoulManifest.SchemaTag.Should().Be("cinema.antaranga.loka.v1");
        ResonanceState.SchemaTag.Should().Be("cinema.antaranga.resonance.v1");
        RefusalRecord.SchemaTag.Should().Be("cinema.antaranga.refusal.v1");
        AntarangaScene.SchemaTag.Should().Be("cinema.antaranga.scene.v1");
        WorldSoulManifestSigner.Ns.Should().Be("cinema.antaranga.loka");
        ResonanceStateSigner.Ns.Should().Be("cinema.antaranga.resonance");
        RefusalRecordSigner.Ns.Should().Be("cinema.antaranga.refusal");
        AntarangaSceneSigner.Ns.Should().Be("cinema.antaranga.scene");
        WorldKernel.Ns.Should().Be("cinema.antaranga.world");
        AntarangaGenerator.Ns.Should().Be("cinema.antaranga");
        AntarangaGate.Ns.Should().Be("cinema.antaranga.gate");
        AntarangaGate.FamilyNs.Should().Be("cinema.antaranga");
        AntarangaGate.AuditDetail.Should().Be("world-violation");
        AntarangaGenerator.StepCount.Should().Be(60);
        LokaCatalogue.Lokas.Count.Should().Be(12);
        LokaCatalogue.Lokas[0].Should().Be("loka-ayodhya");
    }

    // ---- G-N10-2 manifest roundtrip -------------------------------------

    [Fact]
    public void G_N10_2_world_soul_manifest_roundtrip()
    {
        if (!Active) return;
        var m = SignedVrindavanLikeManifest();
        WorldSoulManifestSigner.Verify(m, E, N).Should().BeTrue();
        m.ManifestHashBlake2b.Length.Should().Be(64);
        m.SoulAffinityCsv.Split(';').Should().HaveCount(4);
    }

    // ---- G-N10-3 resonance roundtrip ------------------------------------

    [Fact]
    public void G_N10_3_resonance_state_roundtrip()
    {
        if (!Active) return;
        var r = SignedArjunaResonance();
        ResonanceStateSigner.Verify(r, E, N).Should().BeTrue();
        r.StateHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N10-4 refusal record roundtrip -------------------------------

    [Fact]
    public void G_N10_4_refusal_record_roundtrip()
    {
        if (!Active) return;
        var raw = RefusalRecordSigner.Assemble(
            lokaId:          LokaCatalogue.Vrindavan,
            soulId:          "char-ravana",
            affinityBp:      0,
            requestedAction: "render-entry",
            refusalReason:   "soul-affinity-zero");
        var signed = RefusalRecordSigner.Sign(raw, D, E, N);
        RefusalRecordSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N10-5 antaranga scene hand-built roundtrip -------------------

    [Fact]
    public void G_N10_5_antaranga_scene_roundtrip()
    {
        if (!Active) return;
        var motifs = new string[60];
        for (var i = 0; i < motifs.Length; i++) motifs[i] = "AABBCCDD";
        var lighting = string.Join(";", motifs);
        var raw = AntarangaSceneSigner.Assemble(
            parentSoulRef:                "char-arjuna",
            resonanceHashBlake2b:         new string('A', 64),
            nativityLane:                 "lane-classical",
            seed:                         1L,
            stepCount:                    60,
            entityCount:                  3,
            lightingMotifCsv:             lighting,
            geometryGeneratorHashBlake2b: new string('B', 64));
        var signed = AntarangaSceneSigner.Sign(raw, D, E, N);
        AntarangaSceneSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N10-6 PermitEntry ADMITS Krishna into Vrindavan ---------------

    [Fact]
    public void G_N10_6_permit_entry_admits_high_affinity()
    {
        if (!Active) return;
        var m = SignedVrindavanLikeManifest();
        var (allowed, refusal) = WorldKernel.PermitEntry(m, "char-krishna", "render-entry");
        allowed.Should().BeTrue();
        refusal.Should().BeNull();
    }

    // ---- G-N10-7 PermitEntry REFUSES Ravana from Vrindavan ---------------

    [Fact]
    public void G_N10_7_permit_entry_refuses_zero_affinity()
    {
        if (!Active) return;
        var m = SignedVrindavanLikeManifest();
        var (allowed, refusal) = WorldKernel.PermitEntry(m, "char-ravana", "render-entry");
        allowed.Should().BeFalse();
        refusal.Should().NotBeNull();
        refusal!.RefusalReason.Should().Be("soul-affinity-zero");
        var signed = RefusalRecordSigner.Sign(refusal, D, E, N);
        RefusalRecordSigner.Verify(signed, E, N).Should().BeTrue();
        AntarangaGate.ValidateRefusal(m, signed, E, N); // does not throw
    }

    // ---- G-N10-8 PermitEntry REFUSES soul absent from affinity table ----

    [Fact]
    public void G_N10_8_permit_entry_refuses_soul_not_in_table()
    {
        if (!Active) return;
        var m = SignedVrindavanLikeManifest();
        var (allowed, refusal) = WorldKernel.PermitEntry(m, "char-unknown", "render-entry");
        allowed.Should().BeFalse();
        refusal.Should().NotBeNull();
        refusal!.RefusalReason.Should().Be("soul-not-in-affinity-table");
        var signed = RefusalRecordSigner.Sign(refusal, D, E, N);
        AntarangaGate.ValidateRefusal(m, signed, E, N);
    }

    // ---- G-N10-9 Determinism ---------------------------------------------

    [Fact]
    public void G_N10_9_generator_determinism()
    {
        if (!Active) return;
        var r  = SignedArjunaResonance();
        var s1 = DeriveAndSign(r);
        var s2 = DeriveAndSign(r);
        s1.GeometryGeneratorHashBlake2b.Should().Be(s2.GeometryGeneratorHashBlake2b);
        s1.LightingMotifCsv             .Should().Be(s2.LightingMotifCsv);
        s1.BundleHashBlake2b            .Should().Be(s2.BundleHashBlake2b);
        s1.SignatureHex                 .Should().Be(s2.SignatureHex);
    }

    // ---- G-N10-10 Counterfactual seed -----------------------------------

    [Fact]
    public void G_N10_10_counterfactual_seed_diverges()
    {
        if (!Active) return;
        var r  = SignedArjunaResonance();
        var s1 = DeriveAndSign(r, seed: 100L);
        var s2 = DeriveAndSign(r, seed: 200L);
        s1.GeometryGeneratorHashBlake2b.Should().NotBe(s2.GeometryGeneratorHashBlake2b);
    }

    // ---- G-N10-11 Gate refuses non-reproducing geometry hash ------------

    [Fact]
    public void G_N10_11_gate_refuses_non_reproducing_hash()
    {
        if (!Active) return;
        var r = SignedArjunaResonance();
        var s = DeriveAndSign(r);
        var mutated = s with
        {
            GeometryGeneratorHashBlake2b = new string('A', 64),
            BundleHashBlake2b            = "",
            SignatureHex                 = "",
        };
        var resigned = AntarangaSceneSigner.Sign(mutated, D, E, N);
        AntarangaSceneSigner.Verify(resigned, E, N).Should().BeTrue();
        Action act = () => AntarangaGate.Validate(r, resigned, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.antaranga|world-violation");
    }

    // ---- G-N10-12 (ungated) Charter Rule 13 -----------------------------

    [Fact]
    public void G_N10_12_charter_rule_13_no_forbidden_substrings()
    {
        var types = new[]
        {
            typeof(WorldSoulManifest),
            typeof(ResonanceState),
            typeof(RefusalRecord),
            typeof(AntarangaScene),
        };
        foreach (var t in types)
        foreach (var prop in t.GetProperties())
        {
            var name = prop.Name.ToLowerInvariant();
            name.Should().NotContain("pixel", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("video", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("frame", $"on {t.Name}.{prop.Name}");
        }
    }
}
