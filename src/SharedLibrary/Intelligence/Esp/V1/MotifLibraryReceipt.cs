// Bharat Cinema OS - Epic L2 - MotifLibraryReceipt.
//
// Signed lookup table of (story-axis, nativity-axis) -> motif
// (fundamental frequency Hz + scale-degree cents offsets). The
// L2 synthesiser refuses to generate stems without a signed
// MotifLibrary; this guarantees the BGM bytes are bound to a
// declared cultural-music descriptor (no anonymous tone fall-back).
//
// Master Plan v2 §11.2: BgmKind=adaptive-orchestrated requires
// the BGM to be CONTEXTUALLY synthesised from a declared motif
// table - it cannot be a generic library cue.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Esp.V1;

public sealed record MotifEntry(
    string StoryAxisTag,
    string NativityAxisTag,
    double FundamentalHz,
    IReadOnlyList<int> ScaleDegreeCents);

public sealed record MotifLibraryReceipt(
    string Schema,
    string LibraryId,
    IReadOnlyList<MotifEntry> Entries,
    string MotifLibraryHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.esp.motiflib.v1";
}
