// Bharat Cinema OS · Tier 2.7 · KaranaVerb 108-manifest lock gate.
//
// 10 facts. 3 ungated structural pins (G-KVL-108-1/2/3). Rest gated
// on RUN_KARANA_CATALOGUE_108_LOCK=1.
//
// Reason-trace Ns = "cinema.kvl.catalogue.108.lock".

namespace StackDiscipline.KaranaCatalogue108;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using SharedLibrary.Intelligence.Kvl.V1.Library;
using Xunit;

public sealed class KaranaCatalogue108LockGate
{
    public const string Ns      = "cinema.kvl.catalogue.108.lock";
    public const string EnvFlag = "RUN_KARANA_CATALOGUE_108_LOCK";

    public const int LockedCatalogueCount = 108;
    public const int LockedImplementedCount = 8;
    public const int LockedReservedStubCount = 100;

    private static readonly Regex ReservedPattern =
        new(@"^karana-reserved-(\d{3})-v0$", RegexOptions.Compiled);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    // ── Ungated structural pins ────────────────────────────────

    [Fact]
    public void G_KVL_108_1_catalogue_count_is_108()
    {
        KaranaVerbCatalogue.Catalogue.Count
            .Should().Be(LockedCatalogueCount, Reason("catalogue-count-drift"));
    }

    [Fact]
    public void G_KVL_108_2_implemented_count_is_8()
    {
        KaranaVerbCatalogue.Implemented.Count
            .Should().Be(LockedImplementedCount, Reason("implemented-count-drift"));
    }

    [Fact]
    public void G_KVL_108_3_eight_rasa_constants_pinned()
    {
        KaranaVerbCatalogue.AdbhutaV0   .Should().Be("karana-adbhuta-v0",   Reason("adbhuta-drift"));
        KaranaVerbCatalogue.BhayanakaV0 .Should().Be("karana-bhayanaka-v0", Reason("bhayanaka-drift"));
        KaranaVerbCatalogue.BibhatsaV0  .Should().Be("karana-bibhatsa-v0",  Reason("bibhatsa-drift"));
        KaranaVerbCatalogue.HasyaV0     .Should().Be("karana-hasya-v0",     Reason("hasya-drift"));
        KaranaVerbCatalogue.KarunaV0    .Should().Be("karana-karuna-v0",    Reason("karuna-drift"));
        KaranaVerbCatalogue.RaudraV0    .Should().Be("karana-raudra-v0",    Reason("raudra-drift"));
        KaranaVerbCatalogue.ShantaV0    .Should().Be("karana-shanta-v0",    Reason("shanta-drift"));
        KaranaVerbCatalogue.ShringaraV0 .Should().Be("karana-shringara-v0", Reason("shringara-drift"));
    }

    // ── Env-gated facts ────────────────────────────────────────

    [Fact]
    public void G_KVL_108_4_catalogue_is_ordinal_sorted()
    {
        if (!Active) return;
        var cat = KaranaVerbCatalogue.Catalogue;
        for (int i = 1; i < cat.Count; i++)
            string.CompareOrdinal(cat[i - 1], cat[i])
                .Should().BeLessThan(0, Reason($"unsorted-at-{i}|{cat[i - 1]}|{cat[i]}"));
    }

    [Fact]
    public void G_KVL_108_5_no_duplicates()
    {
        if (!Active) return;
        var cat = KaranaVerbCatalogue.Catalogue;
        var unique = new HashSet<string>(cat, StringComparer.Ordinal);
        unique.Count.Should().Be(cat.Count, Reason("duplicate-verb-id-present"));
    }

    [Fact]
    public void G_KVL_108_6_implemented_subset_of_catalogue_and_flagged_implemented()
    {
        if (!Active) return;
        foreach (var id in KaranaVerbCatalogue.Implemented)
        {
            KaranaVerbCatalogue.IsInCatalogue(id)
                .Should().BeTrue(Reason($"implemented-not-in-catalogue|{id}"));
            KaranaVerbCatalogue.IsImplemented(id)
                .Should().BeTrue(Reason($"implemented-not-flagged|{id}"));
        }
    }

    [Fact]
    public void G_KVL_108_7_reserved_stub_count_and_pattern()
    {
        if (!Active) return;
        var reservedIds = KaranaVerbCatalogue.Catalogue
            .Where(v => ReservedPattern.IsMatch(v))
            .ToArray();
        reservedIds.Length.Should().Be(LockedReservedStubCount, Reason("reserved-count-drift"));

        var seen = new HashSet<int>();
        foreach (var id in reservedIds)
        {
            var m = ReservedPattern.Match(id);
            var ordinal = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            ordinal.Should().BeInRange(1, 100, Reason($"reserved-ordinal-out-of-range|{id}"));
            seen.Add(ordinal).Should().BeTrue(Reason($"reserved-ordinal-duplicate|{id}"));
        }
        seen.Count.Should().Be(100, Reason("reserved-ordinal-coverage-incomplete"));
    }

    [Fact]
    public void G_KVL_108_8_reserved_stubs_not_flagged_implemented()
    {
        if (!Active) return;
        var reservedIds = KaranaVerbCatalogue.Catalogue
            .Where(v => ReservedPattern.IsMatch(v));
        foreach (var id in reservedIds)
            KaranaVerbCatalogue.IsImplemented(id)
                .Should().BeFalse(Reason($"reserved-flagged-implemented|{id}"));
    }

    [Fact]
    public void G_KVL_108_9_implemented_plus_reserved_equals_total()
    {
        if (!Active) return;
        var implementedSet = new HashSet<string>(KaranaVerbCatalogue.Implemented, StringComparer.Ordinal);
        var reservedSet    = new HashSet<string>(
            KaranaVerbCatalogue.Catalogue.Where(v => ReservedPattern.IsMatch(v)),
            StringComparer.Ordinal);
        implementedSet.Overlaps(reservedSet)
            .Should().BeFalse(Reason("implemented-overlaps-reserved"));
        (implementedSet.Count + reservedSet.Count)
            .Should().Be(LockedCatalogueCount, Reason("partition-sum-drift"));
    }

    [Fact]
    public void G_KVL_108_10_unknown_verb_id_rejected_by_lookups()
    {
        if (!Active) return;
        KaranaVerbCatalogue.IsInCatalogue("karana-not-a-verb-zzz")
            .Should().BeFalse(Reason("unknown-id-accepted-as-catalogue-member"));
        KaranaVerbCatalogue.IsInCatalogue("")
            .Should().BeFalse(Reason("empty-id-accepted-as-catalogue-member"));
        KaranaVerbCatalogue.IsImplemented("karana-not-a-verb-zzz")
            .Should().BeFalse(Reason("unknown-id-accepted-as-implemented"));
    }
}
