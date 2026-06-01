using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.CharacterIdentities</c>. Full 4-axis identity fingerprint per ADR-0011.
/// Commit 2 shipped the stub (Id + CharacterKey + DisplayName + StyleHash + Description).
/// Commit 7b extends with the voice, appearance, and behavioural axes via additive
/// nullable columns so existing rows remain valid.
/// </summary>
public class CharacterIdentityEntity
{
    public Guid Id { get; set; }

    /// <summary>Stable id used across plans (e.g. "<char-slug>", "fisherman").</summary>
    public string CharacterKey { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Locked StyleHash per `identity-system.md` ADR-0011.</summary>
    public string StyleHash { get; set; } = string.Empty;

    /// <summary>Free-form short description seeded from the script.</summary>
    public string? Description { get; set; }

    // ── BNOS Commit 7b — full identity axes ────────────────────────────

    /// <summary>Voice axis — VoiceService preset id (e.g. "sarvam:meera").</summary>
    public string? VoicePresetId { get; set; }

    /// <summary>Appearance axis — JSON of locked visual descriptors (face, garb, props).</summary>
    public string? AppearanceJson { get; set; }

    /// <summary>Behavioural axis — JSON of locked tags (archetype, energy curve seeds, etc).</summary>
    public string? BehaviourTagsJson { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
