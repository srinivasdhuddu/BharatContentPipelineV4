// Bharat Cinema OS · Tier 2.18 · AssetFactory lock gate.
//
// Pins: 4-discipline enum (D1..D4), emission id determinism, manifest
// pinned-order, per-receipt sig verify, tamper rejection.
//
// 13 facts. 3 ungated + 10 env-gated under RUN_ASSET_FACTORY_LOCK=1.

namespace StackDiscipline.AssetFactoryLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.AssetFactory.V1;
using Xunit;

public sealed class AssetFactoryLockGate
{
    public const string Ns      = "cinema.asset.factory.lock";
    public const string EnvFlag = "RUN_ASSET_FACTORY_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string FixedHash(byte tag) => new string((char)('a' + (tag % 6)), 64);

    private static AssetEmitterReceipt Mint(AssetDiscipline disc, long seed)
        => AssetFactorySigner.MintEmission(disc, seed, FixedHash((byte)disc), FixedHash((byte)((int)disc + 10)), D, E, N);

    private static List<AssetEmitterReceipt> AllFour() => new()
    {
        Mint(AssetDiscipline.D1Character,   1),
        Mint(AssetDiscipline.D2Environment, 2),
        Mint(AssetDiscipline.D3Motion,      3),
        Mint(AssetDiscipline.D4Audio,       4),
    };

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_AFC_1_schema_tags_pinned()
    {
        AssetEmitterReceipt.SchemaTag .Should().Be("cinema.asset.emission.v1",         Reason("emission-schema-drift"));
        AssetFactoryManifest.SchemaTag.Should().Be("cinema.asset.factory.manifest.v1", Reason("manifest-schema-drift"));
    }

    [Fact]
    public void G_AFC_2_discipline_count_and_ordering_pinned()
    {
        AssetFactoryManifest.LockedDisciplineCount.Should().Be(4, Reason("locked-count-drift"));
        AssetFactorySigner.LockedDisciplineOrder.Count.Should().Be(4, Reason("order-size-drift"));
        AssetFactorySigner.LockedDisciplineOrder[0].Should().Be(AssetDiscipline.D1Character,   Reason("pos-0-drift"));
        AssetFactorySigner.LockedDisciplineOrder[3].Should().Be(AssetDiscipline.D4Audio,       Reason("pos-3-drift"));
    }

    [Fact]
    public void G_AFC_3_signer_ns_pinned()
    {
        AssetFactorySigner.Ns.Should().Be("cinema.asset.factory", Reason("ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_AFC_4_emission_id_deterministic()
    {
        if (!Active) return;
        var a = AssetFactorySigner.ComputeEmissionId(AssetDiscipline.D1Character, 42L, FixedHash(1), FixedHash(2));
        var b = AssetFactorySigner.ComputeEmissionId(AssetDiscipline.D1Character, 42L, FixedHash(1), FixedHash(2));
        a.Should().Be(b, Reason("emission-id-nondeterministic"));
        a.Length.Should().Be(64, Reason("hex-length-drift"));
    }

    [Fact]
    public void G_AFC_5_emission_id_differs_per_seed()
    {
        if (!Active) return;
        var a = AssetFactorySigner.ComputeEmissionId(AssetDiscipline.D1Character, 1L, FixedHash(1), FixedHash(2));
        var b = AssetFactorySigner.ComputeEmissionId(AssetDiscipline.D1Character, 2L, FixedHash(1), FixedHash(2));
        a.Should().NotBe(b, Reason("emission-id-collision-on-seed"));
    }

    [Fact]
    public void G_AFC_6_emission_id_differs_per_discipline()
    {
        if (!Active) return;
        var a = AssetFactorySigner.ComputeEmissionId(AssetDiscipline.D1Character,   1L, FixedHash(1), FixedHash(2));
        var b = AssetFactorySigner.ComputeEmissionId(AssetDiscipline.D2Environment, 1L, FixedHash(1), FixedHash(2));
        a.Should().NotBe(b, Reason("emission-id-collision-across-discipline"));
    }

    [Fact]
    public void G_AFC_7_mint_emission_then_verify()
    {
        if (!Active) return;
        var r = Mint(AssetDiscipline.D1Character, 7);
        AssetFactorySigner.VerifyEmission(r, E, N).Should().BeTrue(Reason("emission-verify-rejected"));
    }

    [Fact]
    public void G_AFC_8_negative_seed_throws()
    {
        if (!Active) return;
        Action act = () => AssetFactorySigner.MintEmission(AssetDiscipline.D1Character, -1L, FixedHash(1), FixedHash(2), D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("negative-seed-accepted"));
    }

    [Fact]
    public void G_AFC_9_manifest_mint_then_verify()
    {
        if (!Active) return;
        var m = AssetFactorySigner.MintManifest("manifest-0", AllFour(), D, E, N);
        AssetFactorySigner.VerifyManifest(m, E, N).Should().BeTrue(Reason("manifest-verify-rejected"));
        m.EmissionCount.Should().Be(4, Reason("emission-count-drift"));
    }

    [Fact]
    public void G_AFC_10_manifest_order_drift_throws()
    {
        if (!Active) return;
        var list = AllFour();
        (list[0], list[1]) = (list[1], list[0]);
        Action act = () => AssetFactorySigner.MintManifest("manifest-1", list, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("order-drift-accepted"));
    }

    [Fact]
    public void G_AFC_11_manifest_short_count_throws()
    {
        if (!Active) return;
        var list = AllFour();
        list.RemoveAt(list.Count - 1);
        Action act = () => AssetFactorySigner.MintManifest("manifest-2", list, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("short-count-accepted"));
    }

    [Fact]
    public void G_AFC_12_emission_id_tamper_breaks_verify()
    {
        if (!Active) return;
        var r   = Mint(AssetDiscipline.D2Environment, 12);
        var bad = r with { EmissionIdBlake2b = new string('0', r.EmissionIdBlake2b.Length) };
        AssetFactorySigner.VerifyEmission(bad, E, N).Should().BeFalse(Reason("emission-id-tamper-accepted"));
    }

    [Fact]
    public void G_AFC_13_emission_list_hash_tamper_breaks_manifest_verify()
    {
        if (!Active) return;
        var m   = AssetFactorySigner.MintManifest("manifest-3", AllFour(), D, E, N);
        var bad = m with { EmissionListHashBlake2b = new string('0', m.EmissionListHashBlake2b.Length) };
        AssetFactorySigner.VerifyManifest(bad, E, N).Should().BeFalse(Reason("list-hash-tamper-accepted"));
    }
}
