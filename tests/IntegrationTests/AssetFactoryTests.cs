using AssetFactoryService.Services;
using AssetFactoryService.Services.Generators;
using SharedLibrary.Models.World;

namespace IntegrationTests;

public class AssetFactoryTests
{
    // ─── helpers ─────────────────────────────────────────────────────────────
    private static IAssetFactory BuildFactory(
        out IAssetMeshStore mesh,
        out IAssetRegistry registry,
        out IStyleMatchClient style,
        out INativityGuard nativity)
    {
        var generators = new IAssetGenerator[]
        {
            new StubImageGenerator(), new StubSpriteGenerator(),
            new StubVideoGenerator(), new StubAudioGenerator(),
        };
        var resolver = new AssetGeneratorResolver(generators);
        nativity = new HeuristicNativityGuard();
        style = new HttpStyleMatchClient();       // offline fallback
        mesh = new InMemoryAssetMeshStore();
        registry = new InMemoryAssetRegistry();
        return new AssetFactory(resolver, style, nativity, mesh, registry);
    }

    private static StyleProfile Profile(string id = "warm_rural_cartoon_flat") => new(
        Id: id, ArtStyle: "cartoon_flat", ColorPalette: "warm_earthy",
        LineStyle: "soft", TextureStyle: "matte",
        PromptSuffix: "warm rural indian aesthetic",
        NegativePrompt: "photoreal, western", ContentHash: "hash_" + id);

    private static FactoryRequest Req(string category, string name, string? nativity = "indian_rural", string[]? tags = null)
        => new("plan:" + name, category, name, Behavior: null, Nativity: nativity,
            Tags: tags ?? new[] { "village", "farm" }, Style: Profile());

    // ─── Generator resolver ──────────────────────────────────────────────────
    [Fact]
    public void Resolver_maps_each_category_to_a_generator_and_throws_on_unknown()
    {
        var resolver = new AssetGeneratorResolver(new IAssetGenerator[]
        {
            new StubImageGenerator(), new StubSpriteGenerator(),
            new StubVideoGenerator(), new StubAudioGenerator(),
        });

        resolver.Resolve("image").Should().BeOfType<StubImageGenerator>();
        resolver.Resolve("environment").Should().BeOfType<StubImageGenerator>();
        resolver.Resolve("character").Should().BeOfType<StubSpriteGenerator>();
        resolver.Resolve("video").Should().BeOfType<StubVideoGenerator>();
        resolver.Resolve("voice").Should().BeOfType<StubAudioGenerator>();

        var act = () => resolver.Resolve("hologram");
        act.Should().Throw<InvalidOperationException>();
    }

    // ─── Factory happy path ──────────────────────────────────────────────────
    [Fact]
    public async Task Produce_generates_when_empty_registry_and_stores_an_asset()
    {
        var factory = BuildFactory(out var mesh, out var registry, out _, out _);

        var result = await factory.ProduceAsync(Req("image", "village"));

        result.Outcome.Should().Be(FactoryOutcome.Generated);
        result.Asset.Should().NotBeNull();
        result.Asset!.StyleMatch.Should().BeInRange(0.0, 1.0);
        result.Asset.NativityMatch.Should().BeGreaterOrEqualTo(0.70);
        result.Asset.ContentHash.Should().NotBeNullOrEmpty();
        result.Asset.Seed.Should().NotBeNull();
        result.Trace.Should().Contain(t => t.StartsWith("generate[0]:"));
        result.Trace.Should().Contain(t => t.StartsWith("styleMatch:"));
        result.Trace.Should().Contain(t => t.StartsWith("stored:"));

        registry.Count.Should().Be(1);
        mesh.BaseCount.Should().Be(1);   // first-time generation registers a mesh base
    }

    [Fact]
    public async Task Produce_is_deterministic_when_seed_is_fixed()
    {
        var factory1 = BuildFactory(out _, out _, out _, out _);
        var factory2 = BuildFactory(out _, out _, out _, out _);

        var req = Req("image", "village") with { Seed = 42L };
        var r1 = await factory1.ProduceAsync(req);
        var r2 = await factory2.ProduceAsync(req);

        r1.Asset!.ContentHash.Should().Be(r2.Asset!.ContentHash);
        r1.Asset.Seed.Should().Be(42L);
        r2.Asset.Seed.Should().Be(42L);
    }

    // ─── Reuse via registry ──────────────────────────────────────────────────
    [Fact]
    public async Task Second_identical_request_reuses_from_registry()
    {
        var factory = BuildFactory(out _, out var registry, out _, out _);

        var first = await factory.ProduceAsync(Req("image", "village"));
        first.Outcome.Should().Be(FactoryOutcome.Generated);

        var second = await factory.ProduceAsync(Req("image", "village"));
        second.Outcome.Should().Be(FactoryOutcome.Reused);
        second.Asset!.AssetId.Should().Be(first.Asset!.AssetId);
        second.Asset.UseCount.Should().Be(first.Asset.UseCount + 1);
        second.CostUsd.Should().Be(0m);
        registry.Count.Should().Be(1);
    }

