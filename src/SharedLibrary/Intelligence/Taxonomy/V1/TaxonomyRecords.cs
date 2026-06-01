// Bharat Cinema OS · Tier 4.2 · 9-Dial Taxonomy substrate.
//
// Dial-1 GenreId already lives in
// SharedLibrary.Intelligence.GenrePolicy.V1 (cardinality 12).
// This file ships the remaining 8 dial enums plus the joint
// TaxonomySelection record + signer.
//
// Append-only contract: every dial enum has a contiguous ordinal range
// (specified per-dial). Adding a new value at the END of the range is
// the ONLY structurally-permitted change; reordering or deleting is a
// regression caught by the lock gate.

namespace SharedLibrary.Intelligence.Taxonomy.V1;

public enum AudienceId
{
    Kids   = 1,
    Family = 2,
    Teen   = 3,
    Adult  = 4,
    Senior = 5,
}

public enum ExperienceId
{
    Linear      = 1,
    Reactive    = 2,
    Branching   = 3,
    Adaptive    = 4,
    Generative  = 5,
    Interactive = 6,
}

public enum FormatId
{
    F00 = 0,  F01 = 1,  F02 = 2,  F03 = 3,  F04 = 4,
    F05 = 5,  F06 = 6,  F07 = 7,  F08 = 8,  F09 = 9,
    F10 = 10, F11 = 11, F12 = 12, F13 = 13, F14 = 14,
    F15 = 15, F16 = 16, F17 = 17, F18 = 18, F19 = 19,
    F20 = 20, F21 = 21, F22 = 22, F23 = 23, F24 = 24,
    F25 = 25, F26 = 26, F27 = 27, F28 = 28, F29 = 29,
    F30 = 30,
}

public enum DurationId
{
    Short   = 1,
    Reel    = 2,
    Episode = 3,
    Film    = 4,
    Long    = 5,
}

public enum LanguageNativityLane
{
    Lane01 = 1,  Lane02 = 2,  Lane03 = 3,  Lane04 = 4,  Lane05 = 5,
    Lane06 = 6,  Lane07 = 7,  Lane08 = 8,  Lane09 = 9,  Lane10 = 10,
    Lane11 = 11, Lane12 = 12, Lane13 = 13, Lane14 = 14, Lane15 = 15,
    Lane16 = 16, Lane17 = 17,
}

public enum VoiceFamilyId
{
    V01 = 1,  V02 = 2,  V03 = 3,  V04 = 4,  V05 = 5,
    V06 = 6,  V07 = 7,  V08 = 8,  V09 = 9,  V10 = 10,
    V11 = 11, V12 = 12, V13 = 13, V14 = 14, V15 = 15,
    V16 = 16, V17 = 17, V18 = 18, V19 = 19, V20 = 20,
    V21 = 21, V22 = 22, V23 = 23, V24 = 24, V25 = 25,
    V26 = 26, V27 = 27, V28 = 28, V29 = 29, V30 = 30,
    V31 = 31, V32 = 32, V33 = 33, V34 = 34, V35 = 35,
    V36 = 36, V37 = 37, V38 = 38, V39 = 39, V40 = 40,
    V41 = 41, V42 = 42, V43 = 43, V44 = 44,
}

public enum ChannelId
{
    C01 = 1,  C02 = 2,  C03 = 3,  C04 = 4,
    C05 = 5,  C06 = 6,  C07 = 7,  C08 = 8,
    C09 = 9,  C10 = 10, C11 = 11, C12 = 12,
}

public enum CulturalLaneId
{
    DefaultLane = 1,
}

public sealed record TaxonomySelection(
    string                                              Schema,
    SharedLibrary.Intelligence.GenrePolicy.V1.GenreId   Genre,
    int                                                 GenreOrdinal,
    AudienceId                                          Audience,
    int                                                 AudienceOrdinal,
    ExperienceId                                        Experience,
    int                                                 ExperienceOrdinal,
    FormatId                                            Format,
    int                                                 FormatOrdinal,
    DurationId                                          Duration,
    int                                                 DurationOrdinal,
    LanguageNativityLane                                Language,
    int                                                 LanguageOrdinal,
    VoiceFamilyId                                       Voice,
    int                                                 VoiceOrdinal,
    ChannelId                                           Channel,
    int                                                 ChannelOrdinal,
    CulturalLaneId                                      CulturalLane,
    int                                                 CulturalLaneOrdinal,
    string                                              ContentIdBlake2b,
    string                                              SelectionHashBlake2b,
    string                                              SignatureHex)
{
    public const string SchemaTag    = "cinema.taxonomy.selection.v1";
    public const int    DialCount    = 9;
}
