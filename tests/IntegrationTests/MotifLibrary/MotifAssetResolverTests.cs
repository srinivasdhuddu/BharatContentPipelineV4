// P1.10 — Tests for MotifAssetResolver bindings + lint that the
// repo manifest skeleton + README handoff exist on disk.
// Reason-trace Ns: cinema.prelaunch.motif-library.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedLibrary.MotifAssets;
using Xunit;

namespace IntegrationTests.MotifAssets;

[Trait("Phase", "Prelaunch-P1.10-MotifLibrary")]
public sealed class MotifAssetResolverTests
{
    public const string Ns = "cinema.prelaunch.motif-library";

    private sealed class FakeEnv(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private static IConfiguration EmptyConfig()
        => new ConfigurationBuilder().AddInMemoryCollection().Build();

    private static IConfiguration ConfigWithManifestPath(string path)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [MotifAssetExtensions.ConfigKey] = path,
            }).Build();

    // ─── Stub binding (Development) ──────────────────────────────────────────

    [Fact(DisplayName = Ns + " | stub resolver returns null for any id")]
    public void Stub_TryResolve_Null()
    {
        var stub = new StubMotifAssetResolver();
        stub.TryResolve("anger.brass").Should().BeNull();
        stub.TryResolve("does-not-exist").Should().BeNull();
    }

    [Fact(DisplayName = Ns + " | stub resolver reports every canonical id as missing")]
    public void Stub_ListMissing_All()
    {
        IMotifAssetResolver stub = new StubMotifAssetResolver();
        stub.ListMissing().Should().BeEquivalentTo(MotifAssetManifest.CanonicalMotifIds);
        stub.IsComplete.Should().BeFalse();
    }

    // ─── Canonical motif id pin ──────────────────────────────────────────────

    [Fact(DisplayName = Ns + " | canonical motif ids mirror MotifLibrary.Default() exactly")]
    public void Canonical_Ids_Mirror_Default()
    {
        // Pinned set from CinemaOS.Music.MotifLibrary.Default() — see ADR P0j.
        var expected = new[]
        {
            "anger.brass", "calm.river", "fear.tremor", "grief.still",
            "hope.dawn", "joy.bound", "tension.coil", "wonder.arc",
        };
        MotifAssetManifest.CanonicalMotifIds.Should().BeEquivalentTo(expected);
        MotifAssetManifest.CanonicalMotifIds.Count.Should().Be(8);
    }

    // ─── Filesystem resolver ─────────────────────────────────────────────────

    [Fact(DisplayName = Ns + " | filesystem resolver returns entries for wired ids")]
    public void Fs_TryResolve_Wired()
    {
        var manifest = new MotifAssetManifest("1.0.0", "2026-05-14T00:00:00Z", new[]
        {
            new MotifAssetEntry("anger.brass", "anger.brass.ogg",
                "AB12CD34", 28.0, 120, "owned-original"),
        });
        var fs = new FileSystemMotifAssetResolver(manifest);
        var entry = fs.TryResolve("anger.brass");
        entry.Should().NotBeNull();
        entry!.RelativePath.Should().Be("anger.brass.ogg");
        fs.TryResolve("does-not-exist").Should().BeNull();
    }

    [Fact(DisplayName = Ns + " | filesystem resolver lists every unwired canonical id as missing")]
    public void Fs_ListMissing_Partial()
    {
        var manifest = new MotifAssetManifest("1.0.0", "2026-05-14T00:00:00Z", new[]
        {
            new MotifAssetEntry("anger.brass", "anger.brass.ogg",
                "AB12CD34", 28.0, 120, "owned-original"),
            new MotifAssetEntry("calm.river", "calm.river.ogg",
                "EF56GH78", 30.0, 60, "owned-original"),
        });
        var fs = new FileSystemMotifAssetResolver(manifest);
        var missing = fs.ListMissing();
        missing.Should().NotContain(new[] { "anger.brass", "calm.river" });
        missing.Should().Contain(new[]
        {
            "fear.tremor", "grief.still", "hope.dawn",
            "joy.bound", "tension.coil", "wonder.arc",
        });
        missing.Count.Should().Be(6);
    }

    [Fact(DisplayName = Ns + " | filesystem resolver reports complete when all 8 ids wired")]
    public void Fs_IsComplete_When_All_Wired()
    {
        var entries = MotifAssetManifest.CanonicalMotifIds
            .Select(id => new MotifAssetEntry(id, id + ".ogg", "AB", 20, 100, "owned-original"))
            .ToArray();
        var manifest = new MotifAssetManifest("1.0.0", "2026-05-14T00:00:00Z", entries);
        IMotifAssetResolver fs = new FileSystemMotifAssetResolver(manifest);
        fs.IsComplete.Should().BeTrue();
        fs.ListMissing().Should().BeEmpty();
    }

    [Fact(DisplayName = Ns + " | LoadManifest throws on missing file")]
    public void LoadManifest_Missing_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), $"does-not-exist-{Guid.NewGuid():N}.json");
        Action act = () => FileSystemMotifAssetResolver.LoadManifest(path);
        act.Should().Throw<FileNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | LoadManifest throws on empty path")]
    public void LoadManifest_Empty_Path_Throws()
    {
        Action act = () => FileSystemMotifAssetResolver.LoadManifest("");
        act.Should().Throw<ArgumentException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | LoadManifest parses repo skeleton manifest")]
    public void LoadManifest_Parses_Repo_Skeleton()
    {
        var path = Path.Combine(RepoRoot(), "assets", "bgm", "motifs", "manifest.json");
        File.Exists(path).Should().BeTrue(Ns + "|repo-skeleton-missing");
        var manifest = FileSystemMotifAssetResolver.LoadManifest(path);
        manifest.Should().NotBeNull();
        manifest.Version.Should().NotBeNullOrEmpty();
        manifest.Entries.Should().NotBeNull();
    }

    // ─── DI extension ────────────────────────────────────────────────────────

    [Fact(DisplayName = Ns + " | AddBharatMotifLibrary in Dev binds stub")]
    public void Di_Dev_Binds_Stub()
    {
        var services = new ServiceCollection();
        services.AddBharatMotifLibrary(EmptyConfig(), new FakeEnv("Development"));
        using var sp = services.BuildServiceProvider();
        var r = sp.GetRequiredService<IMotifAssetResolver>();
        r.Should().BeOfType<StubMotifAssetResolver>();
        r.IsComplete.Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | AddBharatMotifLibrary in Prod without manifest path throws Ns-prefixed")]
    public void Di_Prod_Without_Path_Throws()
    {
        var services = new ServiceCollection();
        Action act = () => services.AddBharatMotifLibrary(EmptyConfig(), new FakeEnv("Production"));
        act.Should().Throw<InvalidOperationException>()
           .Which.Message.Should().Contain(Ns).And.Contain("prod");
    }

    [Fact(DisplayName = Ns + " | AddBharatMotifLibrary in Prod with missing manifest file throws")]
    public void Di_Prod_Missing_File_Throws()
    {
        var services = new ServiceCollection();
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.json");
        Action act = () => services.AddBharatMotifLibrary(
            ConfigWithManifestPath(path), new FakeEnv("Production"));
        act.Should().Throw<InvalidOperationException>()
           .Which.Message.Should().Contain(Ns).And.Contain("manifest-missing");
    }

    [Fact(DisplayName = Ns + " | AddBharatMotifLibrary in Prod with valid manifest binds filesystem resolver")]
    public void Di_Prod_Valid_Manifest_Binds_Fs()
    {
        var path = Path.Combine(RepoRoot(), "assets", "bgm", "motifs", "manifest.json");
        File.Exists(path).Should().BeTrue();

        var services = new ServiceCollection();
        services.AddBharatMotifLibrary(ConfigWithManifestPath(path), new FakeEnv("Production"));
        using var sp = services.BuildServiceProvider();
        var r = sp.GetRequiredService<IMotifAssetResolver>();
        r.Should().BeOfType<FileSystemMotifAssetResolver>();
    }

    // ─── Repo-handoff lint ───────────────────────────────────────────────────

    [Fact(DisplayName = Ns + " | repo ships assets/bgm/motifs/manifest.json skeleton")]
    public void Repo_Manifest_Skeleton_Exists()
    {
        var path = Path.Combine(RepoRoot(), "assets", "bgm", "motifs", "manifest.json");
        File.Exists(path).Should().BeTrue(Ns + "|skeleton-missing");
    }

    [Fact(DisplayName = Ns + " | repo ships assets/bgm/motifs/README.md handoff")]
    public void Repo_Readme_Exists()
    {
        var path = Path.Combine(RepoRoot(), "assets", "bgm", "motifs", "README.md");
        File.Exists(path).Should().BeTrue(Ns + "|readme-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.bgm.motif-manifest.v1");
        text.Should().Contain("musician deliverable");
        text.Should().Contain(MotifAssetExtensions.ConfigKey);
        foreach (var id in MotifAssetManifest.CanonicalMotifIds)
        {
            text.Should().Contain(id, Ns + "|readme-missing-id-" + id);
        }
    }

    [Fact(DisplayName = Ns + " | README documents honest deferrals (truthful-verdicts vow)")]
    public void Readme_Documents_Deferrals()
    {
        var path = Path.Combine(RepoRoot(), "assets", "bgm", "motifs", "README.md");
        var text = File.ReadAllText(path);
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("operator-bounded");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");
        return dir.FullName;
    }
}
