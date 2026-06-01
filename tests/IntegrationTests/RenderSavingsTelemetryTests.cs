// VL.cog.savings.tests — Innovation 4.6 test pack: savings telemetry dashboard.
//
// Locks the EfRenderSavingsTelemetry contract:
//
//   1. Empty cache → Empty summary (0 entries, 0 hits, 0 ms, "0s").
//   2. FormatHumanReadable: 0/seconds/minutes/hours/negative shapes.
//   3. Total savings = SUM(ActualWallTimeMs * HitCount) across all rows
//      (HitCount=0 rows contribute zero, not skipped from totals).
//   4. Top-N reused: ordered by EstimatedSavingsMs DESC, HitCount=0 rows
//      EXCLUDED, count clamped to [1, 100].
//   5. Per-intent breakdown: groups by Intent, sums entries / hits /
//      savings, ordered by total savings DESC.
//   6. ComputedAtUtc is populated and roughly current.
//   7. Wiring lint: namespace + record/interface live in Services.

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Services;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class RenderSavingsTelemetryTests
{
    // ─── 1. Empty cache → Empty summary ─────────────────────────────────

    [Fact]
    public async Task GetSummaryAsync_EmptyCache_ReturnsEmptySummary()
    {
        var (db, sut) = NewSut();

        var summary = await sut.GetSummaryAsync();

        summary.TotalEntries.Should().Be(0);
        summary.TotalHits.Should().Be(0);
        summary.EstimatedTotalSavingsMs.Should().Be(0);
        summary.EstimatedTotalSavingsHumanReadable.Should().Be("0s");
        summary.TopReused.Should().BeEmpty();
        summary.ByIntent.Should().BeEmpty();
    }

    // ─── 2. FormatHumanReadable — pure ──────────────────────────────────

    [Theory]
    [InlineData(0L,           "0s")]
    [InlineData(-500L,        "0s")]
    [InlineData(500L,         "0s")]   // sub-second clamps to 0
    [InlineData(1_000L,       "1s")]
    [InlineData(59_000L,      "59s")]
    [InlineData(60_000L,      "1m 0s")]
    [InlineData(3_599_000L,   "59m 59s")]
    [InlineData(3_600_000L,   "1h 0m 0s")]
    [InlineData(4_312_500L,   "1h 11m 52s")]
    public void FormatHumanReadable_Cases(long ms, string expected)
    {
        RenderSavingsSummary.FormatHumanReadable(ms).Should().Be(expected);
    }

    // ─── 3. Total savings sums correctly across mixed rows ──────────────

    [Fact]
    public async Task GetSummaryAsync_TotalSavings_SumsActualWallTimeTimesHitCount()
    {
        var (db, sut) = NewSut();
        SeedRow(db, "fp1", 60_000, hitCount: 3, intent: UserRenderIntent.Parallax2_5D);   // 180_000
        SeedRow(db, "fp2", 30_000, hitCount: 0, intent: UserRenderIntent.Parallax2_5D);   // 0
        SeedRow(db, "fp3", 45_000, hitCount: 2, intent: UserRenderIntent.NewsExplainer);     // 90_000
        // Total: 270_000 ms = 4m 30s

        var summary = await sut.GetSummaryAsync();

        summary.TotalEntries.Should().Be(3);
        summary.TotalHits.Should().Be(5);
        summary.EstimatedTotalSavingsMs.Should().Be(270_000);
        summary.EstimatedTotalSavingsHumanReadable.Should().Be("4m 30s");
    }

    // ─── 4. Top-N reused: ordered by savings, zero-hit excluded, clamped ─

    [Fact]
    public async Task GetSummaryAsync_TopReused_OrdersBySavingsDescAndExcludesZeroHits()
    {
        var (db, sut) = NewSut();
        SeedRow(db, "small",  10_000, hitCount: 1);      // 10_000
        SeedRow(db, "big",    60_000, hitCount: 5);      // 300_000
        SeedRow(db, "medium", 30_000, hitCount: 3);      // 90_000
        SeedRow(db, "zero",   90_000, hitCount: 0);      // EXCLUDED

        var summary = await sut.GetSummaryAsync(topN: 10);

        summary.TopReused.Should().HaveCount(3);
        summary.TopReused[0].Fingerprint.Should().StartWith("big");
        summary.TopReused[1].Fingerprint.Should().StartWith("medium");
        summary.TopReused[2].Fingerprint.Should().StartWith("small");
        summary.TopReused.Select(t => t.Fingerprint.TrimEnd('0')).Should().NotContain("zero");
        summary.TopReused[0].EstimatedSavingsMs.Should().Be(300_000);
    }

    [Fact]
    public async Task GetSummaryAsync_TopN_ClampedAndRespected()
    {
        var (db, sut) = NewSut();
        for (var i = 0; i < 5; i++)
            SeedRow(db, $"fp{i}", 1_000 * (i + 1), hitCount: 1);

        var summary = await sut.GetSummaryAsync(topN: 3);

        summary.TopReused.Should().HaveCount(3);
        summary.TopReused[0].Fingerprint.Should().StartWith("fp4"); // 5_000 ms
    }

    [Fact]
    public async Task GetSummaryAsync_TopN_ZeroOrNegative_ClampsToOne()
    {
        var (db, sut) = NewSut();
        SeedRow(db, "fp1", 10_000, hitCount: 1);
        SeedRow(db, "fp2", 20_000, hitCount: 1);

        var summary = await sut.GetSummaryAsync(topN: 0);

        summary.TopReused.Should().HaveCount(1);
        summary.TopReused[0].Fingerprint.Should().StartWith("fp2"); // largest
    }

    // ─── 5. Per-intent breakdown ────────────────────────────────────────

    [Fact]
    public async Task GetSummaryAsync_ByIntent_GroupsAndSortsBySavingsDesc()
    {
        var (db, sut) = NewSut();
        SeedRow(db, "c1", 60_000, 3, UserRenderIntent.Parallax2_5D);  // 180_000
        SeedRow(db, "c2", 60_000, 1, UserRenderIntent.Parallax2_5D);  //  60_000  → cinematic total 240_000, 2 entries, 4 hits
        SeedRow(db, "e1", 90_000, 5, UserRenderIntent.NewsExplainer);    // 450_000  → educational total 450_000, 1 entry, 5 hits

        var summary = await sut.GetSummaryAsync();

        summary.ByIntent.Should().HaveCount(2);
        summary.ByIntent[0].Intent.Should().Be(UserRenderIntent.NewsExplainer);
        summary.ByIntent[0].Entries.Should().Be(1);
        summary.ByIntent[0].TotalHits.Should().Be(5);
        summary.ByIntent[0].TotalSavingsMs.Should().Be(450_000);
        summary.ByIntent[1].Intent.Should().Be(UserRenderIntent.Parallax2_5D);
        summary.ByIntent[1].Entries.Should().Be(2);
        summary.ByIntent[1].TotalHits.Should().Be(4);
        summary.ByIntent[1].TotalSavingsMs.Should().Be(240_000);
    }

    // ─── 6. ComputedAtUtc populated ─────────────────────────────────────

    [Fact]
    public async Task GetSummaryAsync_ComputedAtUtc_IsRoughlyNow()
    {
        var (db, sut) = NewSut();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var summary = await sut.GetSummaryAsync();
        var after = DateTimeOffset.UtcNow.AddSeconds(1);

        summary.ComputedAtUtc.Should().BeOnOrAfter(before);
        summary.ComputedAtUtc.Should().BeOnOrBefore(after);
    }

    // ─── 7. Wiring lint ─────────────────────────────────────────────────

    [Fact]
    public void Wiring_TypesLiveInOrchestratorServices()
    {
        typeof(IRenderSavingsTelemetry).Namespace.Should().Be("OrchestratorService.Services");
        typeof(EfRenderSavingsTelemetry).Namespace.Should().Be("OrchestratorService.Services");
        typeof(RenderSavingsSummary).Namespace.Should().Be("OrchestratorService.Services");
        typeof(TopReusedFingerprint).Namespace.Should().Be("OrchestratorService.Services");
        typeof(IntentSavingsBreakdown).Namespace.Should().Be("OrchestratorService.Services");
    }

    // ─── helpers ─────────────────────────────────────────────────────────

    private static (PipelineDbContext db, EfRenderSavingsTelemetry sut) NewSut()
    {
        var opts = new DbContextOptionsBuilder<PipelineDbContext>()
            .UseInMemoryDatabase("savings_" + Guid.NewGuid())
            .Options;
        var db = new PipelineDbContext(opts);
        return (db, new EfRenderSavingsTelemetry(db));
    }

    private static void SeedRow(
        PipelineDbContext db,
        string fingerprint,
        long actualWallTimeMs,
        int hitCount,
        UserRenderIntent intent = UserRenderIntent.Parallax2_5D)
    {
        db.RenderOutputCache.Add(new RenderOutputCacheEntity
        {
            Fingerprint      = fingerprint.PadRight(64, '0'),
            SourceJobId      = Guid.NewGuid(),
            ScriptHash       = "h",
            Intent           = intent,
            DominantMode     = RenderMode.Parallax2_5D,
            TotalSceneCount  = 5,
            ActualWallTimeMs = actualWallTimeMs,
            CompletedAtUtc   = DateTimeOffset.UtcNow.AddHours(-1),
            HitCount         = hitCount,
        });
        db.SaveChanges();
    }
}
