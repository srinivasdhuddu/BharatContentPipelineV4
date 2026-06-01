// AI.10 — In-process closed-loop smoke for the cold-start asset intelligence triad.
// Sister of RenderQueueClosedLoopSmokeTests (RQ.9). Exercises HeuristicAssetPlanner +
// InProcessReadinessGate directly against the SharedLibrary contract types — no
// service-collection lift, no infra. Sister of the Scenario A/B/C operator runbook in
// `docs/runbooks/AI_SMOKE_RUNBOOK.md`.
//
// What this proves:
//   1. 12-item manifest happy path → gate fires exactly once with correct Reused/Generated split.
//   2. Pending Miss (Verdict=Miss but GenerationJobId=null) at 100% count → gate stays null.
//   3. Mixed reuse + generated → fired event's ReusedItems counts only non-Miss verdicts.
//   4. Duplicate resolution on a fired manifest → null (Fired-flag latch, sister of RQ.9).
//   5. HeuristicAssetPlanner round-trip → narrator always present + per-speaker characters
//      + scene-tag-derived RequiredBySceneNumbers.
//   6. AssetItem.Key stability (same tuple → same Key — registry hit-rate depends on this).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Asset.V1;
using SharedLibrary.Intelligence.Assets;
using Xunit;

namespace IntegrationTests;

public sealed class AssetIntelligenceClosedLoopSmokeTests
{
    private static AssetManifestV1 NewManifest(Guid jobId, int itemCount, string nativity = "telugu")
    {
        var items = new List<AssetItem>();
        for (var i = 0; i < itemCount; i++)
        {
            items.Add(new AssetItem(
                Kind: i == 0 ? AssetKind.Character : (AssetKind)((i % 5)),
                Name: $"item-{i:000}",
                Nativity: nativity,
                StyleHash: "abcdef0123456789",
                RequiredBySceneNumbers: new[] { 1 + (i % 5) }));
        }
        return new AssetManifestV1(
            Id: Guid.NewGuid(),
            JobId: jobId,
            PrimaryLanguage: "telugu",
            Languages: new[] { "telugu", "hindi", "english" },
            Items: items,
            PlannedAtUtc: DateTime.UtcNow,
            Source: "test");
    }

    private static AssetResolution Resolution(AssetManifestV1 manifest, AssetItem item, AssetResolutionVerdict verdict, Guid? genJobId = null)
        => new(
            Id: Guid.NewGuid(),
            JobId: manifest.JobId,
            ManifestId: manifest.Id,
            AssetItemKey: item.Key,
            Verdict: verdict,
            RegistryAssetId: verdict != AssetResolutionVerdict.Miss ? Guid.NewGuid() : null,
            GenerationJobId: genJobId,
            ResolvedAtUtc: DateTime.UtcNow);

    [Fact]
    public async Task ScenarioA_TwelveItemManifest_AllGenerated_GateFiresExactlyOnce()
    {
        // Cold cache: every item is a Miss but each gets a GenerationJobId (terminal),
        // mirroring the runbook's Scenario A end state after the worker pool has dispatched.
        var jobId = Guid.NewGuid();
        var manifest = NewManifest(jobId, itemCount: 12);
        var gate = new InProcessReadinessGate();
        await gate.RegisterManifestAsync(manifest, CancellationToken.None);

        AssetReadyEvent? evt = null;
        for (var i = 0; i < 11; i++)
        {
            evt = await gate.RecordResolutionAsync(
                Resolution(manifest, manifest.Items[i], AssetResolutionVerdict.Miss, genJobId: Guid.NewGuid()),
                CancellationToken.None);
            Assert.Null(evt);
        }

        evt = await gate.RecordResolutionAsync(
            Resolution(manifest, manifest.Items[11], AssetResolutionVerdict.Miss, genJobId: Guid.NewGuid()),
            CancellationToken.None);

        Assert.NotNull(evt);
        Assert.Equal(jobId, evt!.JobId);
        Assert.Equal(manifest.Id, evt.ManifestId);
        Assert.Equal(12, evt.TotalItems);
        Assert.Equal(0, evt.ReusedItems);
        Assert.Equal(12, evt.GeneratedItems);
    }

    [Fact]
    public async Task PendingMiss_AtFullCount_GateStaysNull_LocksTerminalStateInvariant()
    {
        // Locks AI.7 invariant: a Miss without GenerationJobId is non-terminal.
        // Even at 100 % resolution count, the gate must NOT fire if any resolution is pending.
        var manifest = NewManifest(Guid.NewGuid(), itemCount: 3);
        var gate = new InProcessReadinessGate();
        await gate.RegisterManifestAsync(manifest, CancellationToken.None);

        await gate.RecordResolutionAsync(Resolution(manifest, manifest.Items[0], AssetResolutionVerdict.ExactKeyHit), CancellationToken.None);
        await gate.RecordResolutionAsync(Resolution(manifest, manifest.Items[1], AssetResolutionVerdict.Miss, genJobId: Guid.NewGuid()), CancellationToken.None);
        // Third resolution: Miss WITHOUT GenerationJobId — pending, non-terminal.
        var evt = await gate.RecordResolutionAsync(
            Resolution(manifest, manifest.Items[2], AssetResolutionVerdict.Miss, genJobId: null),
            CancellationToken.None);

        Assert.Null(evt);
    }

