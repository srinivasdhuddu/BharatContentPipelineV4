// ALS2-3 — Asset Library v2 Stage-2 · scanner-seeded resolution gate.
//
// Proves the wiring contract for ALS2-3:
//   1. FsLedgerScanner walks a temp asset-library root.
//   2. AssetLibraryV2RegistrySeeder bridges every parsed entry into the EF V2
//      IAssetRegistry + IAssetBlobStore.
//   3. GlobalLibrarian, given the seeded registry, resolves all 6 specs as
//      `Resolved` (AssetSearchVerdict.Hit) — never `Generated`, never
//      `Blocked`, never `FactoryRefused`.
//
// Synthetic CC0 stand-ins (operator-staged real .blend/.hdr download is a
// Stage-2-epic concern, not a development gate):
//   • rig/krishna · rig/arjuna · rig/narrator (hi-IN)
//   • env_hdri/kurukshetra_dawn · env_hdri/schoolyard · env_hdri/whiteboard_studio (en-US)
//
// Honest call-out: this gate proves the resolution path; the perceptual /
// renderable-blend correctness gates live in Tier-C plan, NOT here.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using AssetIntelligenceService.Data;
using AssetIntelligenceService.Services;
using AssetIntelligenceService.Services.Stores;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Provenance;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary.Stage2;

