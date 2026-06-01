// VL.2.resolve — Functional facts for IncrementalRenderPlanResolver.
//
// The behavioural contracts these tests pin:
//   - Cache-path resolution is scoped to plan.CachedSegments only.
//   - Eviction races (cache miss at Resolve after a hit at Plan) degrade
//     gracefully to "no cached path" rather than throwing.
//   - The fused ToProjectedIrAsync produces a renderer-ready IR carrying
//     Segments + CachedMp4Path overlay in one awaited call — locks the
//     end-to-end happy path of VL.1 + VL.1.bridge + VL.2.

using FluentAssertions;
using SharedLibrary.Contracts.VideoLab.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Models.World;

namespace IntegrationTests;

public sealed class IncrementalRenderPlanResolverTests
{
    private static IrSegment Seg(int sceneNumber, int inMs, int outMs, string hash) =>
        new(SceneNumber: sceneNumber,
            InTimeMs:    inMs,
            OutTimeMs:   outMs,
            ContentHash: hash,
            InputIds:    new[] { $"in_{sceneNumber}" },
            LayerOrders: new[] { sceneNumber - 1 },
            FilterNames: Array.Empty<string>());

    private static SharedLibrary.Models.World.RenderIR MinimalIr() => new(
        Version: "1.0",
        Inputs:  new[] { new RenderInput("in_1", "image", "/m/1.png", "h1") },
        Layers:  new[] { new RenderLayer(0, "in_1", new Dictionary<string, string>
        {
            ["startMs"] = "0", ["durMs"] = "5000", ["lane"] = "1",
        }) },
        Filters: Array.Empty<RenderFilter>(),
        Audio:   new RenderAudioGraph(Array.Empty<string>(), Array.Empty<string>(), null),
        Output:  new RenderOutput(1920, 1080, 30, "h264", "mp4"));

    [Fact]
    public async Task ResolveCachedPathsAsync_ReturnsPathsForCachedTierOnly()
    {
        var dirty     = Seg(1, 0,      5_000,  new string('a', 64));
        var cached    = Seg(2, 5_000,  10_000, new string('b', 64));
        var unchanged = Seg(3, 10_000, 15_000, new string('c', 64));

        var cache = new InMemorySegmentCacheStore();
        // Pre-load all three hashes into the cache. The resolver MUST only ask
        // about the one in plan.CachedSegments — Dirty + Unchanged are never queried.
        await cache.UpsertAsync(new SegmentCacheEntry(dirty.ContentHash,     "/c/a.mp4", 5_000, 1, DateTime.UtcNow, DateTime.UtcNow, 0));
        await cache.UpsertAsync(new SegmentCacheEntry(cached.ContentHash,    "/c/b.mp4", 5_000, 1, DateTime.UtcNow, DateTime.UtcNow, 0));
        await cache.UpsertAsync(new SegmentCacheEntry(unchanged.ContentHash, "/c/c.mp4", 5_000, 1, DateTime.UtcNow, DateTime.UtcNow, 0));

        var plan = new IncrementalRenderPlan(
            JobId:               Guid.NewGuid(),
            OldSnapshotId:       Guid.NewGuid(),
            NewSnapshotId:       Guid.NewGuid(),
            DirtySegments:       new[] { dirty },
            CachedSegments:      new[] { cached },
            UnchangedSegments:   new[] { unchanged },
            SceneConcatOrder:    new[] { 1, 2, 3 },
            EstimatedWallTimeMs: 0,
            PlannedAtUtc:        DateTime.UtcNow);

        var hits = await plan.ResolveCachedPathsAsync(cache);

        hits.Should().HaveCount(1);
        hits.Should().ContainKey(cached.ContentHash).WhoseValue.Should().Be("/c/b.mp4");
        hits.Should().NotContainKey(dirty.ContentHash);
        hits.Should().NotContainKey(unchanged.ContentHash);
    }

