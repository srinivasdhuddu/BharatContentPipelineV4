// VL artefacts lint test — shape lock for Video Lab IR + cache + snapshot cold-start
// (sister of RenderQueueArtefactsLintTests). Closes COS-critique Gap #2 contract-side.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SharedLibrary.Contracts.VideoLab.V1;
using SharedLibrary.Contracts._Catalog;
using SharedLibrary.Intelligence.VideoLab;
using RenderIRDoc = SharedLibrary.Models.World.RenderIR;
using SharedLibrary.Models.World;
using Xunit;

namespace IntegrationTests;

public class VideoLabArtefactsLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [Theory]
    [InlineData("src/SharedLibrary/Contracts/VideoLab/V1/TimelineSnapshotContracts.cs")]
    [InlineData("src/SharedLibrary/Intelligence/VideoLab/IVideoLab.cs")]
    [InlineData("src/SharedLibrary/Intelligence/VideoLab/Sha256SegmentHasher.cs")]
    [InlineData("src/SharedLibrary/Intelligence/VideoLab/SceneBoundedIrSegmenter.cs")]
    [InlineData("src/SharedLibrary/Intelligence/VideoLab/HeuristicIncrementalRenderer.cs")]
    [InlineData("src/SharedLibrary/Intelligence/VideoLab/InMemorySegmentCacheStore.cs")]
    [InlineData("src/SharedLibrary/Intelligence/VideoLab/InMemoryTimelineSnapshotStore.cs")]
    public void RequiredFile_Exists(string relativePath)
    {
        var full = Path.Combine(RepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Required VL file missing: {relativePath}");
    }

    [Fact]
    public void Hasher_IsDeterministic_AcrossInvocations()
    {
        var hasher = new Sha256SegmentHasher();
        var ir = MakeIr();

        var h1 = hasher.Hash(ir, ["in_0001"], [0], []);
        var h2 = hasher.Hash(ir, ["in_0001"], [0], []);

        Assert.Equal(h1, h2);
        Assert.Equal(64, h1.Length); // SHA-256 hex
    }

    [Fact]
    public void Hasher_DifferentInputs_ProduceDifferentHashes()
    {
        var hasher = new Sha256SegmentHasher();
        var ir = MakeIr();

        var h1 = hasher.Hash(ir, ["in_0001"], [0], []);
        var h2 = hasher.Hash(ir, ["in_0002"], [0], []);

        Assert.NotEqual(h1, h2);
    }

    [Fact]
    public void Segmenter_OneSegmentPerSceneBoundary()
    {
        var hasher = new Sha256SegmentHasher();
        var seg = new SceneBoundedIrSegmenter(hasher);
        var ir = MakeIr();

        var boundaries = new[]
        {
            new SceneBoundary(1, 0, 5_000),
            new SceneBoundary(2, 5_000, 10_000),
            new SceneBoundary(3, 10_000, 15_000),
        };

        var set = seg.Segment(Guid.NewGuid(), Guid.NewGuid(), ir, boundaries);

        Assert.Equal(3, set.Segments.Count);
        Assert.Equal(15_000, set.TotalDurationMs);
        Assert.All(set.Segments, s => Assert.Equal(64, s.ContentHash.Length));
    }

    [Fact]
    public async Task IncrementalRenderer_FirstRun_AllDirty()
    {
        var renderer = new HeuristicIncrementalRenderer(cache: null);
        var hasher = new Sha256SegmentHasher();
        var seg = new SceneBoundedIrSegmenter(hasher);
        var ir = MakeIr();
        var boundaries = new[] { new SceneBoundary(1, 0, 5_000), new SceneBoundary(2, 5_000, 10_000) };
        var newSet = seg.Segment(Guid.NewGuid(), Guid.NewGuid(), ir, boundaries);

        var plan = await renderer.PlanAsync(oldSet: null, newSet: newSet);

        Assert.Equal(2, plan.DirtySegments.Count);
        Assert.Empty(plan.UnchangedSegments);
        Assert.Empty(plan.CachedSegments);
        Assert.True(plan.EstimatedWallTimeMs > 0);
    }

    [Fact]
    public async Task IncrementalRenderer_IdenticalReplay_AllUnchanged()
    {
        var renderer = new HeuristicIncrementalRenderer(cache: null);
        var hasher = new Sha256SegmentHasher();
        var seg = new SceneBoundedIrSegmenter(hasher);
        var ir = MakeIr();
        var boundaries = new[] { new SceneBoundary(1, 0, 5_000), new SceneBoundary(2, 5_000, 10_000) };

        var setA = seg.Segment(Guid.NewGuid(), Guid.NewGuid(), ir, boundaries);
        var setB = seg.Segment(setA.JobId, Guid.NewGuid(), ir, boundaries);

        var plan = await renderer.PlanAsync(oldSet: setA, newSet: setB);

        Assert.Empty(plan.DirtySegments);
        Assert.Equal(2, plan.UnchangedSegments.Count);
    }

    [Fact]
    public async Task IncrementalRenderer_CacheHit_RoutesViaCachedTier()
    {
        var hasher = new Sha256SegmentHasher();
        var seg = new SceneBoundedIrSegmenter(hasher);
        var ir = MakeIr();
        var boundaries = new[] { new SceneBoundary(1, 0, 5_000) };
        var newSet = seg.Segment(Guid.NewGuid(), Guid.NewGuid(), ir, boundaries);
        var hash = newSet.Segments[0].ContentHash;

        var cache = new InMemorySegmentCacheStore();
        await cache.UpsertAsync(new SegmentCacheEntry(hash, "/cache/ab.mp4", 5_000, 1024, DateTime.UtcNow, DateTime.UtcNow, 0));

        var renderer = new HeuristicIncrementalRenderer(cache);
        var plan = await renderer.PlanAsync(oldSet: null, newSet: newSet);

        Assert.Empty(plan.DirtySegments);
        Assert.Single(plan.CachedSegments);
    }

    [Fact]
    public async Task SnapshotStore_AppendOnly_RetrievesByJob()
    {
        var store = new InMemoryTimelineSnapshotStore();
        var jobId = Guid.NewGuid();
        var s1 = new TimelineSnapshot(Guid.NewGuid(), jobId, null, "alice", "first save", "{}", DateTime.UtcNow);
        await store.InsertAsync(s1);
        var s2 = new TimelineSnapshot(Guid.NewGuid(), jobId, s1.SnapshotId, "alice", "trim scene 4", "{}", DateTime.UtcNow.AddSeconds(1));
        await store.InsertAsync(s2);

        var rows = await store.ListByJobAsync(jobId);
        Assert.Equal(2, rows.Count);
        Assert.Equal(s1.SnapshotId, rows[0].SnapshotId);
        Assert.Equal(s2.ParentSnapshotId, rows[0].SnapshotId);
    }

    [Fact]
    public void MessageCatalog_HasTimelineSnapshotCreatedEntry()
    {
        var entry = MessageCatalog.Entries.FirstOrDefault(e => e.Payload == typeof(TimelineSnapshotCreatedEvent));
        Assert.NotNull(entry);
        Assert.Equal("VideoLabService", entry!.Producer);
        Assert.Equal("videolab.timeline.snapshot.created", entry.RoutingKey);
    }

    [Fact]
    public void MessageCatalog_HasVideoLabFinalizedEntry()
    {
        var entry = MessageCatalog.Entries.FirstOrDefault(e => e.Payload == typeof(VideoLabFinalizedEvent));
        Assert.NotNull(entry);
        Assert.Equal("videolab.publish.finalized", entry!.RoutingKey);
        Assert.Contains("YouTubeService", entry.Consumers);
    }

    // ─── helpers ───────────────────────────────────────────────────────────

    private static RenderIRDoc MakeIr() => new(
        Version: "1.0",
        Inputs:
        [
            new RenderInput("in_0001", "image", "/m/scene1.png", "hash-a"),
            new RenderInput("in_0002", "image", "/m/scene2.png", "hash-b"),
        ],
        Layers:
        [
            new RenderLayer(0, "in_0001", new Dictionary<string, string>
            {
                ["lane"] = "1", ["startMs"] = "0", ["durMs"] = "5000",
                ["action"] = "kenburns", ["easing"] = "linear", ["parallax"] = "0", ["anchor"] = "center"
            }),
            new RenderLayer(1, "in_0002", new Dictionary<string, string>
            {
                ["lane"] = "1", ["startMs"] = "5000", ["durMs"] = "5000",
                ["action"] = "kenburns", ["easing"] = "linear", ["parallax"] = "0", ["anchor"] = "center"
            }),
            new RenderLayer(2, "in_0001", new Dictionary<string, string>
            {
                ["lane"] = "3", ["startMs"] = "10000", ["durMs"] = "5000",
                ["action"] = "kenburns", ["easing"] = "linear", ["parallax"] = "0", ["anchor"] = "center"
            }),
        ],
        Filters: [],
        Audio: new RenderAudioGraph([], [], null),
        Output: new RenderOutput(1920, 1080, 30, "h264", "mp4"));
}
