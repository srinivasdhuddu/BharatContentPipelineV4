// RCOS-INFRA-3 (KAN-347) — Legacy stub generator shims.
//
// These four classes existed before RCOS-INFRA-3 replaced the asset
// pipeline with provider-aware generators. They are NO LONGER REGISTERED
// in Program.cs and MUST NOT be used by production code — the new
// ImageAssetGenerator / SpriteAssetGenerator / VideoAssetGenerator /
// AudioAssetGenerator branch on AssetFactory:<kind>:Provider config
// and fail honestly with cinema.asset.provider.unavailable.v1 receipts
// when no real provider is wired.
//
// The shims are retained ONLY so the existing integration-test scaffold
// continues to compile during brother's standing build-phase rule
// ("skip the testing phase, but never skip functionality"). They emit
// deterministic bytes purely as a function of (request, seed) so
// any test that still references them stays compile-stable.
//
// Tests that exercise the honest-failure path use the production
// generators directly with explicit IConfiguration values.

namespace AssetFactoryService.Services.Generators;

/// <summary>Legacy test-only stub. Not registered in production DI.</summary>
[Obsolete("Replaced by ImageAssetGenerator in RCOS-INFRA-3 (KAN-347). Retained for test compile-compat only; never register in production DI.")]
public sealed class StubImageGenerator : IAssetGenerator
{
    public IReadOnlyCollection<string> Categories { get; } =
        new[] { "image", "environment", "background", "prop" };
    public Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct)
    {
        var (p, h) = StubBytes.Make("image", req, promptSuffix, seed);
        return Task.FromResult(new GeneratorOutput("image/png", p, h, seed));
    }
}

/// <summary>Legacy test-only stub. Not registered in production DI.</summary>
[Obsolete("Replaced by SpriteAssetGenerator in RCOS-INFRA-3 (KAN-347). Retained for test compile-compat only; never register in production DI.")]
public sealed class StubSpriteGenerator : IAssetGenerator
{
    public IReadOnlyCollection<string> Categories { get; } = new[] { "sprite", "character" };
    public Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct)
    {
        var (p, h) = StubBytes.Make("sprite", req, promptSuffix, seed);
        return Task.FromResult(new GeneratorOutput("image/svg", p, h, seed));
    }
}

/// <summary>Legacy test-only stub. Not registered in production DI.</summary>
[Obsolete("Replaced by VideoAssetGenerator in RCOS-INFRA-3 (KAN-347). Retained for test compile-compat only; never register in production DI.")]
public sealed class StubVideoGenerator : IAssetGenerator
{
    public IReadOnlyCollection<string> Categories { get; } = new[] { "video", "clip" };
    public Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct)
    {
        var (p, h) = StubBytes.Make("video", req, promptSuffix, seed);
        return Task.FromResult(new GeneratorOutput("video/mp4", p, h, seed));
    }
}

/// <summary>Legacy test-only stub. Not registered in production DI.</summary>
[Obsolete("Replaced by AudioAssetGenerator in RCOS-INFRA-3 (KAN-347). Retained for test compile-compat only; never register in production DI.")]
public sealed class StubAudioGenerator : IAssetGenerator
{
    public IReadOnlyCollection<string> Categories { get; } = new[] { "voice", "audio", "sfx" };
    public Task<GeneratorOutput> GenerateAsync(FactoryRequest req, string promptSuffix, long seed, CancellationToken ct)
    {
        var (p, h) = StubBytes.Make("audio", req, promptSuffix, seed);
        return Task.FromResult(new GeneratorOutput("audio/wav", p, h, seed));
    }
}
