// Bharat Cinema OS · Tier 4.7 · Multilingual Lipsync contract.
//
// Charter (Runtime 1, Output Matrix §4): phoneme-driven viseme
// blending against ARKit-52+ shape keys, language-INVARIANT timeline
// (same schedule across all 17 nativity lanes — only the underlying
// audio + VoiceDnaHash change).
//
// Substrate v1:
//   VisemeId enum: 40 canonical visemes V01..V40 (IPA + Bharatanatyam
//     gesture references, opaque ordinals — additive append-only).
//   LipsyncEvent: (time_ms, visemeId, duration_ms).
//   MultilingualLipsyncSchedule: bound to (BeatIndex,
//     RenderedTextSha256); same schedule reused for every language —
//     IdentityHash analogue.
//   PhonemeToVisemeMap: per VoiceDnaHash, signed.
//   LipsyncAligner: tolerance check against observed events.
//
// Charter Ns:
//   cinema.lipsync.phoneme.map
//   cinema.lipsync.schedule
//   cinema.lipsync.aligner

namespace SharedLibrary.Intelligence.Lipsync.V1;

public enum VisemeId
{
    V01 = 1,  V02 = 2,  V03 = 3,  V04 = 4,  V05 = 5,  V06 = 6,  V07 = 7,  V08 = 8,
    V09 = 9,  V10 = 10, V11 = 11, V12 = 12, V13 = 13, V14 = 14, V15 = 15, V16 = 16,
    V17 = 17, V18 = 18, V19 = 19, V20 = 20, V21 = 21, V22 = 22, V23 = 23, V24 = 24,
    V25 = 25, V26 = 26, V27 = 27, V28 = 28, V29 = 29, V30 = 30, V31 = 31, V32 = 32,
    V33 = 33, V34 = 34, V35 = 35, V36 = 36, V37 = 37, V38 = 38, V39 = 39, V40 = 40,
}

public sealed record LipsyncEvent(
    long      StartTimeMs,
    long      DurationMs,
    VisemeId  Viseme,
    int       VisemeOrdinal)
{
    public const long MinDurationMs = 1;
    public const long MaxDurationMs = 5_000;
}

public sealed record MultilingualLipsyncSchedule(
    string                                           Schema,
    long                                             BeatIndex,
    string                                           RenderedTextSha256,
    System.Collections.Generic.IReadOnlyList<LipsyncEvent> Events,
    long                                             TotalDurationMs,
    string                                           ContentIdBlake2bHex,
    string                                           ScheduleHashBlake2bHex,
    string                                           SignatureHex)
{
    public const string SchemaTag       = "cinema.lipsync.schedule.v1";
    public const int    MinEventCount   = 1;
    public const int    VisemeCount     = 40;
}

public sealed record PhonemeToVisemeMap(
    string                                              Schema,
    string                                              VoiceDnaHashHex,
    System.Collections.Generic.IReadOnlyList<string>   PhonemeTokens,
    System.Collections.Generic.IReadOnlyList<VisemeId> VisemeForPhoneme,
    string                                              MapHashBlake2bHex,
    string                                              SignatureHex)
{
    public const string SchemaTag       = "cinema.lipsync.phoneme.map.v1";
    public const int    HashHexBytes    = 64;
    public const int    MinPhonemeCount = 1;
}