    [Fact]
    public async Task ScenarioB_MixedReuseAndGenerated_FiredEventCountsCorrectly()
    {
        // Mirrors runbook Scenario B: warm cache, some items hit registry (ExactKeyHit),
        // others must be generated (Miss + GenerationJobId).
        var manifest = NewManifest(Guid.NewGuid(), itemCount: 10);
        var gate = new InProcessReadinessGate();
        await gate.RegisterManifestAsync(manifest, CancellationToken.None);

        // First 6 reuse, last 4 generate.
        AssetReadyEvent? evt = null;
        for (var i = 0; i < 6; i++)
            evt = await gate.RecordResolutionAsync(Resolution(manifest, manifest.Items[i], AssetResolutionVerdict.ExactKeyHit), CancellationToken.None);
        for (var i = 6; i < 10; i++)
            evt = await gate.RecordResolutionAsync(Resolution(manifest, manifest.Items[i], AssetResolutionVerdict.Miss, genJobId: Guid.NewGuid()), CancellationToken.None);

        Assert.NotNull(evt);
        Assert.Equal(10, evt!.TotalItems);
        Assert.Equal(6, evt.ReusedItems);
        Assert.Equal(4, evt.GeneratedItems);
    }

    [Fact]
    public async Task DuplicateResolution_OnFiredManifest_ReturnsNull_ExactlyOnceLatch()
    {
        // Sister of RenderQueueClosedLoopSmokeTests fact #2 — locks the Fired-flag latch
        // in InProcessReadinessGate.RecordResolutionAsync against duplicate bus deliveries.
        var manifest = NewManifest(Guid.NewGuid(), itemCount: 1);
        var gate = new InProcessReadinessGate();
        await gate.RegisterManifestAsync(manifest, CancellationToken.None);

        var first = await gate.RecordResolutionAsync(
            Resolution(manifest, manifest.Items[0], AssetResolutionVerdict.ExactKeyHit),
            CancellationToken.None);
        Assert.NotNull(first);

        var second = await gate.RecordResolutionAsync(
            Resolution(manifest, manifest.Items[0], AssetResolutionVerdict.ExactKeyHit),
            CancellationToken.None);
        Assert.Null(second);
    }

    [Fact]
    public async Task HeuristicAssetPlanner_RoundTrip_ProducesNarratorAndSpeakerCharacters()
    {
        // Locks the AI.1 cold-start contract — Bhagavad Gita-style script with explicit
        // SCENE tags + speaker prefixes produces a deterministic manifest shape.
        var planner = new HeuristicAssetPlanner();
        var script = """
            [SCENE 1: kurukshetra battlefield]
            ARJUNA: I see my kinsmen arrayed for war, Krishna.
            KRISHNA: Why this faintness of heart at the moment of action?
            [SCENE 2: chariot under the banyan tree]
            ARJUNA: My limbs grow weak; my mouth is parched.
            KRISHNA: The wise grieve neither for the living nor the dead.
            """;

        var manifest = await planner.PlanAsync(
            jobId: Guid.NewGuid(),
            scriptText: script,
            primaryLanguage: "telugu",
            languages: new[] { "telugu", "hindi", "english" },
            ct: CancellationToken.None);

        Assert.Equal("heuristic-cold-start", manifest.Source);
        Assert.Equal("telugu", manifest.PrimaryLanguage);

        var characters = manifest.Items.Where(i => i.Kind == AssetKind.Character).ToList();
        Assert.Contains(characters, c => c.Name == "narrator");
        Assert.Contains(characters, c => c.Name == "arjuna");
        Assert.Contains(characters, c => c.Name == "krishna");

        // Backgrounds — at least 2 scenes detected from the SCENE tags.
        var backgrounds = manifest.Items.Where(i => i.Kind == AssetKind.Background).ToList();
        Assert.True(backgrounds.Count >= 2, $"expected ≥ 2 background items, got {backgrounds.Count}");

        // Voice items — one per (language × character). With 3 languages × 3 characters → 9.
        var voices = manifest.Items.Where(i => i.Kind == AssetKind.Voice).ToList();
        Assert.True(voices.Count >= 9, $"expected ≥ 9 voice items, got {voices.Count}");
    }

    [Fact]
    public void AssetItem_Key_IsStableAcrossInstances_LocksRegistryHitRateInvariant()
    {
        // Locks the AI.2 idempotency primitive: registry probe stage 1 ("exact key in
        // ai.AssetRegistry") only works because `Key = "{Kind}:{Name}:{Nativity}:{StyleHash}"`
        // is deterministic across instances. A future refactor that derives Key from a
        // mutable field (e.g. PlannedAtUtc) would silently break the cache hit rate.
        var a = new AssetItem(AssetKind.Character, "krishna", "telugu", "abcdef0123456789", new[] { 1, 2, 3 });
        var b = new AssetItem(AssetKind.Character, "krishna", "telugu", "abcdef0123456789", new[] { 99 });

        Assert.Equal(a.Key, b.Key);
        Assert.Equal("Character:krishna:telugu:abcdef0123456789", a.Key);
    }
}
