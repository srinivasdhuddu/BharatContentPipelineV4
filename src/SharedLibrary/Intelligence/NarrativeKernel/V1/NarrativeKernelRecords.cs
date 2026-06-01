// Bharat Cinema OS · Tier 4.3 · Narrative Kernel Enforcement.
//
// Charter (Runtime 6): LLMs are narrators, never the brain. The
// narrative emerges from pressure-field evolution; an LLM may render a
// beat into dialogue but never decides what the beat is.
//
// This substrate lays down the kernel layer that sits ABOVE every LLM
// call:
//   StoryArchetype enum (13 canonical narrative shapes; matches
//     Matrix221.RequiredStoryCount=13).
//   RenderBeatDirective: signed contract the LLM must obey
//     (archetype + required rasas + prohibited rasas + constraint
//     tokens). Pre-mint structural validation refuses prohibited∩
//     required overlap.
//   NarrationReceipt: every LLM call hands back a receipt that
//     references a valid directive content-id. Enforcer refuses
//     receipts whose DirectiveContentId doesn't match the directive
//     it claims to fulfil.
//
// Pure-static. NO LLM. NO randomness. Deterministic & verifiable.
//
// Charter Ns:
//   cinema.narrative.kernel.directive
//   cinema.narrative.kernel.receipt
//   cinema.narrative.kernel.enforcer

namespace SharedLibrary.Intelligence.NarrativeKernel.V1;

public enum StoryArchetype
{
    Quest         = 1,
    Tragedy       = 2,
    Comedy        = 3,
    Redemption    = 4,
    ComingOfAge   = 5,
    Sacrifice     = 6,
    Revenge       = 7,
    Reunion       = 8,
    Discovery     = 9,
    Survival      = 10,
    Fall          = 11,
    Rise          = 12,
    Reckoning     = 13,
}

public sealed record RenderBeatDirective(
    string                                                                Schema,
    long                                                                  BeatIndex,
    StoryArchetype                                                        Archetype,
    int                                                                   ArchetypeOrdinal,
    System.Collections.Generic.IReadOnlyList<SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId> RequiredRasas,
    System.Collections.Generic.IReadOnlyList<SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId> ProhibitedRasas,
    System.Collections.Generic.IReadOnlyList<string>                      ConstraintTokens,
    string                                                                ContentIdBlake2b,
    string                                                                DirectiveHashBlake2b,
    string                                                                SignatureHex)
{
    public const string SchemaTag       = "cinema.narrative.kernel.directive.v1";
    public const int    ArchetypeCount  = 13;
}

public sealed record NarrationReceipt(
    string Schema,
    long   BeatIndex,
    string DirectiveContentId,
    string RenderedTextSha256,
    string ContentIdBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.narrative.kernel.receipt.v1";
}
