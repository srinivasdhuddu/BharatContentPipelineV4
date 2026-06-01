// Bharat Cinema OS · Tier 2.15 · Pae V2 PCDU lift records.
//
// Lifts Pae V1 procedural archetypes (humanoid/quadruped/reptile/bird/
// prop/material/scene-composer — 7 kinds total) into the PCDU
// content-addressed DAG. Each archetype produces a Cid =
// Blake2b-256(kind || inputsHash || manifestHash). Bundle pins all 7
// kinds in ordinal order and chains them via prev-hash. Sealed
// primary-ctor only.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Pae.V2;

public enum PaeArchetypeKind
{
    Humanoid       = 0,
    Quadruped      = 1,
    Reptile        = 2,
    Bird           = 3,
    Prop           = 4,
    Material       = 5,
    SceneComposer  = 6,
}

public sealed record PaeV2ArchetypeReceipt(
    string           Schema,
    PaeArchetypeKind Kind,
    string           KindName,
    int              KindOrdinal,
    string           ProceduralInputsHashBlake2b,
    string           AssetManifestHashBlake2b,
    string           ContentIdBlake2b,
    string           PrevContentIdBlake2b,
    string           ReceiptHashBlake2b,
    string           SignatureHex)
{
    public const string SchemaTag = "cinema.pae.v2.archetype.v1";
    public const string GenesisPrevCid = "";
}

public sealed record PaeV2PcduLiftBundle(
    string Schema,
    IReadOnlyList<PaeV2ArchetypeReceipt> Archetypes,
    int    ArchetypeCount,
    string ArchetypeListHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag           = "cinema.pae.v2.pcdu-lift.v1";
    public const int    LockedArchetypeCount = 7;
}
