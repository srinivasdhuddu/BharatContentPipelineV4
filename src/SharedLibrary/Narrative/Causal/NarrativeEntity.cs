using System;

namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16 — unified causal entity. Replaces the old
/// "characters are the only thing that move story" assumption: a thunderstorm,
/// a horse, or a derailed train can now be a first-class influence source.
/// </summary>
/// <param name="Id">Stable, human-readable id (e.g. "ent_storm", "char_arjun"). Unique within a graph.</param>
/// <param name="Name">Display name.</param>
/// <param name="Type">Locked species — see <see cref="EntityType"/>.</param>
/// <param name="Profile">Static personality (see <see cref="InfluenceProfile"/>).</param>
public sealed record NarrativeEntity(
    string Id,
    string Name,
    EntityType Type,
    InfluenceProfile Profile)
{
    public static NarrativeEntity Create(string id, string name, EntityType type, InfluenceProfile profile)
    {
        if (string.IsNullOrWhiteSpace(id))   throw new ArgumentException("id is required.",   nameof(id));
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("name is required.", nameof(name));
        if (profile is null)                 throw new ArgumentNullException(nameof(profile));
        return new NarrativeEntity(id, name, type, profile);
    }
}
