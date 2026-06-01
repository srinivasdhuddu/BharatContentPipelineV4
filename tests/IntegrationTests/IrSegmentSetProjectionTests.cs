// VL.1.bridge — Functional facts for IrSegmentSetProjection.
//
// What this proves:
//   - IrSegmentSet (canonical V1 contract) projects onto RenderIR.Segments
//     (VL.1 schema field) with byte-stable ContentHash + preserved order.
//   - WithCacheHits overlays CachedMp4Path WITHOUT touching ContentHash or
//     re-ordering segments, even when only some segments hit the cache.
//   - Projection is idempotent — re-projecting the same set yields the same
//     RenderIR (so it's safe to call defensively in any pipeline stage).
//
// Why it matters: this file is the ONLY contract between the canonical
// IrSegmentSet (cache + snapshot store) and the IR that the renderer reads.
// If these invariants drift, segment caching becomes incorrect — wrong MP4
// gets copy-muxed for the wrong content hash, or scene order flips.

using FluentAssertions;
using SharedLibrary.Contracts.VideoLab.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Models.World;
using RenderIR = SharedLibrary.Models.World.RenderIR;

namespace IntegrationTests;

public sealed class IrSegmentSetProjectionTests
{
    private static RenderIR MinimalIr() => new(
        Version: "1.0",
        Inputs:  new[] { new RenderInput("a", "image", "/m/a.png", "h-a") },
        Layers:  new[] { new RenderLayer(0, "a", new Dictionary<string, string>
        {
            ["startMs"] = "0", ["durMs"] = "5000", ["lane"] = "1",
        }) },
        Filters: Array.Empty<RenderFilter>(),
        Audio:   new RenderAudioGraph(Array.Empty<string>(), Array.Empty<string>(), null),
        Output:  new RenderOutput(1920, 1080, 30, "h264", "mp4"));

    private static IrSegmentSet ThreeSceneSet() => new(
        JobId:           Guid.NewGuid(),
        SnapshotId:      Guid.NewGuid(),
        IrVersion:       "1.0",
        TotalDurationMs: 15_000,
        Segments: new[]
        {
            new IrSegment(SceneNumber: 1, InTimeMs: 0,      OutTimeMs: 5_000,
                ContentHash: new string('a', 64),
                InputIds: new[] { "a" }, LayerOrders: new[] { 0 }, FilterNames: Array.Empty<string>()),
            new IrSegment(SceneNumber: 2, InTimeMs: 5_000,  OutTimeMs: 10_000,
                ContentHash: new string('b', 64),
                InputIds: new[] { "b" }, LayerOrders: new[] { 1 }, FilterNames: Array.Empty<string>()),
            new IrSegment(SceneNumber: 3, InTimeMs: 10_000, OutTimeMs: 15_000,
                ContentHash: new string('c', 64),
                InputIds: new[] { "c" }, LayerOrders: new[] { 2 }, FilterNames: Array.Empty<string>()),
        },
        SegmentedAtUtc: DateTime.UtcNow);

    [Fact]
    public void ApplyTo_PopulatesSegmentsField_PreservingOrderAndCount()
    {
        var ir = MinimalIr();
        ir.Segments.Should().BeNull("RenderIR.Segments is null until VL.1 projection runs");

        var set = ThreeSceneSet();
        var projected = set.ApplyTo(ir);

        projected.Segments.Should().NotBeNull().And.HaveCount(3);
        projected.Segments![0].Index.Should().Be(0);
        projected.Segments![1].Index.Should().Be(1);
        projected.Segments![2].Index.Should().Be(2);
    }

    [Fact]
    public void ApplyTo_PreservesContentHash_ByteForByte()
    {
        // The canonical hasher's output IS the contract — projection must not
        // re-hash, normalise, or trim. Drift here breaks segment cache lookups.
        var set = ThreeSceneSet();
        var projected = set.ApplyTo(MinimalIr());

        for (int i = 0; i < set.Segments.Count; i++)
            projected.Segments![i].ContentHash.Should().Be(set.Segments[i].ContentHash);
    }

    [Fact]
    public void ApplyTo_MapsInTimeAndOutTime_ToStartMsAndDurationMs()
    {
        var set = ThreeSceneSet();
        var projected = set.ApplyTo(MinimalIr());

        projected.Segments![0].StartMs.Should().Be(0);
        projected.Segments![0].DurationMs.Should().Be(5_000);
        projected.Segments![1].StartMs.Should().Be(5_000);
        projected.Segments![1].DurationMs.Should().Be(5_000);
        projected.Segments![2].StartMs.Should().Be(10_000);
        projected.Segments![2].DurationMs.Should().Be(5_000);
    }