    [Fact]
    public async Task ResolveCachedPathsAsync_EvictionRace_DropsTheEvictedHashSilently()
    {
        // The renderer flagged seg2 as cached at Plan time, but between Plan
        // and Resolve the cache evicted it. Resolver must NOT throw — it
        // simply omits the hash from the result. Caller detects the missing
        // key and re-renders.
        var seg1 = Seg(1, 0,     5_000,  new string('a', 64));
        var seg2 = Seg(2, 5_000, 10_000, new string('b', 64)); // will evict
        var cache = new InMemorySegmentCacheStore();
        await cache.UpsertAsync(new SegmentCacheEntry(seg1.ContentHash, "/c/a.mp4", 5_000, 1, DateTime.UtcNow, DateTime.UtcNow, 0));
        // seg2 deliberately NOT in cache → simulates eviction race.

        var plan = new IncrementalRenderPlan(
            JobId: Guid.NewGuid(), OldSnapshotId: Guid.Empty, NewSnapshotId: Guid.NewGuid(),
            DirtySegments: Array.Empty<IrSegment>(),
            CachedSegments: new[] { seg1, seg2 },
            UnchangedSegments: Array.Empty<IrSegment>(),
            SceneConcatOrder: new[] { 1, 2 }, EstimatedWallTimeMs: 0, PlannedAtUtc: DateTime.UtcNow);

        var hits = await plan.ResolveCachedPathsAsync(cache);

        hits.Should().HaveCount(1);
        hits.Should().ContainKey(seg1.ContentHash);
        hits.Should().NotContainKey(seg2.ContentHash);   // evicted → silently dropped
    }

    [Fact]
    public async Task ResolveCachedPathsAsync_DuplicateCachedHashes_DedupedToSingleQuery()
    {
        // A buggy renderer could flag the same hash twice. Resolver must dedup
        // (defensive) and return one entry — does not throw on key collision.
        var seg = Seg(1, 0, 5_000, new string('a', 64));
        var cache = new InMemorySegmentCacheStore();
        await cache.UpsertAsync(new SegmentCacheEntry(seg.ContentHash, "/c/a.mp4", 5_000, 1, DateTime.UtcNow, DateTime.UtcNow, 0));

        var plan = new IncrementalRenderPlan(
            JobId: Guid.NewGuid(), OldSnapshotId: Guid.Empty, NewSnapshotId: Guid.NewGuid(),
            DirtySegments: Array.Empty<IrSegment>(),
            CachedSegments: new[] { seg, seg },           // ← same hash twice
            UnchangedSegments: Array.Empty<IrSegment>(),
            SceneConcatOrder: new[] { 1 }, EstimatedWallTimeMs: 0, PlannedAtUtc: DateTime.UtcNow);

        var hits = await plan.ResolveCachedPathsAsync(cache);

        hits.Should().HaveCount(1);
    }

