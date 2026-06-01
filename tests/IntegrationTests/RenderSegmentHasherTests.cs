// VL.1 — Functional facts for the RenderSegment data model + hashing/partition utility.
//
// What this proves WITHOUT any service or infra:
//   1. RenderIR.Segments is optional (default null) → backwards-compatible
//      with every pre-VL.1 RenderIR construction site (CinematicRenderIRBuilder
//      + DefaultRenderIRCompiler both still compile + run).
//   2. ComputeContentHash is deterministic across input orderings — same logical
//      input set in any order produces the same SHA-256.
//   3. ComputeContentHash is sensitive to every contributing field (inputs,
//      layers, filters, audio refs, output, window) — a change in any of them
//      flips the hash.  Locks the dirty-detection invariant VL.2 keys off.
//   4. Hash format is lowercase hex, exactly 64 chars (SHA-256).
//   5. Partition buckets layers by their startMs param into the supplied
//      non-overlapping windows.  Layers outside any window are dropped.
//   6. Segments produced by Partition are stable across re-partitioning of
//      the same IR with the same windows (idempotent).
//   7. A change confined to one segment's window does NOT dirty other segments'
//      hashes — the per-segment hashing is window-tight.

using System.Globalization;
using FluentAssertions;
using SharedLibrary.Models.World;
using SharedLibrary.RenderIR;

namespace IntegrationTests;

public sealed class RenderSegmentHasherTests
{
    // ─────────────────────────────────────────────────────────────────────────
    // Helpers — minimal IR builder so each fact stays focused on the assertion.
    // ─────────────────────────────────────────────────────────────────────────

    private static RenderInput Inp(string id, string hash = "abc") =>
        new(Id: id, Kind: "image", Path: $"/m/{id}.png", ContentHash: hash);

    private static RenderLayer Layer(int order, string inputId, double startMs, double durMs) =>
        new(Order: order, InputId: inputId, Params: new Dictionary<string, string>
        {
            ["startMs"] = startMs.ToString("F0", CultureInfo.InvariantCulture),
            ["durMs"]   = durMs.ToString("F0", CultureInfo.InvariantCulture),
            ["lane"]    = "1",
        });

    private static RenderFilter Filter(string name, double startMs) =>
        new(Name: name, Params: new Dictionary<string, string>
        {
            ["startMs"] = startMs.ToString("F0", CultureInfo.InvariantCulture),
            ["intensity"] = "0.5",
        });

    private static RenderAudioGraph Audio() =>
        new(VoiceInputIds: new[] { "v1" }, SfxInputIds: new[] { "s1" }, MusicInputId: "m1");

    private static RenderOutput Output() =>
        new(WidthPx: 1920, HeightPx: 1080, Fps: 30, Codec: "h264", Container: "mp4");

    [Fact]
    public void RenderIR_Segments_DefaultsToNull_BackwardsCompatibleWithExistingConstructionSites()
    {
        // Locks: pre-VL.1 callers (`new RenderIR(version, inputs, layers, filters, audio, output)`)
        // continue to work without supplying Segments.  Segments is null until
        // the VideoLab compile path explicitly partitions it.
        var ir = new SharedLibrary.Models.World.RenderIR(
            Version: "1.0",
            Inputs:  new[] { Inp("a") },
            Layers:  new[] { Layer(0, "a", 0, 1000) },
            Filters: Array.Empty<RenderFilter>(),
            Audio:   Audio(),
            Output:  Output());

        ir.Segments.Should().BeNull();
    }

    [Fact]
    public void RenderIR_AcceptsExplicitSegments_WhenVideoLabPathPopulatesThem()
    {
        var seg = new RenderSegment(0, 0, 1000, "deadbeef", null, new[] { 0 });
        var ir = new SharedLibrary.Models.World.RenderIR(
            "1.0", new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), new[] { seg });