    [Fact]
    public void ApplyTo_PreservesLayerOrders_PerSegment()
    {
        var set = ThreeSceneSet();
        var projected = set.ApplyTo(MinimalIr());

        projected.Segments![0].LayerOrders.Should().Equal(0);
        projected.Segments![1].LayerOrders.Should().Equal(1);
        projected.Segments![2].LayerOrders.Should().Equal(2);
    }

    [Fact]
    public void ApplyTo_LeavesCachedMp4PathNull_ForAllSegments()
    {
        // Cache lookup is a separate step (WithCacheHits). Projection itself
        // never reaches into a cache store — keeps it pure + I/O-free.
        var projected = ThreeSceneSet().ApplyTo(MinimalIr());
        projected.Segments!.Should().AllSatisfy(s => s.CachedMp4Path.Should().BeNull());
    }

    [Fact]
    public void ApplyTo_DoesNotMutateInputIr_RecordsAreImmutable()
    {
        var ir = MinimalIr();
        _ = ThreeSceneSet().ApplyTo(ir);
        ir.Segments.Should().BeNull("the original IR record must remain untouched");
    }

    [Fact]
    public void ApplyTo_PreservesAllOtherIrFields()
    {
        var ir = MinimalIr();
        var projected = ThreeSceneSet().ApplyTo(ir);

        projected.Version.Should().Be(ir.Version);
        projected.Inputs.Should().BeEquivalentTo(ir.Inputs);
        projected.Layers.Should().BeEquivalentTo(ir.Layers);
        projected.Filters.Should().BeEquivalentTo(ir.Filters);
        projected.Audio.Should().Be(ir.Audio);
        projected.Output.Should().Be(ir.Output);
    }

    [Fact]
    public void ApplyTo_IsIdempotent_RepeatedProjectionsYieldEqualSegments()
    {
        var set = ThreeSceneSet();
        var once  = set.ApplyTo(MinimalIr());
        var twice = set.ApplyTo(once);

        twice.Segments!.Select(s => s.ContentHash)
             .Should().Equal(once.Segments!.Select(s => s.ContentHash));
        twice.Segments!.Select(s => s.Index)
             .Should().Equal(once.Segments!.Select(s => s.Index));
    }

    [Fact]
    public void WithCacheHits_PopulatesCachedMp4Path_ForMatchingHashesOnly()
    {
        var projected = ThreeSceneSet().ApplyTo(MinimalIr());
        var hashA = projected.Segments![0].ContentHash;
        var hashC = projected.Segments![2].ContentHash;

        var hits = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [hashA] = "/cache/a.mp4",
            [hashC] = "/cache/c.mp4",
            // hash for segment 1 deliberately omitted — should remain null
        };

        var withHits = projected.WithCacheHits(hits);

        withHits.Segments![0].CachedMp4Path.Should().Be("/cache/a.mp4");
        withHits.Segments![1].CachedMp4Path.Should().BeNull("segment 1 has no cache hit");
        withHits.Segments![2].CachedMp4Path.Should().Be("/cache/c.mp4");
    }

    [Fact]
    public void WithCacheHits_DoesNotChangeContentHashOrOrder()
    {
        var projected = ThreeSceneSet().ApplyTo(MinimalIr());
        var hits = projected.Segments!.ToDictionary(s => s.ContentHash, _ => "/cache/x.mp4");

        var withHits = projected.WithCacheHits(hits);

        withHits.Segments!.Select(s => s.ContentHash)
                .Should().Equal(projected.Segments!.Select(s => s.ContentHash));
        withHits.Segments!.Select(s => s.Index)
                .Should().Equal(projected.Segments!.Select(s => s.Index));
    }

    [Fact]
    public void WithCacheHits_OnIrWithNoSegments_ReturnsIrUnchanged()
    {
        var ir = MinimalIr(); // Segments is null
        var result = ir.WithCacheHits(new Dictionary<string, string>());
        result.Should().BeSameAs(ir);
    }

    [Fact]
    public void WithCacheHits_EmptyLookup_LeavesAllCachedPathsNull()
    {
        var projected = ThreeSceneSet().ApplyTo(MinimalIr());
        var withHits = projected.WithCacheHits(new Dictionary<string, string>());

        withHits.Segments!.Should().AllSatisfy(s => s.CachedMp4Path.Should().BeNull());
    }
}
