// Bharat Cinema OS · Tier 4.5 · CharacterKit Assembly lock gate.
//
// Env: RUN_CHARACTER_KIT_LOCK=1

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.CharacterKit.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.CharacterKitLockGate;

public sealed class CharacterKitAssemblyLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_CHARACTER_KIT_LOCK") == "1";

    private static string Hex64(string seed) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(seed))); // 32 bytes = 64 hex

    private static readonly string RigK     = Hex64("rig|krishna");
    private static readonly string MeshK    = Hex64("mesh|krishna");
    private static readonly string BlendK   = Hex64("blend|krishna");
    private static readonly string VoiceK   = Hex64("voice|krishna");

    private static readonly string[] VerbsK = { "speak", "raise-arm", "drive-chariot", "bless" };

    private static IReadOnlyDictionary<LanguageNativityLane, string> Overlays(params LanguageNativityLane[] lanes)
    {
        var d = new Dictionary<LanguageNativityLane, string>();
        foreach (var l in lanes) d[l] = Hex64($"overlay|{(int)l}|krishna");
        return d;
    }

    // ---- ungated pins ----

    [Fact] public void Schema_And_HashLength_Pinned()
    {
        CharacterKit.SchemaTag       .Should().Be("cinema.character.kit.v1");
        CharacterKit.HashHexBytes    .Should().Be(64);
        CharacterKit.MinPermittedVerbs.Should().Be(1);
    }

    [Fact] public void Namespaces_Pinned()
    {
        CharacterKitAssembler.Ns.Should().Be("cinema.character.kit.assembler");
        CharacterKitSigner   .Ns.Should().Be("cinema.character.kit.signer");
    }

    [Fact] public void Type_IsSealed_Record_PrimaryCtor()
    {
        var t = typeof(CharacterKit);
        t.IsSealed.Should().BeTrue();
        // record => generated EqualityContract
        t.GetProperty("EqualityContract", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
         .Should().NotBeNull();
    }

    // ---- env-gated facts ----

    [Fact] public void Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var k = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK,
            VerbsK,
            Overlays(LanguageNativityLane.Lane01, LanguageNativityLane.Lane07, LanguageNativityLane.Lane12),
            D, E, N);
        CharacterKitSigner.Verify(k, E, N).Should().BeTrue();
    }

    [Fact] public void IdentityHash_Invariant_Across_Five_Nativity_Lanes() // PCDU Claim #11
    {
        if (!Active) return;
        var k1 = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        var k2 = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01, LanguageNativityLane.Lane02), D, E, N);
        var k3 = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane07), D, E, N);
        var k4 = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane12, LanguageNativityLane.Lane15), D, E, N);
        var k5 = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane17), D, E, N);

        k2.IdentityHashBlake2bHex.Should().Be(k1.IdentityHashBlake2bHex);
        k3.IdentityHashBlake2bHex.Should().Be(k1.IdentityHashBlake2bHex);
        k4.IdentityHashBlake2bHex.Should().Be(k1.IdentityHashBlake2bHex);
        k5.IdentityHashBlake2bHex.Should().Be(k1.IdentityHashBlake2bHex);
    }

    [Fact] public void OverlayChange_Leaves_IdentityHash_But_Changes_KitHash()
    {
        if (!Active) return;
        var a = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        var b = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane07), D, E, N);
        a.IdentityHashBlake2bHex.Should().Be(b.IdentityHashBlake2bHex);
        a.KitHashBlake2bHex.Should().NotBe(b.KitHashBlake2bHex);
    }

    [Fact] public void RigTamper_Breaks_IdentityHash()
    {
        if (!Active) return;
        var diffRig = Hex64("rig|tampered");
        var a = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        var b = CharacterKitSigner.Mint("krishna", diffRig, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        a.IdentityHashBlake2bHex.Should().NotBe(b.IdentityHashBlake2bHex);
    }

    [Fact] public void Verb_Reorder_Invariant_For_Identity()
    {
        if (!Active) return;
        var a = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK,
            new[] { "speak", "bless", "drive-chariot", "raise-arm" },
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        var b = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK,
            new[] { "raise-arm", "drive-chariot", "speak", "bless" },
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        a.IdentityHashBlake2bHex.Should().Be(b.IdentityHashBlake2bHex);
    }

    [Fact] public void TamperIdentityHash_Breaks_Verify()
    {
        if (!Active) return;
        var k = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        var forged = k with { IdentityHashBlake2bHex = new string('0', 64) };
        CharacterKitSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void TamperKitHash_Breaks_Verify()
    {
        if (!Active) return;
        var k = CharacterKitSigner.Mint("krishna", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        var forged = k with { KitHashBlake2bHex = new string('A', 64) };
        CharacterKitSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void BadHexLength_Rejected_AtMint()
    {
        if (!Active) return;
        Action act = () => CharacterKitSigner.Mint("k", "ABCD", MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*hash-hex-len*");
    }

    [Fact] public void BlankCharacterId_Rejected_AtMint()
    {
        if (!Active) return;
        Action act = () => CharacterKitSigner.Mint("  ", RigK, MeshK, BlendK, VoiceK, VerbsK,
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*character-id-blank*");
    }

    [Fact] public void NoVerbs_Rejected_AtMint()
    {
        if (!Active) return;
        Action act = () => CharacterKitSigner.Mint("k", RigK, MeshK, BlendK, VoiceK,
            Array.Empty<string>(),
            Overlays(LanguageNativityLane.Lane01), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*permitted-verbs-too-few*");
    }

    [Fact] public void OverlayBadLane_Rejected_AtMint()
    {
        if (!Active) return;
        var bad = new Dictionary<LanguageNativityLane, string>
        {
            [(LanguageNativityLane)99] = Hex64("ov"),
        };
        Action act = () => CharacterKitSigner.Mint("k", RigK, MeshK, BlendK, VoiceK, VerbsK, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*overlay-lane-undef*");
    }

    [Fact] public void Identity_Determinism_Across_Two_Assembles()
    {
        if (!Active) return;
        var id1 = CharacterKitAssembler.ComputeIdentityHash(RigK, MeshK, BlendK, VoiceK, VerbsK);
        var id2 = CharacterKitAssembler.ComputeIdentityHash(RigK, MeshK, BlendK, VoiceK,
            new[] { VerbsK[3], VerbsK[2], VerbsK[1], VerbsK[0] });
        id1.Should().Be(id2);
    }

    [Fact] public void Identity_Hash_Is_64HexChars()
    {
        if (!Active) return;
        var id = CharacterKitAssembler.ComputeIdentityHash(RigK, MeshK, BlendK, VoiceK, VerbsK);
        id.Length.Should().Be(64);
        foreach (var c in id)
        {
            bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F');
            ok.Should().BeTrue();
        }
    }
}
