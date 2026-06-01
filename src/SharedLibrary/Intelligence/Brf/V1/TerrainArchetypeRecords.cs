// Bharat Cinema OS · Tier 5.2 · BRF Phase 26 — Terrain Archetype
// Library (BE-18-PREP).
//
// Closed Σ ≤ 24 terrain archetypes. Phase-25 LokaAnchors will resolve
// (per Tier 5.2b wiring) to (archetypeId, surfaceSkinId) pairs without
// duplicating geometry skeletons. Authored 5–6× cost-cut on
// genre × loka partition.
//
// LAW 15 ADDITIVE: this file does NOT touch Phase-25 LokaAnchor records.
// Phase-25 anchors continue to use the loose `TerrainArchetypeRef`
// string slot; a future small additive wiring pass can tighten ANY
// known-vocabulary string against this enum without breaking signatures.
//
// Charter: closed enum at 24, sealed records primary-ctor only,
// charter RSA D=2753 E=17 N=3233, Ns "cinema.world.brf.archetype".

namespace SharedLibrary.Intelligence.Brf.V1;

/// <summary>
/// Closed library of terrain skeletons. Hard ceiling: 24.
/// Adding a 25th would break the cost-cut contract; Tier-5.2 lock gate
/// pins <c>Enum.GetValues</c> length at exactly 24.
/// </summary>
public enum TerrainArchetypeId
{
    Grove          =  1,
    Peak           =  2,
    Fortress       =  3,
    Riverbank      =  4,
    Ruin           =  5,
    UrbanGrid      =  6,
    Cave           =  7,
    Ocean          =  8,
    Desert         =  9,
    Vault          = 10,
    Threshold      = 11,
    Court          = 12,
    Hearth         = 13,
    Battlefield    = 14,
    TempleSanctum  = 15,
    Marketplace    = 16,
    Forest         = 17,
    Rooftop        = 18,
    Tunnel         = 19,
    Bridge         = 20,
    Workshop       = 21,
    Schoolyard     = 22,
    Hospital       = 23,
    Studio         = 24,
}

/// <summary>
/// Reaction-handle slot indices — 8 channels per archetype that downstream
/// BRF projection / liminal-activation layers can bind cosmetic and
/// behavioural overlays into without modifying the geometry skeleton.
/// </summary>
public enum ReactionHandleSlot
{
    LightTemperature    = 1,
    AmbientBedFrequency = 2,
    ParticleDensity     = 3,
    ShadowGain          = 4,
    ReverbTailMs        = 5,
    MotifFragmentRef    = 6,
    CostumeColorBleed   = 7,
    SilenceDensity      = 8,
}

/// <summary>
/// One terrain archetype declaration. Skeleton + base scatter +
/// reaction-handle bindings — no LLM, no learned weights.
/// </summary>
public sealed record TerrainArchetype(
    string                                                                  Schema,
    TerrainArchetypeId                                                      Archetype,
    int                                                                     Ordinal,
    string                                                                  GeometrySkeletonRef,
    string                                                                  BaseScatterRulesRef,
    System.Collections.Generic.IReadOnlyDictionary<ReactionHandleSlot,string> ReactionHandleBindings,
    string                                                                  ArchetypeHashBlake2bHex,
    string                                                                  SignatureHex)
{
    public const string SchemaTag         = "cinema.world.brf.archetype.v1";
    public const int    HardCeiling       = 24;
    public const int    ReactionSlotCount = 8;
}

/// <summary>
/// Cosmetic / palette overlay on top of a TerrainArchetype skeleton.
/// One archetype × N surface skins = N anchors, with zero skeleton
/// duplication.
/// </summary>
public sealed record SurfaceSkin(
    string             Schema,
    string             SkinId,
    TerrainArchetypeId Archetype,
    string             PaletteHex,           // 6+ hex colours joined by '|'
    string             MaterialLutRef,
    string             AmbientBedRef,
    string             SkinHashBlake2bHex,
    string             SignatureHex)
{
    public const string SchemaTag = "cinema.world.brf.skin.v1";
}

/// <summary>
/// Library bundle: all 24 archetypes + a free-shape list of skins. The
/// manifest signs over the ordered archetype hashes and the ordered
/// skin hashes — additive skin additions later remint the manifest;
/// archetype list must remain length-24.
/// </summary>
public sealed record TerrainArchetypeLibrary(
    string                                                          Schema,
    System.Collections.Generic.IReadOnlyList<TerrainArchetype>      Archetypes,
    System.Collections.Generic.IReadOnlyList<SurfaceSkin>           Skins,
    string                                                          LibraryHashBlake2bHex,
    string                                                          SignatureHex)
{
    public const string SchemaTag         = "cinema.world.brf.archetype.library.v1";
    public const int    ArchetypeRequired = 24;
}