public sealed class Stage2RealAssetResolutionTests : IDisposable
{
    private static readonly DateTime FixedUtc =
        new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _root = Path.Combine(Path.GetTempPath(),
        "als2-3-root-" + Guid.NewGuid().ToString("N"));
    private readonly string _blobRoot = Path.Combine(Path.GetTempPath(),
        "als2-3-blob-" + Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _services;

    public Stage2RealAssetResolutionTests()
    {
        Directory.CreateDirectory(_root);

        // Pin a shared InMemoryDatabaseRoot so every scope.CreateScope()-resolved
        // AiDbContext hits the same backing store.  Without this each scope got
        // its own fresh DB and seeder idempotency / cross-store reads broke.
        var dbRoot = new InMemoryDatabaseRoot();
        var dbName = "als2_3_" + Guid.NewGuid().ToString("N");
        var sc = new ServiceCollection();
        sc.AddDbContext<AiDbContext>(o => o.UseInMemoryDatabase(dbName, dbRoot));
        sc.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new[] { new KeyValuePair<string, string?>("AssetLibrary:BlobRoot", _blobRoot) })
            .Build());
        sc.AddSingleton<IAssetRegistry, EfV2AssetRegistry>();
        sc.AddSingleton<IAssetBlobStore, EfV2AssetBlobStore>();
        sc.AddSingleton<IAssetProvenanceStore, EfV2AssetProvenanceStore>();
        sc.AddSingleton<AssetLibraryV2RegistrySeeder>();
        _services = sc.BuildServiceProvider();
    }

    public void Dispose()
    {
        _services.Dispose();
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); } catch { /* best-effort */ }
        try { if (Directory.Exists(_blobRoot)) Directory.Delete(_blobRoot, recursive: true); } catch { /* best-effort */ }
    }

    // ─── 1. Seeder bridge ──────────────────────────────────────────────────

    [Fact]
    public void Seeder_Echoes_Reason_Trace_Ns()
    {
        AssetLibraryV2RegistrySeeder.Ns.Should().Be("asset.ef.scanner");
    }

    [Fact]
    public void Seeder_Walks_Tree_And_Registers_Every_New_Sha()
    {
        SeedSix();
        var seeder = _services.GetRequiredService<AssetLibraryV2RegistrySeeder>();
        var report = seeder.Seed(_root, FixedUtc);

        report.TotalSeen.Should().Be(6);
        report.Registered.Should().Be(6);
        report.AlreadyKnown.Should().Be(0);
        report.Skipped.Should().Be(0);
        report.Rows.Should().OnlyContain(r => r.Action == AssetSeedAction.Registered);
        report.Rows.Should().OnlyContain(r => r.Reason.StartsWith("asset.ef.scanner"));
    }

    [Fact]
    public void Seeder_Idempotent_Second_Run_Is_All_AlreadyKnown()
    {
        SeedSix();
        var seeder = _services.GetRequiredService<AssetLibraryV2RegistrySeeder>();
        seeder.Seed(_root, FixedUtc);                    // first
        var second = seeder.Seed(_root, FixedUtc);       // second

        second.TotalSeen.Should().Be(6);
        second.Registered.Should().Be(0);
        second.AlreadyKnown.Should().Be(6);
        _services.GetRequiredService<IAssetRegistry>().All().Should().HaveCount(6);
    }

    // ─── 2. GlobalLibrarian resolves all 6 specs as Hit ────────────────────

    [Fact]
    public void GlobalLibrarian_Resolves_All_Six_Seeded_Specs_As_Hit()
    {
        SeedSix();
        var seeder = _services.GetRequiredService<AssetLibraryV2RegistrySeeder>();
        seeder.Seed(_root, FixedUtc);

        var registry = _services.GetRequiredService<IAssetRegistry>();
        var blobs    = _services.GetRequiredService<IAssetBlobStore>();
        var librarian = new GlobalLibrarian(
            source:        new AssetSearcher.InMemoryCandidateSource(registry.All()),
            factory:       new RefuseFactory(),
            registry:      registry,
            blobs:         blobs,
            rebuildSource: r => new AssetSearcher.InMemoryCandidateSource(r.All()));

        var trace = librarian.ResolveBatch(SpecsForSix());

        trace.AllOk.Should().BeTrue("every spec must resolve via the librarian, no factory fallback");
        trace.ResolvedCount.Should().Be(6);
        trace.GeneratedCount.Should().Be(0);
        trace.BlockedCount.Should().Be(0);
        trace.FactoryRefusedCount.Should().Be(0);
        trace.Entries.Should().OnlyContain(e => e is ResolutionTraceEntry.Resolved);
        trace.Entries.Should().OnlyContain(e => e.Reason.StartsWith("asset.librarian"));
    }

    [Fact]
    public void GlobalLibrarian_Without_Seeding_Refuses_Loud()
    {
        // Empty registry → factory called → factory refuses → trace surfaces refusal.
        var registry = _services.GetRequiredService<IAssetRegistry>();
        var blobs    = _services.GetRequiredService<IAssetBlobStore>();
        var librarian = new GlobalLibrarian(
            source:        new AssetSearcher.InMemoryCandidateSource(registry.All()),
            factory:       new RefuseFactory(),
            registry:      registry,
            blobs:         blobs,
            rebuildSource: r => new AssetSearcher.InMemoryCandidateSource(r.All()));

        var trace = librarian.ResolveBatch(SpecsForSix());

        trace.AllOk.Should().BeFalse();
        trace.FactoryRefusedCount.Should().Be(6);
    }

    // ─── 3. Tier-C ledger sanity (≥6 honest CC0 entries) ──────────────────

    [Fact]
    public void TierCAssetLedger_Has_AtLeast_Six_Honest_CC0_Entries()
    {
        var path = FindLedger();
        File.Exists(path).Should().BeTrue("docs/TIER_C_ASSET_LEDGER.md is the ALS2-3 source-of-truth");

        var raw = File.ReadAllText(path);
        var startTok = "```json";
        var startIdx = raw.IndexOf(startTok, StringComparison.Ordinal);
        var endIdx   = raw.IndexOf("```", startIdx + startTok.Length, StringComparison.Ordinal);
        startIdx.Should().BeGreaterThan(0);
        endIdx.Should().BeGreaterThan(startIdx);

        var json = raw.Substring(startIdx + startTok.Length, endIdx - startIdx - startTok.Length);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var entries = doc.RootElement.GetProperty("entries");
        entries.GetArrayLength().Should().BeGreaterThanOrEqualTo(6,
            "ALS2-3 mandates ≥6 staged entries (3 rigs + 3 HDRIs minimum)");

        foreach (var e in entries.EnumerateArray())
        {
            e.GetProperty("license").GetString().Should().Be("CC0",
                "every Tier-C asset must be CC0 — operator-WIP rule");
            e.TryGetProperty("path", out _).Should().BeTrue();
            e.TryGetProperty("sha256", out _).Should().BeTrue();
            e.TryGetProperty("revision", out _).Should().BeTrue();
            // Honest-canonicality contract: any entry NOT marked placeholderFor
            // must carry a Polyhaven (HDRI) or BlenderKit / Blender Studio
            // (rig) source URL.
            var hasPlaceholder = e.TryGetProperty("placeholderFor", out var p)
                && p.ValueKind == System.Text.Json.JsonValueKind.String
                && !string.IsNullOrEmpty(p.GetString());
            if (!hasPlaceholder)
            {
                var url = e.GetProperty("sourceUrl").GetString() ?? "";
                (url.Contains("polyhaven.com", StringComparison.OrdinalIgnoreCase)
                 || url.Contains("blenderkit.com", StringComparison.OrdinalIgnoreCase)
                 || url.Contains("studio.blender.org", StringComparison.OrdinalIgnoreCase))
                .Should().BeTrue($"non-placeholder entry must source from CC0 catalog (got '{url}')");
            }
        }
    }

    // ─── helpers ───────────────────────────────────────────────────────────

    private void SeedSix()
    {
        // 3 rigs (hi-IN) + 3 HDRIs (en-US for studio-style; canonical layout demands
        // a known leaf bcp47 — en-US is closest to "neutral" for HDRI environments).
        SeedFile(AssetKind3D.Rig,     "hi-IN", "krishna",          1, "krishna.blend",          "krishna-rig-bytes");
        SeedFile(AssetKind3D.Rig,     "hi-IN", "arjuna",           1, "arjuna.blend",           "arjuna-rig-bytes");
        SeedFile(AssetKind3D.Rig,     "hi-IN", "narrator",         1, "narrator.blend",         "narrator-rig-bytes");
        SeedFile(AssetKind3D.EnvHdri, "en-US", "kurukshetra_dawn", 1, "kurukshetra_dawn_2k.hdr","kuru-hdr-bytes");
        SeedFile(AssetKind3D.EnvHdri, "en-US", "schoolyard",       1, "schoolyard_2k.hdr",      "school-hdr-bytes");
        SeedFile(AssetKind3D.EnvHdri, "en-US", "whiteboard_studio",1, "whiteboard_studio_2k.hdr","wb-hdr-bytes");
    }

    private static ImmutableArray<AssetSearchSpec> SpecsForSix() => ImmutableArray.Create(
        new AssetSearchSpec(AssetKind3D.Rig,     "hi-IN", "krishna",           null, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
        new AssetSearchSpec(AssetKind3D.Rig,     "hi-IN", "arjuna",            null, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
        new AssetSearchSpec(AssetKind3D.Rig,     "hi-IN", "narrator",          null, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
        new AssetSearchSpec(AssetKind3D.EnvHdri, "en-US", "kurukshetra_dawn",  null, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
        new AssetSearchSpec(AssetKind3D.EnvHdri, "en-US", "schoolyard",        null, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
        new AssetSearchSpec(AssetKind3D.EnvHdri, "en-US", "whiteboard_studio", null, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty));

    private string SeedFile(AssetKind3D kind, string bcp47, string name, int rev, string fileName, string body)
    {
        var abs = AssetPathContract.BuildCanonicalPath(_root, kind, bcp47, name, rev, fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        File.WriteAllBytes(abs, Encoding.UTF8.GetBytes(body));
        return abs;
    }

    private static string FindLedger()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 8 && dir != null; i++)
        {
            var probe = Path.Combine(dir, "docs", "TIER_C_ASSET_LEDGER.md");
            if (File.Exists(probe)) return probe;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new FileNotFoundException("docs/TIER_C_ASSET_LEDGER.md not found walking up from test cwd");
    }

    private sealed class RefuseFactory : IAssetFactory
    {
        public AssetFactoryResult Submit(GenerationSpec spec)
            => new AssetFactoryResult.Refused($"als2-3.test: factory refuses (spec.kind={spec.Kind}, name={spec.Name})");
    }
}