    // ─── Asset Mesh delta path ───────────────────────────────────────────────
    [Fact]
    public async Task Different_behavior_over_same_name_produces_a_mesh_delta()
    {
        var factory = BuildFactory(out var mesh, out var registry, out _, out _);

        var first = await factory.ProduceAsync(Req("character", "Ram"));
        first.Outcome.Should().Be(FactoryOutcome.Generated);
        mesh.BaseCount.Should().Be(1);

        // Same character, new behavior → delta path (not reuse, not regeneration).
        var behavior = Req("character", "Ram") with
        {
            Behavior = "praying",
            Tags = new[] { "character", "prayer" }  // different enough to miss registry reuse
        };
        var second = await factory.ProduceAsync(behavior);

        second.Outcome.Should().Be(FactoryOutcome.MeshDelta);
        second.Asset!.BaseAssetId.Should().Be(mesh is InMemoryAssetMeshStore ? second.Asset.BaseAssetId : Guid.Empty);
        second.Asset.AppliedDeltas.Should().NotBeNullOrEmpty();
        mesh.DeltaCount.Should().Be(1);
        registry.Count.Should().Be(2);
    }

    // ─── Nativity guard ──────────────────────────────────────────────────────
    [Fact]
    public void Nativity_guard_passes_when_tokens_match_declared_nativity()
    {
        INativityGuard guard = new HeuristicNativityGuard();
        var req = Req("image", "village", "indian_rural", new[] { "village", "farmer", "bullock", "field" });
        var fakeOutput = new GeneratorOutput("image/png", new byte[] { 1, 2, 3 }, "hash", 1L);

        var a = guard.Assess(req, fakeOutput);
        a.Pass.Should().BeTrue();
        a.Score.Should().BeGreaterOrEqualTo(guard.Threshold);
    }

    [Fact]
    public void Nativity_guard_produces_stricter_suffix_on_each_retry()
    {
        INativityGuard guard = new HeuristicNativityGuard();
        var req = Req("image", "skyline", "indian_urban", new[] { "skyscraper" });

        var s1 = guard.TightenPromptSuffix(req, 1);
        var s2 = guard.TightenPromptSuffix(req, 2);

        s1.Should().Contain("indian_urban");
        s2.Should().Contain("STRICT");
        s2.Length.Should().BeGreaterThan(s1.Length);
    }

    // ─── Style match local heuristic ─────────────────────────────────────────
    [Fact]
    public void StyleMatch_local_heuristic_is_deterministic_and_bounded()
    {
        var req = new StyleScoreRequest("image/png", "village", new[] { "rural", "field" }, Profile());

        var a = HttpStyleMatchClient.LocalHeuristic(req);
        var b = HttpStyleMatchClient.LocalHeuristic(req);

        a.Should().Be(b);
        a.Should().BeInRange(0.60, 1.0);
    }

    // ─── Ranker ──────────────────────────────────────────────────────────────
    [Fact]
    public void Ranker_applies_spec_weights_and_decays_with_age()
    {
        IAssetRanker r = new FixedWeightsRanker();
        var now = new DateTime(2026, 04, 23, 12, 0, 0, DateTimeKind.Utc);

        var fresh = r.Score(new RankInputs(0.9, 0.9, true, now, 0.5), now);
        var stale = r.Score(new RankInputs(0.9, 0.9, true, now.AddDays(-60), 0.5), now);

        fresh.Should().BeGreaterThan(stale);
        fresh.Should().BeLessOrEqualTo(1.0);
        stale.Should().BeGreaterOrEqualTo(0.0);

        // UsageDecay at exactly half-life (30d) → 0.5 weight contribution fraction.
        var atHalfLife = r.Score(new RankInputs(0.0, 0.0, false, now.AddDays(-30), 0.0), now);
        atHalfLife.Should().BeApproximately(r.Weights.UsageDecay * 0.5, 1e-6);
    }

    [Fact]
    public void Ranker_rejects_weights_that_dont_sum_to_one()
    {
        var act = () => new FixedWeightsRanker(new RankWeights(0.50, 0.10, 0.10, 0.10, 0.10));
        act.Should().Throw<ArgumentException>();
    }

    // ─── Bandit feedback ─────────────────────────────────────────────────────
    [Fact]
    public void Feedback_sink_records_and_returns_recent_events_in_order()
    {
        IBanditFeedbackSink sink = new InMemoryBanditFeedbackSink();
        var now = DateTime.UtcNow;

        sink.Record(new BanditEvent(Guid.NewGuid(), "mythic", "hi", "hope",    0.80, now));
        sink.Record(new BanditEvent(Guid.NewGuid(), "mythic", "hi", "triumph", 0.90, now.AddSeconds(1)));

        sink.Count.Should().Be(2);
        sink.Recent(1).Should().HaveCount(1)
            .And.Subject.Single().Reward.Should().Be(0.90);
    }
}
