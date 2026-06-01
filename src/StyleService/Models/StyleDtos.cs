using System.Text.Json.Serialization;
using SharedLibrary.Enums;
using SharedLibrary.Models.World;

namespace StyleService.Models;

// ─────────────────────────────────────────────────────────────────────────────
// StyleService DTOs. Public StyleProfile contract lives in SharedLibrary so
// every other V3.1 service (AssetFactory, Timeline, Render) can round-trip it
// without pulling this project as a reference.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Request to resolve a <see cref="StyleProfile"/> from semantic context.</summary>
public sealed class ResolveStyleRequest
{
    public Niche?   Niche    { get; set; }
    public Language? Language { get; set; }
    public string?  Audience { get; set; }   // e.g. "rural", "urban", "kids"
    public string?  Mood     { get; set; }   // e.g. "warm", "tense", "devotional"
    public string?  Override { get; set; }   // explicit preset id (bypasses rules)
}

/// <summary>A candidate asset described by tags + a sampled palette (hex colors).</summary>
public sealed class CandidateAsset
{
    public string?                    AssetId    { get; set; }
    public IReadOnlyList<string>      Tags       { get; set; } = Array.Empty<string>();
    /// <summary>Up to 6 dominant colors, each "#RRGGBB".</summary>
    public IReadOnlyList<string>      PaletteHex { get; set; } = Array.Empty<string>();
}

/// <summary>Request for <c>POST /score</c>. Caller supplies a candidate and either a profile or its id.</summary>
public sealed class ScoreStyleRequest
{
    public CandidateAsset Candidate { get; set; } = new();

    /// <summary>Profile to match against. Either <see cref="ProfileId"/> or <see cref="Profile"/> is required.</summary>
    public string?        ProfileId { get; set; }
    public StyleProfile?  Profile   { get; set; }
}

/// <summary>Breakdown of the heuristic score.</summary>
public sealed class ScoreStyleResponse
{
    public string ProfileId     { get; set; } = string.Empty;
    public double StyleMatch    { get; set; }    // 0..1
    public double TagMatch      { get; set; }    // 0..1
    public double PaletteMatch  { get; set; }    // 0..1
    public string Engine        { get; set; } = "heuristic-v1";

    [JsonPropertyName("reasons")]
    public IReadOnlyList<string> Reasons { get; set; } = Array.Empty<string>();
}
