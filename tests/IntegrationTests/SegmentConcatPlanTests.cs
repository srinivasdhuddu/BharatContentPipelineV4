// VL.2.concat — Functional facts for SegmentConcatPlanner.
//
// Pins the contract that turns a projected RenderIR into ffmpeg's concat
// demuxer input. Pure projection — no FFmpeg shell-out, no I/O — so every
// behaviour is deterministic + asserted byte-for-byte.

using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Models.World;

namespace IntegrationTests;

public sealed class SegmentConcatPlanTests
{
    private static SharedLibrary.Models.World.RenderIR IrWith(params RenderSegment[] segments) => new(
        Version: "1.0",
        Inputs:  Array.Empty<RenderInput>(),
        Layers:  Array.Empty<RenderLayer>(),
        Filters: Array.Empty<RenderFilter>(),
        Audio:   new RenderAudioGraph(Array.Empty<string>(), Array.Empty<string>(), null),
        Output:  new RenderOutput(1920, 1080, 30, "h264", "mp4"),
        Segments: segments);

    private static RenderSegment Seg(int index, double startMs, double durMs, string hash, string? cached) =>
        new(Index: index, StartMs: startMs, DurationMs: durMs,
            ContentHash: hash, CachedMp4Path: cached, LayerOrders: new[] { index });

    [Fact]
    public void Build_OnIrWithNullSegments_ReturnsEmptyPlan_NoThrow()
    {
        // Pre-VL.1 IRs (Segments=null) must round-trip through the planner
        // as an empty plan — keeps slideshow path byte-identical.
        var ir = new SharedLibrary.Models.World.RenderIR(
            "1.0", Array.Empty<RenderInput>(), Array.Empty<RenderLayer>(),
            Array.Empty<RenderFilter>(),
            new RenderAudioGraph(Array.Empty<string>(), Array.Empty<string>(), null),
            new RenderOutput(1920, 1080, 30, "h264", "mp4"));

        var plan = SegmentConcatPlanner.Build(ir);

        plan.Entries.Should().BeEmpty();
        plan.CopyMuxCount.Should().Be(0);
        plan.EncodeCount.Should().Be(0);
        plan.TotalDurationMs.Should().Be(0);
    }

    [Fact]
    public void Build_OneEntryPerSegment_PreservingOrder()
    {
        var ir = IrWith(
            Seg(0, 0,     5_000,  "h0", "/c/0.mp4"),
            Seg(1, 5_000, 5_000,  "h1", null),
            Seg(2, 10_000, 5_000, "h2", "/c/2.mp4"));

        var plan = SegmentConcatPlanner.Build(ir);

        plan.Entries.Select(e => e.SegmentIndex).Should().Equal(0, 1, 2);
        plan.Entries.Select(e => e.ContentHash).Should().Equal("h0", "h1", "h2");
    }

    [Fact]
    public void Build_AssignsCopyMux_WhenCachedMp4PathIsNonNull_ElseEncode()
    {
        var ir = IrWith(
            Seg(0, 0, 1_000, "h0", "/c/0.mp4"),  // cached
            Seg(1, 1_000, 1_000, "h1", null),    // dirty
            Seg(2, 2_000, 1_000, "h2", "/c/2.mp4"));

        var plan = SegmentConcatPlanner.Build(ir);

        plan.Entries[0].Kind.Should().Be(ConcatEntryKind.CopyMux);
        plan.Entries[0].Source.Should().Be("/c/0.mp4");
        plan.Entries[1].Kind.Should().Be(ConcatEntryKind.Encode);
        plan.Entries[1].Source.Should().BeNull();
        plan.Entries[2].Kind.Should().Be(ConcatEntryKind.CopyMux);
        plan.Entries[2].Source.Should().Be("/c/2.mp4");

        plan.CopyMuxCount.Should().Be(2);
        plan.EncodeCount.Should().Be(1);
    }

    [Fact]
    public void Build_TotalDurationMs_IsExactSumOfSegmentDurations()
    {
        var ir = IrWith(
            Seg(0, 0,     1_234, "h0", null),
            Seg(1, 1_234, 5_678, "h1", "/c/1.mp4"),
            Seg(2, 6_912, 9_999, "h2", null));

        var plan = SegmentConcatPlanner.Build(ir);

        plan.TotalDurationMs.Should().Be(1_234 + 5_678 + 9_999);
    }

