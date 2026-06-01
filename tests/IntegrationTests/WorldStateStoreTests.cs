using SharedLibrary.Enums;
using SharedLibrary.Models.World;
using SharedLibrary.Services;

namespace IntegrationTests;

/// <summary>
/// Slice 1 tests for <see cref="FileSystemWorldStateStore"/>.
/// Validates append-only behavior, round-trip integrity, hash determinism, and
/// version listing. These tests are self-contained (temp dir) and hit no network.
/// </summary>
public class WorldStateStoreTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly FileSystemWorldStateStore _store;

    public WorldStateStoreTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "bcp-worldstate-" + Guid.NewGuid().ToString("N"));
        _store = new FileSystemWorldStateStore(_tempRoot);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static WorldState NewState(Guid jobId, int version, int? parent = null, RenderMode modes = RenderMode.Slideshow)
        => new(
            JobId: jobId,
            Version: version,
            ParentVersion: parent,
            ContentHash: string.Empty,
            CreatedAt: new DateTime(2026, 4, 22, 0, 0, 0, DateTimeKind.Utc),
            RenderModes: modes,
            Script: new ScriptLayer(
                Scenes: new[] { new Scene("s1", 0, "A farmer walks in the rain.", 0, 4) },
                Beats: new[] { new Beat("s1", 1.2, "intro") },
                EmotionArc: new[] { new EmotionArcPoint(0, EmotionTag.Tension, 0.6) }),
            Provenance: new[]
            {
                new ProvenanceEntry("script", "gpt-4o", "gpt-4o-2026-01", "prompt", Seed: 42, CostUsd: 0.01m,
                    At: new DateTime(2026, 4, 22, 0, 0, 0, DateTimeKind.Utc))
            });

    // ── Tests ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Save_then_Load_roundtrips_with_matching_hash()
    {
        var jobId = Guid.NewGuid();
        var saved = await _store.SaveAsync(NewState(jobId, 1));

        saved.ContentHash.Should().StartWith("sha256:");
        var loaded = await _store.LoadAsync(jobId, 1);

        loaded.Should().NotBeNull();
        loaded!.ContentHash.Should().Be(saved.ContentHash);
        loaded.Script!.Scenes.Should().HaveCount(1);
        loaded.RenderModes.Should().Be(RenderMode.Slideshow);
    }

    [Fact]
    public async Task Hash_is_deterministic_for_identical_state()
    {
        var jobId = Guid.NewGuid();
        var a = FileSystemWorldStateStore.ComputeContentHash(NewState(jobId, 1));
        var b = FileSystemWorldStateStore.ComputeContentHash(NewState(jobId, 1));
        a.Should().Be(b);
    }

    [Fact]
    public async Task Hash_changes_when_payload_changes()
    {
        var jobId = Guid.NewGuid();
        var h1 = FileSystemWorldStateStore.ComputeContentHash(NewState(jobId, 1, modes: RenderMode.Slideshow));
        var h2 = FileSystemWorldStateStore.ComputeContentHash(NewState(jobId, 1, modes: RenderMode.Parallax2_5D));
        h1.Should().NotBe(h2);
    }

    [Fact]
    public async Task Save_is_append_only_same_version_throws()
    {
        var jobId = Guid.NewGuid();
        await _store.SaveAsync(NewState(jobId, 1));

        var act = async () => await _store.SaveAsync(NewState(jobId, 1));
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task LoadLatest_returns_highest_version()
    {
        var jobId = Guid.NewGuid();
        await _store.SaveAsync(NewState(jobId, 1));
        await _store.SaveAsync(NewState(jobId, 2, parent: 1));
        await _store.SaveAsync(NewState(jobId, 3, parent: 2));

        var latest = await _store.LoadLatestAsync(jobId);
        latest.Should().NotBeNull();
        latest!.Version.Should().Be(3);
        latest.ParentVersion.Should().Be(2);
    }

    [Fact]
    public async Task ListVersions_returns_ascending()
    {
        var jobId = Guid.NewGuid();
        await _store.SaveAsync(NewState(jobId, 2));
        await _store.SaveAsync(NewState(jobId, 1));
        await _store.SaveAsync(NewState(jobId, 3));

        var versions = await _store.ListVersionsAsync(jobId);
        versions.Should().Equal(new[] { 1, 2, 3 });
    }

    [Fact]
    public async Task Load_detects_tampering_via_hash_mismatch()
    {
        var jobId = Guid.NewGuid();
        var saved = await _store.SaveAsync(NewState(jobId, 1));

        // Tamper with file on disk.
        var path = Path.Combine(_tempRoot, "worldstate", jobId.ToString("N"), "000001.json");
        var text = await File.ReadAllTextAsync(path);
        await File.WriteAllTextAsync(path, text.Replace("A farmer walks in the rain.", "A farmer runs in the rain."));

        var act = async () => await _store.LoadAsync(jobId, 1);
        await act.Should().ThrowAsync<InvalidDataException>();
    }

    [Fact]
    public async Task RenderMode_Normalize_flips_on_Cinematic_when_dependent_modes_set()
    {
        var m = (RenderMode.WorldSim | RenderMode.CharacterAnimated).Normalize();
        m.HasFlag(RenderMode.Parallax2_5D).Should().BeTrue();
        m.HasFlag(RenderMode.WorldSim).Should().BeTrue();
        m.HasFlag(RenderMode.CharacterAnimated).Should().BeTrue();

        RenderMode.Slideshow.Normalize().Should().Be(RenderMode.Slideshow);
    }
}
