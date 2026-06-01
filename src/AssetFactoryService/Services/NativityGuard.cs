namespace AssetFactoryService.Services;

using SharedLibrary.Intelligence.Roster.V1;

public sealed record NativityAssessment(double Score, bool Pass, string Reason);

public interface INativityGuard
{
    /// <summary>Threshold below which a generation is rejected.</summary>
    double Threshold { get; }

    /// <summary>Assess a generated payload against the declared nativity (e.g. "indian_rural").</summary>
    NativityAssessment Assess(FactoryRequest req, Generators.GeneratorOutput output);

    /// <summary>
    /// Strengthen the prompt for a retry after a failed assessment.  Returns the
    /// additional suffix to concatenate to the base prompt.
    /// </summary>
    string TightenPromptSuffix(FactoryRequest req, int attempt);
}

/// <summary>
/// Slice-5 heuristic: reads tokens from category/name/tags/nativity and scores
/// against a seeded lexicon per nativity that is now resolved through the
/// universal <see cref="INativityVocabularyRegistry"/> seam (N22 Wave N22.3 -
/// closes D5 substrate hardcoding gap). Real implementation in a later
/// slice will call CLIP against the generated image. Deterministic and offline.
/// </summary>
public sealed class HeuristicNativityGuard : INativityGuard
{
    public double Threshold => 0.70;

    private readonly INativityVocabularyRegistry _registry;

    /// <summary>
    /// Backward-compatible default ctor: binds to the bootstrap
    /// (Bharat-pilot) vocabulary registry so the 4 pre-N22 call sites
    /// (3 in AssetFactoryTests + 1 in Program.cs DI) keep producing
    /// byte-identical scores.
    /// </summary>
    public HeuristicNativityGuard()
        : this(new BharatBootstrapNativityVocabularyRegistry())
    {
    }

    public HeuristicNativityGuard(INativityVocabularyRegistry registry)
    {
        _registry = registry ?? throw new System.ArgumentNullException(nameof(registry));
    }

    public NativityAssessment Assess(FactoryRequest req, Generators.GeneratorOutput output)
    {
        if (string.IsNullOrWhiteSpace(req.Nativity))
            return new NativityAssessment(1.0, true, "no-nativity-declared");

        if (!_registry.TryGetLexicon(req.Nativity, out var vocab) || vocab is null)
            return new NativityAssessment(0.85, true, $"unknown-nativity:{req.Nativity}");

        // Pool of tokens we can inspect offline.
        var pool = new List<string> { req.Category, req.Name, req.Behavior ?? "" };
        pool.AddRange(req.Tags);
        var tokens = pool
            .SelectMany(s => (s ?? "").Split(new[] { ' ', '_', '-', ',', '.', '/' }, StringSplitOptions.RemoveEmptyEntries))
            .Select(t => t.ToLowerInvariant())
            .ToArray();

        if (tokens.Length == 0)
            return new NativityAssessment(0.5, false, "no-tokens-to-assess");

        var hits = tokens.Count(t => vocab.Contains(t));
        // Smooth floor so a single miss isn't catastrophic on tiny token sets.
        var score = Math.Clamp(0.5 + 0.5 * ((double)hits / Math.Max(3, tokens.Length)), 0.0, 1.0);

        // Style suffix hint bonus — tightening injects these.
        if ((req.Style?.PromptSuffix ?? "").Contains(req.Nativity, StringComparison.OrdinalIgnoreCase))
            score = Math.Min(1.0, score + 0.1);

        var pass = score >= Threshold;
        return new NativityAssessment(score, pass,
            pass ? $"{hits}/{tokens.Length} native tokens" : $"off-nativity ({hits}/{tokens.Length})");
    }

    public string TightenPromptSuffix(FactoryRequest req, int attempt)
    {
        var nat = req.Nativity ?? "indian";
        return attempt switch
        {
            1 => $" | strictly {nat} aesthetic, authentic cultural details, avoid western motifs",
            2 => $" | STRICT {nat} nativity, traditional clothing and setting, reject western elements, reject stock-photo look",
            _ => $" | FINAL retry: enforce {nat} nativity"
        };
    }
}
