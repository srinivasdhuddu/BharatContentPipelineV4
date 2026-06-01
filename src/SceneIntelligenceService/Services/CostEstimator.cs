using Microsoft.Extensions.Options;

namespace SceneIntelligenceService.Services;

public sealed class CostOptions
{
    public decimal UsdPerImage { get; set; } = 0.04m;
    public decimal UsdPerVideoSecond { get; set; } = 0.20m;
    public decimal UsdPerAudioSecond { get; set; } = 0.02m;
    public decimal UsdPerSprite { get; set; } = 0.03m;
    public decimal UsdPerReasoningScene { get; set; } = 0.002m;
}

public interface ICostEstimator
{
    /// <summary>Cost of generating one plan item of a given category, using fixed rates.</summary>
    decimal EstimateItem(string category, double? durationSec = null);
}

/// <summary>
/// Fixed-rate, deterministic cost estimator. Replaced by a bandit-aware estimator
/// in Slice 7 once we have publish-time retention data.
/// </summary>
public sealed class FixedRateCostEstimator : ICostEstimator
{
    private readonly CostOptions _opts;

    public FixedRateCostEstimator(IOptions<CostOptions>? opts = null)
        => _opts = opts?.Value ?? new CostOptions();

    public decimal EstimateItem(string category, double? durationSec = null)
    {
        var cat = (category ?? "").ToLowerInvariant();
        return cat switch
        {
            "image" or "background" or "environment" => _opts.UsdPerImage,
            "character" or "sprite"                  => _opts.UsdPerSprite,
            "video" or "clip"                        => _opts.UsdPerVideoSecond * (decimal)Math.Max(1.0, durationSec ?? 4.0),
            "voice" or "audio" or "sfx"              => _opts.UsdPerAudioSecond * (decimal)Math.Max(1.0, durationSec ?? 3.0),
            "reasoning"                              => _opts.UsdPerReasoningScene,
            _                                        => _opts.UsdPerImage
        };
    }
}
