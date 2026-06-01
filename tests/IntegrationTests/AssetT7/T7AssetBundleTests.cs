// Bharat Cinema OS - Phase M2 - T7AssetBundle tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService substring).
// Tests prove the signed asset-manifest contract for the locked
// T7-krishna-arjuna / N1-telugu / F1-full-3d-runtime-cinema cell.
//
// Coverage:
//   * Happy path signs + verifies; cross-binds locked-cell axis
//     tags; entries sorted Ordinal by Kind.
//   * Replay byte-identical (deterministic).
//   * Tamper-breaks-verify (bundle hash + entry hash).
//   * Entry-count mismatch throws.
//   * Unknown kind throws.
//   * Duplicate kind throws.
//   * Empty path throws.
//   * Path outside required prefix throws.
//   * Empty bytes throws.
//   * Different bytes change bundle signature.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Asset.V1;
using Xunit;

namespace IntegrationTests.AssetT7;

[Trait("Phase", "M2-T7AssetBundle")]
public sealed class T7AssetBundleTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // Three synthetic, deterministic byte blobs that act as
    // proxies for Krishna .glb / Arjuna .glb / Kurukshetra .blend
    // during charter coverage. M3+ supplies real binaries via the
    // same surface.
    private static byte[] Bytes(byte seed, int len = 64)
    {
        var b = new byte[len];
        for (int i = 0; i < len; i++) b[i] = (byte)((seed + i * 31) & 0xFF);
        return b;
    }

    private static IReadOnlyList<(string, string, byte[])> ThreeValid() => new[]
    {
        (T7AssetEntry.KindKrishna,      "assets/T7_N1_F1/krishna.glb",        Bytes(0x11)),
        (T7AssetEntry.KindArjuna,       "assets/T7_N1_F1/arjuna.glb",         Bytes(0x22)),
        (T7AssetEntry.KindKurukshetra,  "assets/T7_N1_F1/kurukshetra.blend",  Bytes(0x33)),
    };

    [Fact]
    public void Happy_path_signs_and_verifies()
    {
        var r = T7AssetBundle.Bundle(ThreeValid(), D, E, N);

        r.Schema.Should().Be(T7AssetBundleReceipt.SchemaTag);
        r.StoryAxisTag.Should().Be(T7AssetBundleReceipt.BundleStoryAxisTag);
        r.NativityAxisTag.Should().Be(T7AssetBundleReceipt.BundleNativityAxisTag);
        r.FormatAxisTag.Should().Be(T7AssetBundleReceipt.BundleFormatAxisTag);
        r.Entries.Length.Should().Be(T7AssetBundleReceipt.RequiredEntryCount);
        r.BundleHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
        r.Reason.Should().StartWith("cinema.asset.t7|bundled|");
        T7AssetBundle.Verify(r, E, N).Should().BeTrue();
    }

    [Fact]
    public void Entries_are_sorted_ordinal_by_kind()
    {
        var r = T7AssetBundle.Bundle(ThreeValid(), D, E, N);

        var kinds = r.Entries.Select(x => x.Kind).ToArray();
        kinds.Should().Equal(
            T7AssetEntry.KindArjuna,
            T7AssetEntry.KindKrishna,
            T7AssetEntry.KindKurukshetra);
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = T7AssetBundle.Bundle(ThreeValid(), D, E, N);
        var b = T7AssetBundle.Bundle(ThreeValid(), D, E, N);

        a.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.EntriesCanonical.Should().Be(b.EntriesCanonical);
    }

    [Fact]
    public void Different_bytes_change_signature()
    {
        var a = T7AssetBundle.Bundle(ThreeValid(), D, E, N);

        var alt = new[]
        {
            (T7AssetEntry.KindKrishna,      "assets/T7_N1_F1/krishna.glb",        Bytes(0x99)),
            (T7AssetEntry.KindArjuna,       "assets/T7_N1_F1/arjuna.glb",         Bytes(0x22)),
            (T7AssetEntry.KindKurukshetra,  "assets/T7_N1_F1/kurukshetra.blend",  Bytes(0x33)),
        };
        var b = T7AssetBundle.Bundle(alt, D, E, N);

        b.BundleHashBlake2b.Should().NotBe(a.BundleHashBlake2b);
        b.SignatureHex.Should().NotBe(a.SignatureHex);
    }

    [Fact]
    public void Tamper_on_bundle_hash_breaks_verify()
    {
        var r = T7AssetBundle.Bundle(ThreeValid(), D, E, N);
        var tampered = r with { BundleHashBlake2b = new string('0', r.BundleHashBlake2b.Length) };
        T7AssetBundle.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_on_entries_canonical_breaks_verify()
    {
        var r = T7AssetBundle.Bundle(ThreeValid(), D, E, N);
        var tampered = r with { EntriesCanonical = r.EntriesCanonical + "|x" };
        T7AssetBundle.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Entry_count_below_required_throws()
    {
        var two = new[]
        {
            (T7AssetEntry.KindKrishna, "assets/T7_N1_F1/k.glb", Bytes(0x11)),
            (T7AssetEntry.KindArjuna,  "assets/T7_N1_F1/a.glb", Bytes(0x22)),
        };
        var ex = Assert.Throws<T7AssetBundleFailedException>(
            () => T7AssetBundle.Bundle(two, D, E, N));
        ex.Stage.Should().Be(T7AssetBundleReceipt.StageEntryCount);
        ex.Message.Should().Contain("cinema.asset.t7|entry-count-mismatch");
    }

    [Fact]
    public void Entry_count_above_required_throws()
    {
        var four = new[]
        {
            (T7AssetEntry.KindKrishna,      "assets/T7_N1_F1/k.glb",  Bytes(0x11)),
            (T7AssetEntry.KindArjuna,       "assets/T7_N1_F1/a.glb",  Bytes(0x22)),
            (T7AssetEntry.KindKurukshetra,  "assets/T7_N1_F1/kx.blend", Bytes(0x33)),
            (T7AssetEntry.KindKurukshetra,  "assets/T7_N1_F1/ky.blend", Bytes(0x44)),
        };
        var ex = Assert.Throws<T7AssetBundleFailedException>(
            () => T7AssetBundle.Bundle(four, D, E, N));
        ex.Stage.Should().Be(T7AssetBundleReceipt.StageEntryCount);
    }

    [Fact]
    public void Unknown_kind_throws()
    {
        var bad = new[]
        {
            (T7AssetEntry.KindKrishna, "assets/T7_N1_F1/k.glb",        Bytes(0x11)),
            (T7AssetEntry.KindArjuna,  "assets/T7_N1_F1/a.glb",        Bytes(0x22)),
            ("dog-character",          "assets/T7_N1_F1/dog.glb",      Bytes(0x33)),
        };
        var ex = Assert.Throws<T7AssetBundleFailedException>(
            () => T7AssetBundle.Bundle(bad, D, E, N));
        ex.Stage.Should().Be(T7AssetBundleReceipt.StageEntryKind);
        ex.Message.Should().Contain("entry-kind-unknown");
    }

    [Fact]
    public void Duplicate_kind_throws()
    {
        var dup = new[]
        {
            (T7AssetEntry.KindKrishna,      "assets/T7_N1_F1/k1.glb", Bytes(0x11)),
            (T7AssetEntry.KindKrishna,      "assets/T7_N1_F1/k2.glb", Bytes(0x22)),
            (T7AssetEntry.KindKurukshetra,  "assets/T7_N1_F1/x.blend", Bytes(0x33)),
        };
        var ex = Assert.Throws<T7AssetBundleFailedException>(
            () => T7AssetBundle.Bundle(dup, D, E, N));
        ex.Stage.Should().Be(T7AssetBundleReceipt.StageDuplicateKind);
        ex.Message.Should().Contain("entry-kind-duplicate");
    }

    [Fact]
    public void Empty_path_throws()
    {
        var bad = new[]
        {
            (T7AssetEntry.KindKrishna,     "",                            Bytes(0x11)),
            (T7AssetEntry.KindArjuna,      "assets/T7_N1_F1/a.glb",       Bytes(0x22)),
            (T7AssetEntry.KindKurukshetra, "assets/T7_N1_F1/x.blend",     Bytes(0x33)),
        };
        var ex = Assert.Throws<T7AssetBundleFailedException>(
            () => T7AssetBundle.Bundle(bad, D, E, N));
        ex.Stage.Should().Be(T7AssetBundleReceipt.StageEntryPath);
        ex.Message.Should().Contain("entry-path-empty");
    }

    [Fact]
    public void Path_outside_prefix_throws()
    {
        var bad = new[]
        {
            (T7AssetEntry.KindKrishna,     "assets/other/k.glb",         Bytes(0x11)),
            (T7AssetEntry.KindArjuna,      "assets/T7_N1_F1/a.glb",      Bytes(0x22)),
            (T7AssetEntry.KindKurukshetra, "assets/T7_N1_F1/x.blend",    Bytes(0x33)),
        };
        var ex = Assert.Throws<T7AssetBundleFailedException>(
            () => T7AssetBundle.Bundle(bad, D, E, N));
        ex.Stage.Should().Be(T7AssetBundleReceipt.StageEntryPath);
        ex.Message.Should().Contain("entry-path-outside-prefix");
    }

    [Fact]
    public void Empty_bytes_throws()
    {
        var bad = new[]
        {
            (T7AssetEntry.KindKrishna,     "assets/T7_N1_F1/k.glb",       Array.Empty<byte>()),
            (T7AssetEntry.KindArjuna,      "assets/T7_N1_F1/a.glb",       Bytes(0x22)),
            (T7AssetEntry.KindKurukshetra, "assets/T7_N1_F1/x.blend",     Bytes(0x33)),
        };
        var ex = Assert.Throws<T7AssetBundleFailedException>(
            () => T7AssetBundle.Bundle(bad, D, E, N));
        ex.Stage.Should().Be(T7AssetBundleReceipt.StageEntryBytes);
    }

    [Fact]
    public void Per_entry_hash_recorded_is_blake2b_256_hex_64()
    {
        var r = T7AssetBundle.Bundle(ThreeValid(), D, E, N);
        foreach (var e in r.Entries)
        {
            e.HashBlake2b.Should().HaveLength(64);
            e.SizeBytes.Should().BeGreaterThan(0);
        }
    }
}
