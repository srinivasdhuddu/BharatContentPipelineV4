namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16 — Causal Entity Layer / UNPE-lite (closes critic-response gap G4).
///
/// <para>
/// The four locked species of <see cref="NarrativeEntity"/>. The
/// <see cref="InteractionRuleRegistry"/> is keyed by (SourceType × TargetType),
/// so any new value here would break locked priority — extension is a
/// versioned migration, not a casual edit.
/// </para>
/// </summary>
public enum EntityType
{
    /// <summary>Person, character, named role.</summary>
    Human    = 0,
    /// <summary>Sentient non-human creature (dog, horse, monkey…).</summary>
    Animal   = 1,
    /// <summary>Environmental force (storm, wave, fire, wind, flood).</summary>
    Nature   = 2,
    /// <summary>Inanimate object that nonetheless influences a beat (gun, train, machine).</summary>
    Material = 3,
}

/// <summary>BNOS Commit 16 — locked tag keys used to declare entity participation on a node payload.</summary>
public static class CausalTagKeys
{
    /// <summary>Comma-separated list of entity ids active in this beat (the propagator's sources).</summary>
    public const string EntitySources = "entity.sources";
}
