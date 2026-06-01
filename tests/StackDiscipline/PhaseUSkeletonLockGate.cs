// Bharat Cinema OS · Phase U sub-step 1 (skeleton) · lock gate.
//
// Pins the deterministic CONTRACT of:
//
//   - SharedLibrary.Intelligence.Cast.V1.Registry.CharacterRegistry
//   - SharedLibrary.Intelligence.Cast.V1.Registry.CharacterRegistryEntry
//   - SharedLibrary.Intelligence.Cast.V1.Registry.CharacterRegistrySigner
//     (NES sign+verify pattern with charter RSA triple D=2753 E=17 N=3233).
//
// This gate locks the SKELETON of Phase U. The 150-site call-site refactor
// catalogued in src/MyBrotherMemory/TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md
// is multi-day work and lands incrementally; each call-site refactor lands
// new tests in tests/IntegrationTests/Cast/. The Roslyn forbidden-literal
// analyzer (TASK_PHASE_U Acceptance §7) is also a follow-up.
//
// Test fixtures use BROTHER-SAFE placeholder identity tags
// (char.alpha / char.beta) - no forbidden character literal appears in
// this file. Charter Rule 13 binding.
//
// Falsifying tests (G-PHU0-1..10):
//
//   - Ns + schema tags pinned;
//   - Empty registry assembles + signs + verifies + tampers refuse;
//   - Per-entry assemble computes deterministic IdentityHash;
//   - Per-entry sign+verify roundtrip;
//   - Tamper on every signed field refuses verify;
//   - Two distinct characters produce two distinct IdentityHashes;
//   - SAME character on two different nativity overlays produces
//     IDENTICAL IdentityHash (PCDU claim #11 substrate-level witness);
//   - Registry-level sign+verify roundtrip;
//   - Reason() helper pins Ns prefix.
//
// Env flag = "RUN_PHASE_U_SKELETON_LOCK".
// Reason-trace Ns = "phase-u.skeleton.lock".

namespace StackDiscipline.PhaseU;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Registry;
using Xunit;

public sealed class PhaseUSkeletonLockGate
{
    public const string Ns      = "phase-u.skeleton.lock";
    public const string EnvFlag = "RUN_PHASE_U_SKELETON_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    // ─── G-PHU0-1 : Ns + schema tags pinned ───────────────────────────
    [Fact]
    public void G_PHU0_1_namespace_and_schemas_pinned()
    {
        if (!Active) return;
        CharacterRegistrySigner.Ns.Should().Be("cinema.cast.registry");
        CharacterRegistry.SchemaTag.Should().Be("cinema.cast.registry.v1");
        CharacterRegistryEntry.SchemaTag.Should().Be("cinema.cast.registry.entry.v1");
        CharacterRegistrySigner.RegistryVersion.Should().Be("v1.0.0");
    }

