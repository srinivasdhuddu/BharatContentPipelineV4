// VL.cog.feedback — Innovation 4.4 test pack: Failure Memory.
//
// Locks the contract for RenderFailureClassifier (string sniffer) +
// the journal's per-engine EngineFailurePattern projection. Pure tests —
// no DB, no orchestrator — same shape as the Phase E journal tests.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class RenderFailureMemoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static JobOutcomeRecord Failed(
        string engineId,
        RenderFailureReason reason,
        DateTimeOffset? at = null,
        UserRenderIntent intent = UserRenderIntent.Parallax2_5D) =>
        new(
            JobId: Guid.NewGuid(),
            Intent: intent,
            FinalStage: JobLifecycleStage.AssetsInFlight,
            Succeeded: false,
            PredictedEtaMs: 60_000,
            ActualWallTimeMs: 90_000,
            TotalSceneCount: 3,
            BlenderSceneCount: 0,
            FallbackSceneCount: 0,
            ReuseCount: 0,
            RegenerateCount: 0,
            TotalAssetSlots: 3,
            EnginesUsed: new[] { engineId },
            EnginesFailed: new[] { engineId },
            CompletedAtUtc: at ?? Now,
            FailureReason: reason);

    private static JobOutcomeRecord Succeeded(string engineId) =>
        new(
            JobId: Guid.NewGuid(),
            Intent: UserRenderIntent.Parallax2_5D,
            FinalStage: JobLifecycleStage.ExportReady,
            Succeeded: true,
            PredictedEtaMs: 60_000,
            ActualWallTimeMs: 55_000,
            TotalSceneCount: 3,
            BlenderSceneCount: 0,
            FallbackSceneCount: 0,
            ReuseCount: 0,
            RegenerateCount: 0,
            TotalAssetSlots: 3,
            EnginesUsed: new[] { engineId },
            EnginesFailed: Array.Empty<string>(),
            CompletedAtUtc: Now);

    // ─── 1. Classifier — exhaustive happy paths ──────────────────────────

    [Theory]
    [InlineData(null, RenderFailureReason.Unknown)]
    [InlineData("", RenderFailureReason.Unknown)]
    [InlineData("   ", RenderFailureReason.Unknown)]
    [InlineData("Sarvam returned 429: voice quota exceeded", RenderFailureReason.VoiceQuota)]
    [InlineData("blender: out of memory while rendering frame", RenderFailureReason.BlenderOom)]
    [InlineData("Process killed (signal 9)", RenderFailureReason.BlenderOom)]
    [InlineData("ffmpeg: unknown codec libx265", RenderFailureReason.FfmpegCodec)]
    [InlineData("ffmpeg: unsupported pix_fmt yuv420p10le", RenderFailureReason.FfmpegCodec)]
    [InlineData("Render timeout: 600s wall clock exceeded", RenderFailureReason.RenderTimeout)]
    [InlineData("connection reset by peer", RenderFailureReason.NetworkTimeout)]
    [InlineData("Asset slot bg-1 not found in storage", RenderFailureReason.AssetMissing)]
    [InlineData("disk full on /tmp/render", RenderFailureReason.StorageFailure)]
    [InlineData("blob upload failed: 503", RenderFailureReason.StorageFailure)]
    [InlineData("validation failed: scene count = 0", RenderFailureReason.InvalidInput)]
    [InlineData("worker died with exit code 137", RenderFailureReason.WorkerCrash)]
    [InlineData("SIGSEGV in worker process", RenderFailureReason.WorkerCrash)]
    [InlineData("some completely random text with no signal", RenderFailureReason.Unknown)]
    public void Classify_MapsKnownPatternsCorrectly(string? input, RenderFailureReason expected)
    {
        RenderFailureClassifier.Classify(input).Should().Be(expected);
    }

    // ─── 2. Classifier is case-insensitive ───────────────────────────────

    [Fact]
    public void Classify_IsCaseInsensitive()
    {
        RenderFailureClassifier.Classify("BLENDER: OUT OF MEMORY")
            .Should().Be(RenderFailureReason.BlenderOom);
        RenderFailureClassifier.Classify("Sarvam Quota Exceeded")
            .Should().Be(RenderFailureReason.VoiceQuota);
    }

    // ─── 3. Journal projects FailurePatterns when failed records exist ───

    [Fact]
    public void Project_BuildsPerEngineFailurePattern()
    {
        var records = new[]
        {
            Failed("blender-worker", RenderFailureReason.BlenderOom),
            Failed("blender-worker", RenderFailureReason.BlenderOom),
            Failed("blender-worker", RenderFailureReason.RenderTimeout),
            Failed("ffmpeg-cinematic", RenderFailureReason.FfmpegCodec),
            Failed("ffmpeg-cinematic", RenderFailureReason.NetworkTimeout),
            Succeeded("ffmpeg-cinematic"),
            Succeeded("ffmpeg-cinematic"),
        };

        var priors = RenderOutcomeJournal.Project(records, Now);

        priors.FailurePatterns.Should().NotBeNull();
        priors.FailurePatterns!.Should().HaveCount(2);

        var blender = priors.FailurePatterns!.Single(p => p.EngineId == "blender-worker");
        blender.TotalFailureCount.Should().Be(3);
        blender.DominantReason.Should().Be(RenderFailureReason.BlenderOom);
        blender.CountsByReason[RenderFailureReason.BlenderOom].Should().Be(2);
        blender.CountsByReason[RenderFailureReason.RenderTimeout].Should().Be(1);

        var ffmpeg = priors.FailurePatterns!.Single(p => p.EngineId == "ffmpeg-cinematic");
        ffmpeg.TotalFailureCount.Should().Be(2);
        ffmpeg.CountsByReason.Should().ContainKey(RenderFailureReason.FfmpegCodec);
        ffmpeg.CountsByReason.Should().ContainKey(RenderFailureReason.NetworkTimeout);
    }

    // ─── 4. Successful jobs do NOT contribute to failure patterns ────────

    [Fact]
    public void Project_IgnoresSuccessfulRecords()
    {
        var records = new[]
        {
            Succeeded("ffmpeg-cinematic"),
            Succeeded("ffmpeg-cinematic"),
            Succeeded("ffmpeg-cinematic"),
        };

        var priors = RenderOutcomeJournal.Project(records, Now);

        priors.FailurePatterns.Should().BeEmpty();
    }

    // ─── 5. Empty history → empty patterns (and no NRE) ──────────────────

    [Fact]
    public void Project_EmptyHistory_ProducesEmptyPatterns()
    {
        var priors = RenderOutcomeJournal.Project(Array.Empty<JobOutcomeRecord>(), Now);

        priors.FailurePatterns.Should().NotBeNull();
        priors.FailurePatterns!.Should().BeEmpty();
    }

    // ─── 6. Lookback applies to FailurePatterns too ─────────────────────

    [Fact]
    public void Project_LookbackFiltersFailurePatterns()
    {
        var inWindow = Failed("blender-worker", RenderFailureReason.BlenderOom, at: Now.AddDays(-1));
        var outOfWindow = Failed("blender-worker", RenderFailureReason.NetworkTimeout, at: Now.AddDays(-60));

        var priors = RenderOutcomeJournal.Project(
            new[] { inWindow, outOfWindow }, Now, lookback: TimeSpan.FromDays(30));

        var blender = priors.FailurePatterns!.Single();
        blender.TotalFailureCount.Should().Be(1);
        blender.DominantReason.Should().Be(RenderFailureReason.BlenderOom);
        blender.CountsByReason.Should().NotContainKey(RenderFailureReason.NetworkTimeout);
    }

    // ─── 7. Dominant reason resolution — most counts wins, enum order tiebreak ─

    [Fact]
    public void Project_DominantReason_IsHighestCount_WithEnumOrderTiebreak()
    {
        // Two reasons tied at count=2 each. Enum order: AssetMissing(1) < BlenderOom(2)
        // → AssetMissing wins the tie-break.
        var records = new[]
        {
            Failed("blender-worker", RenderFailureReason.AssetMissing),
            Failed("blender-worker", RenderFailureReason.AssetMissing),
            Failed("blender-worker", RenderFailureReason.BlenderOom),
            Failed("blender-worker", RenderFailureReason.BlenderOom),
        };

        var priors = RenderOutcomeJournal.Project(records, Now);

        var blender = priors.FailurePatterns!.Single();
        blender.TotalFailureCount.Should().Be(4);
        blender.DominantReason.Should().Be(RenderFailureReason.AssetMissing);
    }

    // ─── 8. Backwards-compat — Succeeded records default to Unknown ──────

    [Fact]
    public void JobOutcomeRecord_DefaultsFailureReasonToUnknown()
    {
        // Existing Phase H call sites construct JobOutcomeRecord without the
        // new param. This test pins that the default keeps the contract
        // backwards-compatible.
        var legacy = new JobOutcomeRecord(
            JobId: Guid.NewGuid(),
            Intent: UserRenderIntent.SlideshowFast,
            FinalStage: JobLifecycleStage.ExportReady,
            Succeeded: true,
            PredictedEtaMs: 0, ActualWallTimeMs: 0,
            TotalSceneCount: 0, BlenderSceneCount: 0, FallbackSceneCount: 0,
            ReuseCount: 0, RegenerateCount: 0, TotalAssetSlots: 0,
            EnginesUsed: Array.Empty<string>(),
            EnginesFailed: Array.Empty<string>(),
            CompletedAtUtc: Now);

        legacy.FailureReason.Should().Be(RenderFailureReason.Unknown);
    }

    // ─── 9. Wiring lint ──────────────────────────────────────────────────

    [Fact]
    public void Wiring_TypesLiveInSharedLibraryVideoLab()
    {
        typeof(RenderFailureReason).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderFailureClassifier).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(EngineFailurePattern).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");

        // Stable enum ordinals — DO NOT REORDER (they're persisted).
        ((int)RenderFailureReason.Unknown).Should().Be(0);
        ((int)RenderFailureReason.AssetMissing).Should().Be(1);
        ((int)RenderFailureReason.BlenderOom).Should().Be(2);
    }
}