    [Fact]
    public void EmitConcatListBody_OnlyIncludesCopyMuxEntries_InOriginalOrder()
    {
        // Encode entries are deferred — the encoder fills their paths after
        // running, then the caller appends them via AppendEncodedConcatLines.
        var ir = IrWith(
            Seg(0, 0, 1_000, "h0", "/c/zero.mp4"),
            Seg(1, 1_000, 1_000, "h1", null),
            Seg(2, 2_000, 1_000, "h2", "/c/two.mp4"));

        var body = SegmentConcatPlanner.EmitConcatListBody(SegmentConcatPlanner.Build(ir));

        body.Should().Be(
            "file '/c/zero.mp4'\nduration 1.000\n" +
            "file '/c/two.mp4'\nduration 1.000\n");
    }

    [Fact]
    public void EmitConcatListBody_EscapesSingleQuotes_PerFfmpegConcatGrammar()
    {
        // ffmpeg concat-demuxer grammar: ' inside a single-quoted token is
        // expressed as '\'' — close-quote, escaped quote, re-open-quote.
        var ir = IrWith(Seg(0, 0, 1_000, "h0", "/c/it's.mp4"));

        var body = SegmentConcatPlanner.EmitConcatListBody(SegmentConcatPlanner.Build(ir));

        body.Should().Be("file '/c/it'\\''s.mp4'\nduration 1.000\n");
    }

    [Fact]
    public void EmitConcatListBody_DurationIsFractionalSeconds_F3InvariantCulture()
    {
        // 1234 ms → "1.234". InvariantCulture so a German build agent doesn't
        // emit "1,234" and break ffmpeg's parser.
        var ir = IrWith(Seg(0, 0, 1234, "h0", "/c/0.mp4"));
        var body = SegmentConcatPlanner.EmitConcatListBody(SegmentConcatPlanner.Build(ir));
        body.Should().Contain("duration 1.234\n");
    }

    [Fact]
    public void AppendEncodedConcatLines_EmitsAllEntries_InOriginalOrder_WhenEncodedPathsSupplied()
    {
        var ir = IrWith(
            Seg(0, 0, 1_000, "h0", "/c/zero.mp4"),     // CopyMux
            Seg(1, 1_000, 1_000, "h1", null),          // Encode
            Seg(2, 2_000, 1_000, "h2", "/c/two.mp4"),  // CopyMux
            Seg(3, 3_000, 1_000, "h3", null));         // Encode

        var encoded = new Dictionary<int, string>
        {
            [1] = "/tmp/enc_1.mp4",
            [3] = "/tmp/enc_3.mp4",
        };

        var body = SegmentConcatPlanner.AppendEncodedConcatLines(
            SegmentConcatPlanner.Build(ir), encoded);

        body.Should().Be(
            "file '/c/zero.mp4'\nduration 1.000\n" +
            "file '/tmp/enc_1.mp4'\nduration 1.000\n" +
            "file '/c/two.mp4'\nduration 1.000\n" +
            "file '/tmp/enc_3.mp4'\nduration 1.000\n");
    }

    [Fact]
    public void AppendEncodedConcatLines_MissingEncodedPath_SkipsThatSegment_NoThrow()
    {
        // Defensive: if the encoder failed to produce one of the segments and
        // the caller still calls Append, we skip that row rather than throw
        // or fabricate a path. Caller is responsible for surfacing the error.
        var ir = IrWith(
            Seg(0, 0, 1_000, "h0", null),
            Seg(1, 1_000, 1_000, "h1", null));

        var encoded = new Dictionary<int, string>
        {
            [0] = "/tmp/enc_0.mp4",
            // [1] deliberately missing
        };

        var body = SegmentConcatPlanner.AppendEncodedConcatLines(
            SegmentConcatPlanner.Build(ir), encoded);

        body.Should().Be("file '/tmp/enc_0.mp4'\nduration 1.000\n");
    }

    [Fact]
    public void Plan_IsDeterministic_AcrossRepeatedBuilds()
    {
        // Two builds of the same IR produce identical concat-list bytes.
        // Locks the determinism the segment cache key derivation depends on.
        var ir = IrWith(
            Seg(0, 0,     1_000, "h0", "/c/0.mp4"),
            Seg(1, 1_000, 1_000, "h1", null),
            Seg(2, 2_000, 1_000, "h2", "/c/2.mp4"));

        var bodyA = SegmentConcatPlanner.EmitConcatListBody(SegmentConcatPlanner.Build(ir));
        var bodyB = SegmentConcatPlanner.EmitConcatListBody(SegmentConcatPlanner.Build(ir));

        bodyB.Should().Be(bodyA);
    }
}
