// Bharat Cinema OS · Tier 2.13 · MemoryCoverageReceipt.
//
// Vow-5 substrate. Pinned manifest of brother-memory canon files +
// per-file Blake2b content hash. CI gates trip when a mandatory file
// goes missing or its content hash changes without an updated
// receipt. Sealed primary-ctor only.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.BrotherMemoryVow.V1;

public sealed record MemoryCoverageEntry(
    string RelativePath,
    bool   IsMandatory,
    bool   Exists,
    long   ByteCount,
    string ContentHashBlake2b)
{
    public const string SchemaTag = "cinema.brother.memory.entry.v1";
}

public sealed record MemoryCoverageReceipt(
    string Schema,
    IReadOnlyList<MemoryCoverageEntry> Entries,
    int    RequiredCount,
    int    PresentCount,
    int    MandatoryCount,
    int    MandatoryPresentCount,
    string EntryListHashBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.brother.memory.receipt.v1";

    public const int LockedMandatoryCount = 7;
    public const int LockedRequiredCount  = 7;
}
