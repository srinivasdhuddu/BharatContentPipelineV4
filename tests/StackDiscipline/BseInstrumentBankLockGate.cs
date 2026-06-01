// Bharat Cinema OS · Tier 2.5 · Bse instrument bank lock gate.
//
// 12 facts. 3 ungated structural pins (G-BSE-IB-1/2/3). Rest gated
// on RUN_BSE_INSTRUMENT_BANK_LOCK=1.
//
// Reason-trace Ns = "cinema.bse.instrument-bank.lock".

namespace StackDiscipline.BseInstrumentBank;

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.V1.Bank;
using SharedLibrary.Intelligence.Bse.V1.Waveguide;
using Xunit;

public sealed class BseInstrumentBankLockGate
{
    public const string Ns      = "cinema.bse.instrument-bank.lock";
    public const string EnvFlag = "RUN_BSE_INSTRUMENT_BANK_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    // ── Ungated structural pins ──────────────────────────────────

    [Fact]
    public void G_BSE_IB_1_locked_entry_count_is_six()
    {
        BseInstrumentBank.LockedEntryCount
            .Should().Be(6, Reason("locked-entry-count-not-six"));
    }

    [Fact]
    public void G_BSE_IB_2_schema_tag_is_v1()
    {
        BseInstrumentBank.SchemaTag
            .Should().Be("cinema.bse.instrument-bank.v1", Reason("schema-tag-drift"));
        BseInstrumentEntry.SchemaTag
            .Should().Be("cinema.bse.instrument-bank.entry.v1", Reason("entry-schema-tag-drift"));
    }

    [Fact]
    public void G_BSE_IB_3_signer_ns_pinned()
    {
        BseInstrumentBankSigner.Ns
            .Should().Be("cinema.bse.instrument-bank", Reason("ns-drift"));
    }

    // ── Env-gated facts ──────────────────────────────────────────

    [Fact]
    public void G_BSE_IB_4_canonical_entries_match_locked_catalogue()
    {
        if (!Active) return;
        var entries = BseInstrumentBankSigner.Canonical();
        entries.Count.Should().Be(6, Reason("entry-count-not-six"));
        var tags = entries.Select(e => e.InstrumentTag).ToArray();
        tags.Should().Equal(
            WaveguideInstrumentTag.Bansuri,
            WaveguideInstrumentTag.Mridangam,
            WaveguideInstrumentTag.Sitar,
            WaveguideInstrumentTag.Tabla,
            WaveguideInstrumentTag.Tanpura,
            WaveguideInstrumentTag.Veena);
    }

    [Fact]
    public void G_BSE_IB_5_entries_are_ordinal_sorted()
    {
        if (!Active) return;
        var entries = BseInstrumentBankSigner.Canonical();
        for (int i = 1; i < entries.Count; i++)
            string.CompareOrdinal(entries[i - 1].InstrumentTag, entries[i].InstrumentTag)
                .Should().BeLessThan(0, Reason($"entries-not-ordinal-sorted-at-{i}"));
    }

    [Fact]
    public void G_BSE_IB_6_every_entry_tag_in_waveguide_catalogue()
    {
        if (!Active) return;
        foreach (var e in BseInstrumentBankSigner.Canonical())
            WaveguideInstrumentTag.IsInCatalogue(e.InstrumentTag)
                .Should().BeTrue(Reason($"tag-outside-catalogue|{e.InstrumentTag}"));
    }

    [Fact]
    public void G_BSE_IB_7_implemented_count_matches_waveguide_implemented_plus_drone_and_bar()
    {
        if (!Active) return;
        var bank = BseInstrumentBankSigner.MintLocked(D, E, N);
        // Sitar (KS) + Veena (KS) + Tanpura (KS drone) + Tabla (banded) + Mridangam (banded) = 5.
        // Bansuri (woodwind-pipe) deferred.
        bank.ImplementedCount.Should().Be(5, Reason("implemented-count-drift"));
        bank.DeferredCount.Should().Be(1, Reason("deferred-count-drift"));
    }

    [Fact]
    public void G_BSE_IB_8_physics_class_distribution_is_pinned()
    {
        if (!Active) return;
        var entries = BseInstrumentBankSigner.Canonical();
        entries.Count(e => e.PhysicsClass == BseInstrumentEntry.PhysicsPluckedString)
            .Should().Be(2, Reason("plucked-string-count-not-two"));
        entries.Count(e => e.PhysicsClass == BseInstrumentEntry.PhysicsDroneString)
            .Should().Be(1, Reason("drone-string-count-not-one"));
        entries.Count(e => e.PhysicsClass == BseInstrumentEntry.PhysicsBandedBar)
            .Should().Be(2, Reason("banded-bar-count-not-two"));
        entries.Count(e => e.PhysicsClass == BseInstrumentEntry.PhysicsWoodwindPipe)
            .Should().Be(1, Reason("woodwind-pipe-count-not-one"));
    }

    [Fact]
    public void G_BSE_IB_9_native_bridge_only_for_percussion()
    {
        if (!Active) return;
        foreach (var e in BseInstrumentBankSigner.Canonical())
        {
            var expectNative = e.PhysicsClass == BseInstrumentEntry.PhysicsBandedBar;
            e.NativeBridgeRequired.Should().Be(expectNative,
                Reason($"native-bridge-mismatch|{e.InstrumentTag}"));
        }
    }

    [Fact]
    public void G_BSE_IB_10_fundamental_hz_range_is_positive_and_ordered()
    {
        if (!Active) return;
        foreach (var e in BseInstrumentBankSigner.Canonical())
        {
            e.FundamentalHzMin.Should().BeGreaterThan(0, Reason($"hz-min-non-positive|{e.InstrumentTag}"));
            e.FundamentalHzMax.Should().BeGreaterThan(e.FundamentalHzMin,
                Reason($"hz-range-not-ordered|{e.InstrumentTag}"));
        }
    }

    [Fact]
    public void G_BSE_IB_11_mint_then_verify_succeeds()
    {
        if (!Active) return;
        var bank = BseInstrumentBankSigner.MintLocked(D, E, N);
        bank.ManifestHashBlake2b.Should().NotBeNullOrEmpty(Reason("manifest-hash-empty"));
        bank.CatalogueHashBlake2b.Should().NotBeNullOrEmpty(Reason("catalogue-hash-empty"));
        bank.SignatureHex.Should().NotBeNullOrEmpty(Reason("signature-empty"));
        BseInstrumentBankSigner.Verify(bank, E, N)
            .Should().BeTrue(Reason("verify-rejected-fresh-mint"));
    }

    [Fact]
    public void G_BSE_IB_12_tamper_with_implemented_count_is_rejected()
    {
        if (!Active) return;
        var bank = BseInstrumentBankSigner.MintLocked(D, E, N);
        var tampered = bank with { ImplementedCount = bank.ImplementedCount + 1 };
        BseInstrumentBankSigner.Verify(tampered, E, N)
            .Should().BeFalse(Reason("tamper-implemented-count-accepted"));
    }
}
