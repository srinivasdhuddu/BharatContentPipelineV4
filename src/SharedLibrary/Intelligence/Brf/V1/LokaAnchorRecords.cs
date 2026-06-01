// Bharat Cinema OS · Tier 5.1 · BRF Phase 25 — Quarantine and retype
// the 12 outer Lokas onto the signed Bhāva-Kshetra (BRF) manifold.
//
// Source of truth: BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md
// §7.1 "The twelve outer lokas (places, rasa-typed)".
// File 13 §7.1 table is BYTE-IDENTICAL preserved (Law 15) — this
// substrate only RETYPES the table onto signed records, never deletes
// or rewrites the prose.
//
// Substrate scope (Phase 25):
//   - LokaAnchorId enum (12 closed values, ordinals 1..12)
//   - sealed LokaAnchor record with 9-dimensional RasaDominance
//     vector (one value per EmotionFieldId channel), L1=1 ± 1e-6
//   - sealed LokaManifest record carrying all 12 anchors
//   - signer + verifier (charter RSA D=2753 E=17 N=3233)
//
// Tier 5.2 (Phase 26) WILL tighten the TerrainArchetypeRef string into
// a closed Σ≤24 enum; this version stores a non-empty token (additive
// per Law 15 — Phase 26 extends, never breaks the v1 schema).

namespace SharedLibrary.Intelligence.Brf.V1;

public enum LokaAnchorId
{
    Vrindavan   =  1,
    Ayodhya     =  2,
    Kurukshetra =  3,    // FORBIDDEN-LITERAL-ALLOWED: closed LokaAnchorId enum member (Law 15 byte-identical preserve of File 13 §7.1 table).
    Mathura     =  4,
    Himalaya    =  5,
    Kailasa     =  6,
    Vaikuntha   =  7,
    Lanka       =  8,
    Patala      =  9,
    Vana        = 10,  // Forest
    Grama       = 11,  // Village
    Utsava      = 12,  // Festival square
}

/// <summary>
/// A signed anchor pinning a single outer Loka onto the Bhāva-Kshetra
/// manifold. Carries closed-form, deterministic, audit-replayable
/// declarations — NO learned weights, NO LLM at any seam.
///
/// Schema invariants (enforced at Mint AND re-checked at Verify):
///   • RasaDominance dictionary holds EXACTLY 9 entries — one per
///     EmotionFieldId (Bhaya..Shringara).
///   • Σ |RasaDominance[k]| = 1.0 ± 1e-6 (L1-normalised mixture).
///   • Each value ∈ [0, 1] (no negatives, no NaN/Inf).
///   • FieldBias / PressureBias ∈ [-1, +1].
///   • CulturalLaneId is a valid Tier 4.2 nativity-lane enum value.
///   • TerrainArchetypeRef non-blank string (Phase 26 will close the
///     enum and tighten this constraint).
/// </summary>
public sealed record LokaAnchor(
    string                                                                                          Schema,
    LokaAnchorId                                                                                    Loka,
    int                                                                                             Ordinal,
    System.Collections.Generic.IReadOnlyDictionary<
        SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId, double>                                  RasaDominance,
    double                                                                                          FieldBias,
    double                                                                                          PressureBias,
    string                                                                                          TerrainArchetypeRef,
    SharedLibrary.Intelligence.Taxonomy.V1.LanguageNativityLane                                     CulturalLane,
    string                                                                                          AnchorHashBlake2bHex,
    string                                                                                          SignatureHex)
{
    public const string SchemaTag        = "cinema.world.brf.anchor.v1";
    public const int    HashHexBytes     = 64;
    public const int    RasaChannelCount = 9;
    public const double L1Target         = 1.0;
    public const double L1Tolerance      = 1e-6;
    public const double ChannelMin       = 0.0;
    public const double ChannelMax       = 1.0;
    public const double BiasMin          = -1.0;
    public const double BiasMax          = +1.0;
}

/// <summary>
/// Closed manifest of the 12 outer Lokas. Anchors MUST appear in
/// strictly-ascending LokaAnchorId.Ordinal order (1..12). Manifest
/// hash + signature are independent of any individual anchor's sig.
/// </summary>
public sealed record LokaManifest(
    string                                                          Schema,
    System.Collections.Generic.IReadOnlyList<LokaAnchor>            Anchors,
    string                                                          ManifestHashBlake2bHex,
    string                                                          SignatureHex)
{
    public const string SchemaTag         = "cinema.world.brf.loka.manifest.v1";
    public const int    AnchorCardinality = 12;
}
