// Bharat Cinema OS · Tier 2.17 · Stream07 World/Narrative records.
//
// Stage-1 substrate for E39 CMR + E43 NES + downstream world-DAG
// ledger. Pure-deterministic primitives. Sealed primary-ctor only.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Stream07.V1;

public sealed record StoryNode(
    string StoryNodeId,
    int    BeatIndex,
    string StoryPathHashBlake2b)
{
    public const string SchemaTag = "cinema.stream07.story-node.v1";
}

public sealed record NarrativeBeat(
    string  Schema,
    string  BeatId,
    string  StoryNodeId,
    int     BeatIndex,
    IReadOnlyList<string> CharacterIds,
    double  EmotionalCharge,
    string  PrevBeatHashBlake2b,
    string  BeatHashBlake2b,
    string  SignatureHex)
{
    public const string SchemaTag       = "cinema.stream07.beat.v1";
    public const string GenesisPrevHash = "";
    public const double ChargeMin       = -1.0;
    public const double ChargeMax       =  1.0;
}

public sealed record CharacterPressureEntry(
    string CharacterId,
    double Pressure)
{
    public const string SchemaTag = "cinema.stream07.pressure.v1";
    public const double PressureMin = -1.0;
    public const double PressureMax =  1.0;
}

public sealed record WorldState(
    string Schema,
    string WorldStateId,
    IReadOnlyList<NarrativeBeat> Beats,
    int    BeatCount,
    IReadOnlyList<CharacterPressureEntry> CharacterPressures,
    int    CharacterCount,
    string PressureMapHashBlake2b,
    string WorldHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.stream07.world-state.v1";
}