    [Fact]
    public async Task ResolveCachedPathsAsync_PreservesContentHash_ByteForByte()
    {
        // The 64-char hex hash is the cache lookup key — any drift breaks the
        // contract with Sha256SegmentHasher's output format.
        var hash = new string('d', 64);
        var seg = Seg(1, 0, 5_000, hash);
        var cache = new InMemorySegmentCacheStore();
        await cache.UpsertAsync(new SegmentCacheEntry(hash, "/c/d.mp4", 5_000, 1, DateTime.UtcNow, DateTime.UtcNow, 0));

        var plan = new IncrementalRenderPlan(
            JobId: Guid.NewGuid(), OldSnapshotId: Guid.Empty, NewSnapshotId: Guid.NewGuid(),
            DirtySegments: Array.Empty<IrSegment>(),
            CachedSegments: new[] { seg },
            UnchangedSegments: Array.Empty<IrSegment>(),
            SceneConcatOrder: new[] { 1 }, EstimatedWallTimeMs: 0, PlannedAtUtc: DateTime.UtcNow);

        var hits = await plan.ResolveCachedPathsAsync(cache);

        hits.Keys.Single().Should().Be(hash);                 // byte-for-byte
        hits.Keys.Single().Should().HaveLength(64);
        hits.Keys.Single().Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public async Task ToProjectedIrAsync_ProducesRendererReadyIr_WithSegmentsAndCacheHitsFused()
    {
        // End-to-end: VL.1 schema (Segments) + VL.1.bridge (projection +
        // overlay) + VL.2 (plan tiering) fused in one awaited call.
        var dirty  = Seg(1, 0,     5_000,  new string('a', 64));
        var cached = Seg(2, 5_000, 10_000, new string('b', 64));

        var cache = new InMemorySegmentCacheStore();
        await cache.UpsertAsync(new SegmentCacheEntry(cached.ContentHash, "/c/b.mp4", 5_000, 1, DateTime.UtcNow, DateTime.UtcNow, 0));

        var set = new IrSegmentSet(
            JobId: Guid.NewGuid(), SnapshotId: Guid.NewGuid(), IrVersion: "1.0",
            TotalDurationMs: 10_000,
            Segments: new[] { dirty, cached },
            SegmentedAtUtc: DateTime.UtcNow);

        var plan = new IncrementalRenderPlan(
            JobId: set.JobId, OldSnapshotId: Guid.Empty, NewSnapshotId: set.SnapshotId,
            DirtySegments: new[] { dirty },
            CachedSegments: new[] { cached },
            UnchangedSegments: Array.Empty<IrSegment>(),
            SceneConcatOrder: new[] { 1, 2 }, EstimatedWallTimeMs: 0, PlannedAtUtc: DateTime.UtcNow);

        var projected = await plan.ToProjectedIrAsync(MinimalIr(), set, cache);

        projected.Segments.Should().NotBeNull().And.HaveCount(2);
        projected.Segments![0].ContentHash.Should().Be(dirty.ContentHash);
        projected.Segments![0].CachedMp4Path.Should().BeNull("dirty tier has no cached path");
        projected.Segments![1].ContentHash.Should().Be(cached.ContentHash);
        projected.Segments![1].CachedMp4Path.Should().Be("/c/b.mp4");
    }

    [Fact]
    public async Task ToProjectedIrAsync_EvictionRace_LeavesCachedMp4PathNull_ForEvictedSegment()
    {
        // Same eviction-race scenario but going through the fused API. Locks
        // that the graceful-degrade contract holds end-to-end, not just on
        // the resolve hop.
        var cached = Seg(1, 0, 5_000, new string('a', 64));
        var cache = new InMemorySegmentCacheStore();   // empty — evicted

        var set = new IrSegmentSet(
            Guid.NewGuid(), Guid.NewGuid(), "1.0", 5_000,
            new[] { cached }, DateTime.UtcNow);

        var plan = new IncrementalRenderPlan(
            JobId: set.JobId, OldSnapshotId: Guid.Empty, NewSnapshotId: set.SnapshotId,
            DirtySegments: Array.Empty<IrSegment>(),
            CachedSegments: new[] { cached },
            UnchangedSegments: Array.Empty<IrSegment>(),
            SceneConcatOrder: new[] { 1 }, EstimatedWallTimeMs: 0, PlannedAtUtc: DateTime.UtcNow);

        var projected = await plan.ToProjectedIrAsync(MinimalIr(), set, cache);

        projected.Segments![0].CachedMp4Path.Should().BeNull(
            "the cache evicted the entry between Plan and Resolve — graceful degrade");
    }

    [Fact]
    public async Task ToProjectedIrAsync_EmptyPlan_NoCachedSegments_ReturnsIrWithSegmentsButNoCachedPaths()
    {
        var dirty = Seg(1, 0, 5_000, new string('a', 64));
        var cache = new InMemorySegmentCacheStore();

        var set = new IrSegmentSet(
            Guid.NewGuid(), Guid.NewGuid(), "1.0", 5_000,
            new[] { dirty }, DateTime.UtcNow);

        var plan = new IncrementalRenderPlan(
            JobId: set.JobId, OldSnapshotId: Guid.Empty, NewSnapshotId: set.SnapshotId,
            DirtySegments: new[] { dirty },
            CachedSegments: Array.Empty<IrSegment>(),     // ← no cache tier at all
            UnchangedSegments: Array.Empty<IrSegment>(),
            SceneConcatOrder: new[] { 1 }, EstimatedWallTimeMs: 0, PlannedAtUtc: DateTime.UtcNow);

        var projected = await plan.ToProjectedIrAsync(MinimalIr(), set, cache);

        projected.Segments!.Should().HaveCount(1);
        projected.Segments![0].CachedMp4Path.Should().BeNull();
    }
}
