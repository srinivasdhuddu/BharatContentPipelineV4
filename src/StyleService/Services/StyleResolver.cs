using SharedLibrary.Enums;
using SharedLibrary.Models.World;
using StyleService.Models;

namespace StyleService.Services;

/// <summary>Maps a resolve request to a <see cref="StyleProfile"/> preset.</summary>
public interface IStyleResolver
{
    ResolveResult Resolve(ResolveStyleRequest request);
}

public sealed record ResolveResult(StyleProfile Profile, string ChosenPresetId, IReadOnlyList<string> Reasons);

/// <summary>
/// Deterministic rule-based resolver. Produces a preset by scoring each preset
/// on niche + mood affinity, with an explicit override short-circuit. This
/// service is intentionally dumb and stateless — the full learning loop lives
/// in the AssetFactory ranker (Slice 5), not here.
/// </summary>
public sealed class StyleResolver : IStyleResolver
{
    private readonly IStyleProfileRegistry _registry;
    private const string DefaultPresetId = "warm_rural_cartoon_flat";

    public StyleResolver(IStyleProfileRegistry registry) => _registry = registry;

    public ResolveResult Resolve(ResolveStyleRequest request)
    {
        var reasons = new List<string>();

        // 1) Explicit override wins.
        if (!string.IsNullOrWhiteSpace(request.Override))
        {
            var forced = _registry.ById(request.Override!);
            if (forced is not null)
            {
                reasons.Add($"override -> {forced.Profile.Id}");
                return new ResolveResult(forced.Profile, forced.Profile.Id, reasons);
            }
            reasons.Add($"override '{request.Override}' not found, falling back to rules");
        }

        var mood = request.Mood?.Trim().ToLowerInvariant();
        var nicheName = request.Niche?.ToString();

        // 2) Score every preset. Track whether any preset got a real (non-bias) hit.
        StyleProfilePreset? best = null;
        var bestScore = double.MinValue;
        var anyRealHit = false;
        foreach (var p in _registry.All)
        {
            var score = 0.0;
            var realHit = false;

            if (nicheName is not null &&
                p.NicheAffinity.Contains(nicheName, StringComparer.OrdinalIgnoreCase))
            {
                score += 0.6;
                realHit = true;
            }

            if (mood is not null &&
                p.MoodAffinity.Contains(mood, StringComparer.OrdinalIgnoreCase))
            {
                score += 0.3;
                realHit = true;
            }

            // Tiny tiebreaker so selection is stable and deterministic.
            score += DeterministicBias(p.Profile.Id);

            if (realHit) anyRealHit = true;

            if (score > bestScore)
            {
                bestScore = score;
                best = p;
            }
        }

        if (best is null || !anyRealHit)
        {
            var fallback = _registry.ById(DefaultPresetId)!;
            reasons.Add($"no affinity match, default -> {fallback.Profile.Id}");
            return new ResolveResult(fallback.Profile, fallback.Profile.Id, reasons);
        }

        reasons.Add($"best affinity (score={bestScore:0.00}) -> {best.Profile.Id}");
        return new ResolveResult(best.Profile, best.Profile.Id, reasons);
    }

    // Small, stable, sub-0.01 bias so equally-scored presets resolve deterministically.
    private static double DeterministicBias(string id) =>
        (id.GetHashCode() & 0x7FFFFFFF) % 1000 / 1_000_000.0;
}
