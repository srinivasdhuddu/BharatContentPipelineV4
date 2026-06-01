using SharedLibrary.Enums;

namespace SceneIntelligenceService.Services;

// ─── Verb ontology ───────────────────────────────────────────────────────────
public sealed record VerbProfile(
    string Verb,
    MovementIntensity Intensity,
    bool RequiresInteraction,
    bool RequiresPhysics,
    string Easing);

public interface IVerbOntology
{
    VerbProfile Resolve(string verb);
    IReadOnlyCollection<string> KnownVerbs { get; }
}

/// <summary>
/// Deterministic seeded ontology. Unknown verbs return a safe "static" profile
/// so callers never crash, but downstream planners can still flag them for review.
/// </summary>
public sealed class SeededVerbOntology : IVerbOntology
{
    private static readonly Dictionary<string, VerbProfile> _table = new(StringComparer.OrdinalIgnoreCase)
    {
        // Locomotion
        ["walk"]    = new("walk",    MovementIntensity.Subtle,   false, true,  "easeInOutQuad"),
        ["walks"]   = new("walks",   MovementIntensity.Subtle,   false, true,  "easeInOutQuad"),
        ["run"]     = new("run",     MovementIntensity.Vigorous, false, true,  "easeInCubic"),
        ["runs"]    = new("runs",    MovementIntensity.Vigorous, false, true,  "easeInCubic"),
        ["sprint"]  = new("sprint",  MovementIntensity.Extreme,  false, true,  "easeInCubic"),
        ["sprints"] = new("sprints", MovementIntensity.Extreme,  false, true,  "easeInCubic"),
        ["jump"]    = new("jump",    MovementIntensity.Vigorous, false, true,  "easeOutCubic"),
        ["jumps"]   = new("jumps",   MovementIntensity.Vigorous, false, true,  "easeOutCubic"),
        ["fall"]    = new("fall",    MovementIntensity.Vigorous, false, true,  "easeInQuad"),
        ["falls"]   = new("falls",   MovementIntensity.Vigorous, false, true,  "easeInQuad"),
        // Interaction
        ["speak"]   = new("speak",   MovementIntensity.Subtle,   true,  false, "linear"),
        ["speaks"]  = new("speaks",  MovementIntensity.Subtle,   true,  false, "linear"),
        ["talks"]   = new("talks",   MovementIntensity.Subtle,   true,  false, "linear"),
        ["hug"]     = new("hug",     MovementIntensity.Moderate, true,  false, "easeInOutSine"),
        ["hugs"]    = new("hugs",    MovementIntensity.Moderate, true,  false, "easeInOutSine"),
        ["fight"]   = new("fight",   MovementIntensity.Extreme,  true,  true,  "easeInOutCubic"),
        ["fights"]  = new("fights",  MovementIntensity.Extreme,  true,  true,  "easeInOutCubic"),
        ["pray"]    = new("pray",    MovementIntensity.Subtle,   false, false, "easeInOutSine"),
        ["prays"]   = new("prays",   MovementIntensity.Subtle,   false, false, "easeInOutSine"),
        // Posture / static
        ["stand"]   = new("stand",   MovementIntensity.Still,    false, false, "linear"),
        ["stands"]  = new("stands",  MovementIntensity.Still,    false, false, "linear"),
        ["sit"]     = new("sit",     MovementIntensity.Still,    false, false, "easeOutQuad"),
        ["sits"]    = new("sits",    MovementIntensity.Still,    false, false, "easeOutQuad"),
        ["sleep"]   = new("sleep",   MovementIntensity.Still,    false, false, "linear"),
        ["sleeps"]  = new("sleeps",  MovementIntensity.Still,    false, false, "linear"),
        // Nature / environment
        ["rain"]    = new("rain",    MovementIntensity.Moderate, false, true,  "linear"),
        ["rains"]   = new("rains",   MovementIntensity.Moderate, false, true,  "linear"),
        ["flow"]    = new("flow",    MovementIntensity.Moderate, false, true,  "linear"),
        ["flows"]   = new("flows",   MovementIntensity.Moderate, false, true,  "linear"),
        ["burn"]    = new("burn",    MovementIntensity.Moderate, false, true,  "linear"),
        ["burns"]   = new("burns",   MovementIntensity.Moderate, false, true,  "linear"),
    };

    private static readonly VerbProfile _fallback =
        new("unknown", MovementIntensity.Still, false, false, "linear");

    public VerbProfile Resolve(string verb)
        => _table.TryGetValue(verb?.Trim() ?? "", out var p) ? p : _fallback with { Verb = verb ?? "unknown" };

    public IReadOnlyCollection<string> KnownVerbs => _table.Keys;
}
