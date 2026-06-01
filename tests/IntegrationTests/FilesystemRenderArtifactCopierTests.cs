// VL.cog.shortcircuit.copy.fs.tests — Innovation 4.5c test pack.
//
// Locks the FilesystemRenderArtifactCopier contract:
//
//   1. Empty / equal source-and-target GUIDs throw.
//   2. Source job with no LanguageJobs → Empty result, AnyArtifactsCopied=false.
//   3. Target job with no LanguageJobs → Empty result.
//   4. Source row missing VideoFilePath → skipped, no copy attempt.
//   5. Source file missing on disk → skipped (warning), no DB write.
//   6. Target has no matching Language → that source language is skipped.
//   7. Happy path single language → file copied, target row stamped
//      with new VideoFilePath / VideoUrl, SaveChanges called.
//   8. Multi-language happy path → counts aggregated.
//   9. Result.AnyArtifactsCopied is true iff at least one copy succeeded.
//
// Uses EF Core InMemory provider + a real temp directory for File.Copy.

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Data;
using OrchestratorService.Services;
using SharedLibrary.Enums;
using SharedLibrary.Models.Database;

namespace IntegrationTests;

public sealed class FilesystemRenderArtifactCopierTests : IDisposable
{
    private readonly string _tempDir;

    public FilesystemRenderArtifactCopierTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "rac_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); }
        catch { /* best-effort */ }
    }

    // ─── 1. Input guards ────────────────────────────────────────────────

    [Fact]
    public async Task CopyAsync_EmptySourceJobId_Throws()
    {
        var (db, sut) = NewSut();
        await FluentActions.Invoking(() => sut.CopyAsync(Guid.Empty, Guid.NewGuid()))
            .Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task CopyAsync_EmptyTargetJobId_Throws()
    {
        var (db, sut) = NewSut();
        await FluentActions.Invoking(() => sut.CopyAsync(Guid.NewGuid(), Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task CopyAsync_SelfCopy_Throws()
    {
        var (db, sut) = NewSut();
        var id = Guid.NewGuid();
        await FluentActions.Invoking(() => sut.CopyAsync(id, id))
            .Should().ThrowAsync<ArgumentException>();
    }

    // ─── 2. Source has no LanguageJobs ───────────────────────────────────

    [Fact]
    public async Task CopyAsync_SourceWithoutLanguageJobs_ReturnsEmpty()
    {
        var (db, sut) = NewSut();
        var result = await sut.CopyAsync(Guid.NewGuid(), Guid.NewGuid());
        result.Should().BeSameAs(RenderArtifactCopyResult.Empty);
        result.AnyArtifactsCopied.Should().BeFalse();
    }

    // ─── 3. Target has no LanguageJobs ───────────────────────────────────

    [Fact]
    public async Task CopyAsync_TargetWithoutLanguageJobs_ReturnsEmpty()
    {
        var (db, sut) = NewSut();
        var sourceJobId = Guid.NewGuid();
        var targetJobId = Guid.NewGuid();
        SeedSource(db, sourceJobId, Language.Hindi, videoPath: CreateTempMp4("source.mp4"));

        var result = await sut.CopyAsync(sourceJobId, targetJobId);

        result.AnyArtifactsCopied.Should().BeFalse();
        result.LanguagesCopied.Should().Be(0);
    }

    // ─── 4. Source output without VideoFilePath ─────────────────────────

    [Fact]
    public async Task CopyAsync_SourceOutputWithoutVideoPath_SkipsLanguage()
    {
        var (db, sut) = NewSut();
        var sourceJobId = Guid.NewGuid();
        var targetJobId = Guid.NewGuid();
        SeedSource(db, sourceJobId, Language.Hindi, videoPath: null);
        SeedTarget(db, targetJobId, Language.Hindi);

        var result = await sut.CopyAsync(sourceJobId, targetJobId);

        result.LanguagesCopied.Should().Be(0);
        result.AnyArtifactsCopied.Should().BeFalse();
    }

    // ─── 5. Source file missing on disk ─────────────────────────────────

    [Fact]
    public async Task CopyAsync_SourceFileMissingOnDisk_SkipsAndReturnsFalse()
    {
        var (db, sut) = NewSut();
        var sourceJobId = Guid.NewGuid();
        var targetJobId = Guid.NewGuid();
        var ghostPath = Path.Combine(_tempDir, "does_not_exist.mp4");
        SeedSource(db, sourceJobId, Language.Hindi, videoPath: ghostPath);
        SeedTarget(db, targetJobId, Language.Hindi);

        var result = await sut.CopyAsync(sourceJobId, targetJobId);

        result.AnyArtifactsCopied.Should().BeFalse();
        File.Exists(ghostPath).Should().BeFalse();
    }

    // ─── 6. Target has no matching language ─────────────────────────────

    [Fact]
    public async Task CopyAsync_TargetWithoutMatchingLanguage_SkipsLanguage()
    {
        var (db, sut) = NewSut();
        var sourceJobId = Guid.NewGuid();
        var targetJobId = Guid.NewGuid();
        SeedSource(db, sourceJobId, Language.Hindi, videoPath: CreateTempMp4("h.mp4"));
        SeedTarget(db, targetJobId, Language.Tamil);

        var result = await sut.CopyAsync(sourceJobId, targetJobId);

        result.AnyArtifactsCopied.Should().BeFalse();
        result.LanguagesCopied.Should().Be(0);
    }

    // ─── 7. Happy path — single language ────────────────────────────────

    [Fact]
    public async Task CopyAsync_HappyPath_CopiesFileAndStampsTargetOutput()
    {
        var (db, sut) = NewSut();
        var sourceJobId = Guid.NewGuid();
        var targetJobId = Guid.NewGuid();
        var sourcePath = CreateTempMp4("source.mp4", payload: "hello-mp4");
        SeedSource(db, sourceJobId, Language.Hindi, videoPath: sourcePath,
            duration: 42.5, resolution: "1920x1080", sizeBytes: 9);
        SeedTarget(db, targetJobId, Language.Hindi);

        var result = await sut.CopyAsync(sourceJobId, targetJobId);

        result.AnyArtifactsCopied.Should().BeTrue();
        result.LanguagesCopied.Should().Be(1);
        result.TotalBytesCopied.Should().BeGreaterThan(0);
        result.LanguagesMissing.Should().Be(0);
        result.IsCompleteCoverage.Should().BeTrue();

        var expectedTargetPath = Path.Combine(_tempDir, $"{targetJobId}_{Language.Hindi}.mp4");
        File.Exists(expectedTargetPath).Should().BeTrue();

        var targetOutput = await db.LanguageJobOutputs
            .FirstAsync(o => o.LanguageJob!.JobId == targetJobId && o.IsActive);
        targetOutput.VideoFilePath.Should().Be(expectedTargetPath);
        targetOutput.VideoUrl.Should().Be($"/api/media/render/{targetJobId}_{Language.Hindi}.mp4");
        targetOutput.VideoDurationSeconds.Should().Be(42.5);
        targetOutput.VideoResolution.Should().Be("1920x1080");
        targetOutput.VideoFileSizeBytes.Should().Be(9);
    }

    // ─── 8. Multi-language aggregation ──────────────────────────────────

    [Fact]
    public async Task CopyAsync_MultiLanguage_AggregatesCounts()
    {
        var (db, sut) = NewSut();
        var sourceJobId = Guid.NewGuid();
        var targetJobId = Guid.NewGuid();

        SeedSource(db, sourceJobId, Language.Hindi, videoPath: CreateTempMp4("h.mp4", "hindi"));
        SeedSource(db, sourceJobId, Language.Tamil, videoPath: CreateTempMp4("t.mp4", "tamil-payload"));
        SeedTarget(db, targetJobId, Language.Hindi);
        SeedTarget(db, targetJobId, Language.Tamil);

        var result = await sut.CopyAsync(sourceJobId, targetJobId);

        result.LanguagesCopied.Should().Be(2);
        result.AnyArtifactsCopied.Should().BeTrue();
        result.TotalBytesCopied.Should().BeGreaterThan(0);
        result.LanguagesMissing.Should().Be(0);
        result.IsCompleteCoverage.Should().BeTrue();
    }

    // ─── 9. Innovation 4.5d — partial coverage detection ────────────────

    [Fact]
    public async Task CopyAsync_TargetHasMoreLanguagesThanSource_ReportsPartialCoverage()
    {
        var (db, sut) = NewSut();
        var sourceJobId = Guid.NewGuid();
        var targetJobId = Guid.NewGuid();
        // Source has only Hindi.
        SeedSource(db, sourceJobId, Language.Hindi, videoPath: CreateTempMp4("h.mp4"));
        // Target wants Hindi + Tamil.
        SeedTarget(db, targetJobId, Language.Hindi);
        SeedTarget(db, targetJobId, Language.Tamil);

        var result = await sut.CopyAsync(sourceJobId, targetJobId);

        result.LanguagesCopied.Should().Be(1);
        result.AnyArtifactsCopied.Should().BeTrue();
        result.LanguagesMissing.Should().Be(1);
        result.IsCompleteCoverage.Should().BeFalse();
    }

    [Fact]
    public async Task CopyAsync_NoMatchingLanguages_ReportsZeroCopiesAndIncompleteCoverage()
    {
        var (db, sut) = NewSut();
        var sourceJobId = Guid.NewGuid();
        var targetJobId = Guid.NewGuid();
        SeedSource(db, sourceJobId, Language.Hindi, videoPath: CreateTempMp4("h.mp4"));
        SeedTarget(db, targetJobId, Language.Tamil);

        var result = await sut.CopyAsync(sourceJobId, targetJobId);

        result.LanguagesCopied.Should().Be(0);
        result.LanguagesMissing.Should().Be(1);
        result.IsCompleteCoverage.Should().BeFalse();
        result.AnyArtifactsCopied.Should().BeFalse();
    }

    // ─── helpers ─────────────────────────────────────────────────────────

    private (PipelineDbContext db, FilesystemRenderArtifactCopier sut) NewSut()
    {
        var opts = new DbContextOptionsBuilder<PipelineDbContext>()
            .UseInMemoryDatabase("rac_" + Guid.NewGuid())
            .Options;
        var db = new PipelineDbContext(opts);
        var sut = new FilesystemRenderArtifactCopier(
            db, NullLogger<FilesystemRenderArtifactCopier>.Instance);
        return (db, sut);
    }

    private string CreateTempMp4(string name, string payload = "x")
    {
        var path = Path.Combine(_tempDir, name);
        File.WriteAllText(path, payload);
        return path;
    }

    private static void SeedSource(
        PipelineDbContext db,
        Guid jobId,
        Language language,
        string? videoPath,
        double? duration = 30.0,
        string? resolution = "1280x720",
        long? sizeBytes = null)
    {
        var lang = new LanguageJobEntity { Id = Guid.NewGuid(), JobId = jobId, Language = language };
        var output = new LanguageJobOutputEntity
        {
            Id = Guid.NewGuid(),
            LanguageJobId = lang.Id,
            IsActive = true,
            VideoFilePath = videoPath,
            VideoDurationSeconds = duration,
            VideoResolution = resolution,
            VideoFileSizeBytes = sizeBytes,
        };
        db.LanguageJobs.Add(lang);
        db.LanguageJobOutputs.Add(output);
        db.SaveChanges();
    }

    private static void SeedTarget(PipelineDbContext db, Guid jobId, Language language)
    {
        var lang = new LanguageJobEntity { Id = Guid.NewGuid(), JobId = jobId, Language = language };
        var output = new LanguageJobOutputEntity
        {
            Id = Guid.NewGuid(),
            LanguageJobId = lang.Id,
            IsActive = true,
            VideoFilePath = null,
            VideoUrl = null,
        };
        db.LanguageJobs.Add(lang);
        db.LanguageJobOutputs.Add(output);
        db.SaveChanges();
    }
}
