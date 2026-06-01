// Bharat Cinema OS · N2 sub-step N2.1 · Render tier dimensions.
//
// Pure-static lookup. Width × Height × FrameRate per tier.
// All five tiers ship at 24 fps (cinema standard). Width/Height
// pinned by G-N2-1 so accidental edits trigger a red gate.

using System;

namespace SharedLibrary.Intelligence.Render.V1.Tier;

public static class RenderTierDimensions
{
    public const int CinemaFps = 24;

    public static int Width(string tier) => tier switch
    {
        RenderTier.T720  => 1280,
        RenderTier.T1080 => 1920,
        RenderTier.T2K   => 2560,
        RenderTier.T4K   => 3840,
        RenderTier.T8K   => 7680,
        _ => throw new InvalidOperationException($"cinema.render.tier|tier-unknown:{tier}"),
    };

    public static int Height(string tier) => tier switch
    {
        RenderTier.T720  => 720,
        RenderTier.T1080 => 1080,
        RenderTier.T2K   => 1440,
        RenderTier.T4K   => 2160,
        RenderTier.T8K   => 4320,
        _ => throw new InvalidOperationException($"cinema.render.tier|tier-unknown:{tier}"),
    };

    public static int FrameRate(string tier) => RenderTier.IsKnown(tier)
        ? CinemaFps
        : throw new InvalidOperationException($"cinema.render.tier|tier-unknown:{tier}");

    /// <summary>Stable rank for deterministic sorting (T720=0 .. T8K=4).</summary>
    public static int Rank(string tier) => tier switch
    {
        RenderTier.T720  => 0,
        RenderTier.T1080 => 1,
        RenderTier.T2K   => 2,
        RenderTier.T4K   => 3,
        RenderTier.T8K   => 4,
        _ => throw new InvalidOperationException($"cinema.render.tier|tier-unknown:{tier}"),
    };

    public static readonly string[] AllTiersByRank =
    [
        RenderTier.T720, RenderTier.T1080, RenderTier.T2K, RenderTier.T4K, RenderTier.T8K
    ];
}
