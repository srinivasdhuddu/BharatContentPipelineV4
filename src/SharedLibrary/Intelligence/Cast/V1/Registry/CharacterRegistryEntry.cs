// Bharat Cinema OS · Phase U (Universal Cast Substrate) · skeleton receipt.
//
// Sealed record for a single character registry entry. This is the
// universal substrate primitive that replaces hardcoded character
// literals across Half-A per
// src/MyBrotherMemory/TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md.
//
// Identity is a Blake2b hash of (rigHash || meshHash || blendshapeHash ||
// voiceDnaHash) per BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md §2.5.
// IdentityHash MUST be invariant across all 17 nativity lanes for the
// same character (PCDU claim #11 prerequisite). Only CulturalOverlayHash
// differs per nativity.
//
// Schema tag = "cinema.cast.registry.entry.v1".
// Reason-trace Ns = "cinema.cast.registry".

namespace SharedLibrary.Intelligence.Cast.V1.Registry;

using System.Collections.Generic;

public sealed record CharacterRegistryEntry(
    string                              Schema,
    string                              CharacterId,
    string                              DisplayName,
    string                              IdentityHashBlake2b,
    string                              RigHashBlake2b,
    string                              MeshHashBlake2b,
    string                              BlendshapeSetHashBlake2b,
    string                              VoiceDnaHashBlake2b,
    IReadOnlyList<string>               PermittedActingVerbs,
    IReadOnlyDictionary<string, string> CulturalOverlayHashByNativityLane,
    IReadOnlyList<string>               PromptTemplateIds,
    string                              EntryHashBlake2b,
    string                              SignatureHex)
{
    public const string SchemaTag = "cinema.cast.registry.entry.v1";
}
