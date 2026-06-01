// Bharat Cinema OS - PAE - MaterialLibrary §3.2 tests.
//
// Coverage:
//   MaterialLibrary.Resolve:
//     * Returns the locked packet for each of the five ids.
//     * Names match the canonical strings declared in §3.2.
//     * All() returns the five ids in declared order.
//     * Resolve on an out-of-range cast throws rcos.mat|unknown-packet.
//   MaterialLibrary.RecipeHash:
//     * Hash is stable across repeated calls (determinism).
//     * Each packet has a distinct hash from every other packet.
//     * Hash is 64 hex chars (Blake2b-256).
//   MaterialBindingSigner:
//     * Assemble pulls the resolved recipe name + hash from the library.
//     * Sign + Verify round-trip with fixture triple.
//     * Identical inputs -> byte-identical binding hash + signature.
//     * Different packet id -> different binding hash.
//     * Different request hash -> different binding hash.
//     * Tampered RecipeHashBlake2b breaks Verify.
//     * Refusals: empty request hash / empty utc.

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Material-Library")]
public sealed class MaterialLibraryTests
{
    // Charter fixture RSA triple.
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string Utc = "2026-05-04T12:00:00Z";
    private const string RequestHash =
        "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789";

    // ----- MaterialLibrary.Resolve -----

    [Theory]
    [InlineData(MaterialPacketId.TeluguPainterlyN1, "MP-TeluguPainterly-N1")]
    [InlineData(MaterialPacketId.MythicGoldN1, "MP-MythicGold-N1")]
    [InlineData(MaterialPacketId.ChildStorybookN1, "MP-ChildStorybook-N1")]
    [InlineData(MaterialPacketId.DevotionalAuraN1, "MP-DevotionalAura-N1")]
    [InlineData(MaterialPacketId.SliceOfLifeNaturalN1, "MP-SliceOfLifeNatural-N1")]
    public void Resolve_ReturnsLockedPacket(MaterialPacketId id, string expectedName)
    {
        var r = MaterialLibrary.Resolve(id);
        r.Id.Should().Be(id);
        r.Name.Should().Be(expectedName);
        r.Schema.Should().Be(MaterialRecipe.SchemaTag);
    }

    [Fact]
    public void All_ReturnsFivePacketsInDeclaredOrder()
    {
        var ids = MaterialLibrary.All();
        ids.Should().HaveCount(5);
        ids[0].Should().Be(MaterialPacketId.TeluguPainterlyN1);
        ids[1].Should().Be(MaterialPacketId.MythicGoldN1);
        ids[2].Should().Be(MaterialPacketId.ChildStorybookN1);
        ids[3].Should().Be(MaterialPacketId.DevotionalAuraN1);
        ids[4].Should().Be(MaterialPacketId.SliceOfLifeNaturalN1);
    }

    [Fact]
    public void Resolve_UnknownPacketId_Throws()
    {
        Action act = () => MaterialLibrary.Resolve((MaterialPacketId)999);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("rcos.mat|unknown-packet*");
    }

    // ----- MaterialLibrary.RecipeHash -----

    [Fact]
    public void RecipeHash_IsStableAcrossCalls()
    {
        foreach (var id in MaterialLibrary.All())
        {
            var h1 = MaterialLibrary.RecipeHash(id);
            var h2 = MaterialLibrary.RecipeHash(id);
            h2.Should().Be(h1);
        }
    }

    [Fact]
    public void RecipeHash_IsSixtyFourHexChars()
    {
        foreach (var id in MaterialLibrary.All())
        {
            var h = MaterialLibrary.RecipeHash(id);
            h.Should().HaveLength(64);
            h.Should().MatchRegex("^[0-9A-Fa-f]{64}$");
        }
    }

    [Fact]
    public void RecipeHash_DistinctAcrossAllFivePackets()
    {
        var hashes = MaterialLibrary.All()
            .Select(MaterialLibrary.RecipeHash)
            .ToArray();
        hashes.Distinct().Should().HaveCount(5);
    }

    // ----- MaterialBindingSigner.Assemble -----