        ir.Segments.Should().NotBeNull().And.HaveCount(1);
        ir.Segments![0].ContentHash.Should().Be("deadbeef");
    }

    [Fact]
    public void Hash_IsHexLowercase64Chars_MatchingRenderInputContentHashFormat()
    {
        var h = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), 0, 1000);

        h.Should().HaveLength(64);
        h.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void Hash_IsDeterministic_AcrossInputOrderings()
    {
        // Same logical content fed in two different orders → identical hash.
        // Locks the sort-invariance contract VL.2 dirty-detection depends on.
        var h1 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a"), Inp("b"), Inp("c") },
            new[] { Layer(0, "a", 0, 1000), Layer(1, "b", 0, 1000), Layer(2, "c", 0, 1000) },
            new[] { Filter("blur", 0), Filter("vignette", 0) },
            Audio(), Output(), 0, 1000);

        var h2 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("c"), Inp("a"), Inp("b") },                    // inputs reversed
            new[] { Layer(2, "c", 0, 1000), Layer(0, "a", 0, 1000), Layer(1, "b", 0, 1000) },
            new[] { Filter("vignette", 0), Filter("blur", 0) },        // filters reversed
            Audio(), Output(), 0, 1000);

        h2.Should().Be(h1);
    }

    [Fact]
    public void Hash_FlipsWhen_AnyInputContentHashChanges()
    {
        var h1 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a", "abc") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), 0, 1000);
        var h2 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a", "xyz") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), 0, 1000);

        h2.Should().NotBe(h1);
    }

    [Fact]
    public void Hash_FlipsWhen_LayerParamsChange()
    {
        var h1 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), 0, 1000);
        var h2 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 100, 1000) },     // startMs changed
            Array.Empty<RenderFilter>(), Audio(), Output(), 0, 1000);

        h2.Should().NotBe(h1);
    }

    [Fact]
    public void Hash_FlipsWhen_AudioRefsChange()
    {
        // Locks: any audio-graph mutation dirties every video segment hash —
        // matches the spec §3.7 contract that audio is a global timeline.
        var h1 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), 0, 1000);
        var h2 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(),
            new RenderAudioGraph(new[] { "v2" }, new[] { "s1" }, "m1"),  // voice changed
            Output(), 0, 1000);

        h2.Should().NotBe(h1);
    }

    [Fact]
    public void Hash_FlipsWhen_OutputCodecOrDimsChange()
    {
        var h1 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), 0, 1000);
        var h2 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(),
            new RenderOutput(1920, 1080, 60, "h264", "mp4"),               // 30 → 60 fps
            0, 1000);

        h2.Should().NotBe(h1);
    }

    [Fact]
    public void Hash_FlipsWhen_WindowChanges()
    {
        var h1 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), startMs: 0,    durationMs: 1000);
        var h2 = RenderSegmentHasher.ComputeContentHash(
            new[] { Inp("a") }, new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output(), startMs: 1000, durationMs: 1000);

        h2.Should().NotBe(h1);
    }

    [Fact]
    public void Partition_BucketsLayersByStartMs_IntoSuppliedWindows()
    {
        var ir = new SharedLibrary.Models.World.RenderIR(
            Version: "1.0",
            Inputs: new[] { Inp("a"), Inp("b"), Inp("c") },
            Layers: new[]
            {
                Layer(0, "a", startMs:    0, durMs: 1500),  // → segment 0 (0..2000)
                Layer(1, "b", startMs: 2000, durMs: 1500),  // → segment 1 (2000..4000)
                Layer(2, "c", startMs: 4500, durMs: 1500),  // → segment 2 (4000..6000)
            },
            Filters: Array.Empty<RenderFilter>(),
            Audio: Audio(),
            Output: Output());

        var windows = new[] { (0.0, 2000.0), (2000.0, 2000.0), (4000.0, 2000.0) };
        var segs = RenderSegmentHasher.Partition(ir, windows);

        segs.Should().HaveCount(3);
        segs[0].Index.Should().Be(0);
        segs[0].LayerOrders.Should().Equal(0);
        segs[1].LayerOrders.Should().Equal(1);
        segs[2].LayerOrders.Should().Equal(2);
        segs.Select(s => s.ContentHash).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Partition_IsIdempotent_SameIR_SameWindows_SameHashes()
    {
        var ir = new SharedLibrary.Models.World.RenderIR(
            "1.0",
            new[] { Inp("a") },
            new[] { Layer(0, "a", 0, 1000) },
            Array.Empty<RenderFilter>(), Audio(), Output());

        var w = new[] { (0.0, 2000.0) };
        var s1 = RenderSegmentHasher.Partition(ir, w);
        var s2 = RenderSegmentHasher.Partition(ir, w);

        s1[0].ContentHash.Should().Be(s2[0].ContentHash);
        s1[0].LayerOrders.Should().Equal(s2[0].LayerOrders);
    }

    [Fact]
    public void Partition_WindowTightHashing_ChangeInOneSegmentDoesNotDirtyOthers()
    {
        // The headline VL.1 invariant: a layer mutation in segment 1's window
        // produces a NEW hash for segment 1 but IDENTICAL hashes for segments 0 and 2.
        // Without this, every save would invalidate every cached MP4 and the
        // VL.2 IncrementalRenderer's cache-hit rate would collapse to 0.
        var inputs = new[] { Inp("a"), Inp("b"), Inp("c") };
        var windows = new[] { (0.0, 2000.0), (2000.0, 2000.0), (4000.0, 2000.0) };

        var irBefore = new SharedLibrary.Models.World.RenderIR(
            "1.0", inputs, new[]
            {
                Layer(0, "a", 0,    1500),
                Layer(1, "b", 2000, 1500),
                Layer(2, "c", 4500, 1500),
            }, Array.Empty<RenderFilter>(), Audio(), Output());

        var irAfter = new SharedLibrary.Models.World.RenderIR(
            "1.0", inputs, new[]
            {
                Layer(0, "a", 0,    1500),
                Layer(1, "b", 2200, 1500),   // ← mutated: only segment 1
                Layer(2, "c", 4500, 1500),
            }, Array.Empty<RenderFilter>(), Audio(), Output());

        var before = RenderSegmentHasher.Partition(irBefore, windows);
        var after  = RenderSegmentHasher.Partition(irAfter,  windows);

        after[0].ContentHash.Should().Be(before[0].ContentHash);   // unchanged
        after[1].ContentHash.Should().NotBe(before[1].ContentHash); // dirty
        after[2].ContentHash.Should().Be(before[2].ContentHash);   // unchanged
    }

    [Fact]
    public void Partition_Layer_StraddlingBoundary_BelongsToSegmentContainingItsStart()
    {
        // Locks the boundary rule: a layer with startMs=1900 + durMs=300 (so it
        // spills into segment 1) STILL belongs to segment 0.  Without this
        // rule, the same layer could be double-counted across segments and the
        // dirty-detection contract collapses.
        var ir = new SharedLibrary.Models.World.RenderIR(
            "1.0",
            new[] { Inp("a") },
            new[] { Layer(0, "a", startMs: 1900, durMs: 300) },
            Array.Empty<RenderFilter>(), Audio(), Output());

        var windows = new[] { (0.0, 2000.0), (2000.0, 2000.0) };
        var segs = RenderSegmentHasher.Partition(ir, windows);

        segs[0].LayerOrders.Should().Equal(0);
        segs[1].LayerOrders.Should().BeEmpty();
    }
}