    // ─── G-PHU0-2 : empty registry assembles + signs + verifies ───────
    [Fact]
    public void G_PHU0_2_empty_registry_signs_and_verifies()
    {
        if (!Active) return;
        var empty  = CharacterRegistrySigner.AssembleEmpty();
        var signed = CharacterRegistrySigner.Sign(empty, D, N);
        signed.Entries.Should().BeEmpty();
        signed.RegistryHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        CharacterRegistrySigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ─── G-PHU0-3 : per-entry deterministic IdentityHash ──────────────
    [Fact]
    public void G_PHU0_3_per_entry_assemble_computes_deterministic_identity_hash()
    {
        if (!Active) return;
        var entry = AlphaEntry();
        entry.IdentityHashBlake2b.Should().NotBeNullOrEmpty();
        entry.IdentityHashBlake2b.Length.Should().Be(64); // Blake2b-256 hex length

        // Same inputs -> byte-identical IdentityHash.
        var again = AlphaEntry();
        again.IdentityHashBlake2b.Should().Be(entry.IdentityHashBlake2b);
    }

    // ─── G-PHU0-4 : per-entry sign+verify roundtrip ───────────────────
    [Fact]
    public void G_PHU0_4_per_entry_sign_verify_roundtrip()
    {
        if (!Active) return;
        var signed = CharacterRegistrySigner.SignEntry(AlphaEntry(), D, N);
        signed.EntryHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        CharacterRegistrySigner.VerifyEntry(signed, E, N).Should().BeTrue();
    }

    // ─── G-PHU0-5 : tamper refusal on every signed entry axis ─────────
    [Fact]
    public void G_PHU0_5_tamper_refusal_on_every_entry_axis()
    {
        if (!Active) return;
        var r = CharacterRegistrySigner.SignEntry(AlphaEntry(), D, N);
        CharacterRegistrySigner.VerifyEntry(r with { CharacterId           = "char.evil"          }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { DisplayName           = "Other Display"      }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { IdentityHashBlake2b   = new string('0', 64)  }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { RigHashBlake2b        = "rig.tampered"       }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { MeshHashBlake2b       = "mesh.tampered"      }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { BlendshapeSetHashBlake2b = "blend.tampered" }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { VoiceDnaHashBlake2b   = "voice.tampered"     }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { Schema                = "cinema.cast.registry.entry.v2" }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { SignatureHex          = string.Empty         }, E, N).Should().BeFalse();
        CharacterRegistrySigner.VerifyEntry(r with { EntryHashBlake2b      = string.Empty         }, E, N).Should().BeFalse();
    }

    // ─── G-PHU0-6 : list/dict tamper refusal ──────────────────────────
    [Fact]
    public void G_PHU0_6_tamper_refusal_on_list_and_dict_mutations()
    {
        if (!Active) return;
        var r = CharacterRegistrySigner.SignEntry(AlphaEntry(), D, N);

        var verbsExtended = (IReadOnlyList<string>)r.PermittedActingVerbs.Append("verb.extra").ToArray();
        CharacterRegistrySigner.VerifyEntry(r with { PermittedActingVerbs = verbsExtended }, E, N).Should().BeFalse();

        var overlaysExtended = new Dictionary<string, string>(r.CulturalOverlayHashByNativityLane)
        {
            ["n.universal.test.extra"] = "overlay.extra",
        };
        CharacterRegistrySigner.VerifyEntry(r with { CulturalOverlayHashByNativityLane = overlaysExtended }, E, N).Should().BeFalse();

        var promptsTruncated = (IReadOnlyList<string>)r.PromptTemplateIds.Take(0).ToArray();
        CharacterRegistrySigner.VerifyEntry(r with { PromptTemplateIds = promptsTruncated }, E, N).Should().BeFalse();
    }

    // ─── G-PHU0-7 : two distinct chars -> two distinct identity hashes
    [Fact]
    public void G_PHU0_7_distinct_characters_produce_distinct_identity_hashes()
    {
        if (!Active) return;
        var alpha = AlphaEntry();
        var beta  = BetaEntry();
        alpha.IdentityHashBlake2b.Should().NotBe(beta.IdentityHashBlake2b);
    }

    // ─── G-PHU0-8 : nativity overlay does NOT alter IdentityHash ──────
    [Fact]
    public void G_PHU0_8_same_character_across_overlays_shares_identity_hash()
    {
        if (!Active) return;
        // PCDU claim #11 substrate witness: cultural overlay does NOT enter
        // the IdentityHash. Two entries with the same rig/mesh/blendshape/
        // voice but different overlay dictionaries MUST share IdentityHash.
        var laneA = new Dictionary<string, string> { ["n.lane.a"] = "overlay.a" };
        var laneB = new Dictionary<string, string> { ["n.lane.b"] = "overlay.b" };
        var a = CharacterRegistrySigner.AssembleEntry(
            "char.alpha", "Alpha", "rig.alpha", "mesh.alpha", "blend.alpha", "voice.alpha",
            new[] { "verb.enter", "verb.walk" }, laneA, new[] { "prompt.alpha" });
        var b = CharacterRegistrySigner.AssembleEntry(
            "char.alpha", "Alpha", "rig.alpha", "mesh.alpha", "blend.alpha", "voice.alpha",
            new[] { "verb.enter", "verb.walk" }, laneB, new[] { "prompt.alpha" });
        a.IdentityHashBlake2b.Should().Be(b.IdentityHashBlake2b);
    }

    // ─── G-PHU0-9 : registry-level sign+verify with entries ───────────
    [Fact]
    public void G_PHU0_9_registry_sign_verify_with_entries()
    {
        if (!Active) return;
        var entries = new List<CharacterRegistryEntry>
        {
            CharacterRegistrySigner.SignEntry(AlphaEntry(), D, N),
            CharacterRegistrySigner.SignEntry(BetaEntry(),  D, N),
        };
        var reg    = CharacterRegistrySigner.AssembleWithEntries(entries);
        var signed = CharacterRegistrySigner.Sign(reg, D, N);
        signed.Entries.Should().HaveCount(2);
        CharacterRegistrySigner.Verify(signed, E, N).Should().BeTrue();
        // Tampering an entry inside the registry breaks the registry-level
        // signature too (canonical JSON includes the entry list).
        var tampered = signed with
        {
            Entries = new[] { signed.Entries[0] with { DisplayName = "Tampered" }, signed.Entries[1] },
        };
        CharacterRegistrySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    // ─── G-PHU0-10 : Reason() pins Ns prefix ──────────────────────────
    [Fact]
    public void G_PHU0_10_reason_helper_pins_namespace()
    {
        if (!Active) return;
        CharacterRegistrySigner.Reason("any-detail").Should().Be("cinema.cast.registry|any-detail");
    }

    // ─── brother-safe placeholder fixtures (Charter Rule 13) ──────────
    private static CharacterRegistryEntry AlphaEntry()
        => CharacterRegistrySigner.AssembleEntry(
            characterId:                       "char.alpha",
            displayName:                       "Alpha Placeholder",
            rigHashBlake2b:                    "rig.alpha",
            meshHashBlake2b:                   "mesh.alpha",
            blendshapeSetHashBlake2b:          "blend.alpha",
            voiceDnaHashBlake2b:               "voice.alpha",
            permittedActingVerbs:              new[] { "verb.enter", "verb.walk", "verb.gaze" },
            culturalOverlayHashByNativityLane: new Dictionary<string, string>
            {
                ["n.universal.test"] = "overlay.alpha.universal",
            },
            promptTemplateIds:                 new[] { "prompt.alpha.v1" });

    private static CharacterRegistryEntry BetaEntry()
        => CharacterRegistrySigner.AssembleEntry(
            characterId:                       "char.beta",
            displayName:                       "Beta Placeholder",
            rigHashBlake2b:                    "rig.beta",
            meshHashBlake2b:                   "mesh.beta",
            blendshapeSetHashBlake2b:          "blend.beta",
            voiceDnaHashBlake2b:               "voice.beta",
            permittedActingVerbs:              new[] { "verb.enter", "verb.gesture" },
            culturalOverlayHashByNativityLane: new Dictionary<string, string>
            {
                ["n.universal.test"] = "overlay.beta.universal",
            },
            promptTemplateIds:                 new[] { "prompt.beta.v1" });
}