    [Fact]
    public void Assemble_PullsResolvedRecipeNameAndHash()
    {
        var b = MaterialBindingSigner.Assemble(
            RequestHash, MaterialPacketId.MythicGoldN1, Utc);

        b.PacketId.Should().Be(MaterialPacketId.MythicGoldN1);
        b.PacketName.Should().Be("MP-MythicGold-N1");
        b.RecipeHashBlake2b.Should().Be(
            MaterialLibrary.RecipeHash(MaterialPacketId.MythicGoldN1));
        b.RequestHashBlake2b.Should().Be(RequestHash);
        b.CreatedUtcIso.Should().Be(Utc);
        b.BindingHashBlake2b.Should().BeEmpty();
        b.SignatureHex.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", "2026-05-04T12:00:00Z", "request-hash-empty")]
    [InlineData("abc", "", "utc-empty")]
    public void Assemble_Refusals(string req, string utc, string reason)
    {
        Action act = () => MaterialBindingSigner.Assemble(
            req, MaterialPacketId.TeluguPainterlyN1, utc);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage($"rcos.mat.binding|refused|reason={reason}");
    }

    // ----- MaterialBindingSigner.Sign / Verify -----

    [Fact]
    public void Sign_Verify_RoundTrip()
    {
        var b = MaterialBindingSigner.Assemble(
            RequestHash, MaterialPacketId.DevotionalAuraN1, Utc);
        var signed = MaterialBindingSigner.Sign(b, D, E, N);

        signed.BindingHashBlake2b.Should().NotBeEmpty();
        signed.SignatureHex.Should().NotBeEmpty();
        MaterialBindingSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Sign_IsByteIdenticalForIdenticalInputs()
    {
        var b1 = MaterialBindingSigner.Assemble(
            RequestHash, MaterialPacketId.ChildStorybookN1, Utc);
        var b2 = MaterialBindingSigner.Assemble(
            RequestHash, MaterialPacketId.ChildStorybookN1, Utc);

        var s1 = MaterialBindingSigner.Sign(b1, D, E, N);
        var s2 = MaterialBindingSigner.Sign(b2, D, E, N);

        s1.BindingHashBlake2b.Should().Be(s2.BindingHashBlake2b);
        s1.SignatureHex.Should().Be(s2.SignatureHex);
    }

    [Fact]
    public void Sign_DifferentPacket_ProducesDifferentBindingHash()
    {
        var a = MaterialBindingSigner.Sign(
            MaterialBindingSigner.Assemble(
                RequestHash, MaterialPacketId.TeluguPainterlyN1, Utc),
            D, E, N);
        var b = MaterialBindingSigner.Sign(
            MaterialBindingSigner.Assemble(
                RequestHash, MaterialPacketId.SliceOfLifeNaturalN1, Utc),
            D, E, N);

        a.BindingHashBlake2b.Should().NotBe(b.BindingHashBlake2b);
    }

    [Fact]
    public void Sign_DifferentRequestHash_ProducesDifferentBindingHash()
    {
        const string other =
            "1111111111111111111111111111111111111111111111111111111111111111";
        var a = MaterialBindingSigner.Sign(
            MaterialBindingSigner.Assemble(
                RequestHash, MaterialPacketId.MythicGoldN1, Utc),
            D, E, N);
        var b = MaterialBindingSigner.Sign(
            MaterialBindingSigner.Assemble(
                other, MaterialPacketId.MythicGoldN1, Utc),
            D, E, N);

        a.BindingHashBlake2b.Should().NotBe(b.BindingHashBlake2b);
    }

    [Fact]
    public void Verify_TamperedRecipeHash_Fails()
    {
        var signed = MaterialBindingSigner.Sign(
            MaterialBindingSigner.Assemble(
                RequestHash, MaterialPacketId.TeluguPainterlyN1, Utc),
            D, E, N);

        var tampered = signed with
        {
            RecipeHashBlake2b =
                "0000000000000000000000000000000000000000000000000000000000000000",
        };
        MaterialBindingSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_EmptyHashOrSig_ReturnsFalse()
    {
        var b = MaterialBindingSigner.Assemble(
            RequestHash, MaterialPacketId.MythicGoldN1, Utc);
        // Unsigned (Assemble result) must not verify.
        MaterialBindingSigner.Verify(b, E, N).Should().BeFalse();
    }
}
