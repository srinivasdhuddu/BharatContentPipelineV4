// Bharat Cinema OS - Phase M2 - T7AssetBundleReceipt.
//
// Signed manifest for the T7-krishna-arjuna / N1-telugu /                // FORBIDDEN-LITERAL-ALLOWED: documents the locked T7 first-cinema axis-cell for this universal asset-bundle receipt.
// F1-full-3d-runtime-cinema asset surface. Carries exactly three
// asset entries (Krishna character, Arjuna character, Kurukshetra      // FORBIDDEN-LITERAL-ALLOWED: enumerates the three T7 asset slots that the universal receipt carries (data, not contract).
// environment), each with relative path + size + Blake2b-256
// hash. M3 (I1 real scene composition) consumes this receipt to
// build the bpy scene; CTVE-1 will receive these hashes via M3.
//
// Honesty axis (vow 8, D-ASSET): the assets themselves may be
// procedurally generated or open-library, NOT professional 3D art.
// That debt is recorded explicitly in
// /memories/repo/cinema-os-substitution-debt.md at M2 lock.
//
// Schema tag: cinema.asset.t7.bundle.v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Asset.V1;

public sealed record T7AssetBundleReceipt(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    ImmutableArray<T7AssetEntry> Entries,
    string EntriesCanonical,
    string BundleHashBlake2b,
    string Reason,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.asset.t7.bundle.v1";

    // Locked cell (mirrors Witness.V1 / Launch.V1 / UAT.V1).
    public const string BundleStoryAxisTag = "T7-krishna-arjuna";
    public const string BundleNativityAxisTag = "N1-telugu";
    public const string BundleFormatAxisTag = "F1-full-3d-runtime-cinema";

    // Required asset path prefix. Every entry's RelativePath must
    // start with this string (case-sensitive) so the bundle cannot
    // claim ownership of files outside the locked cell directory.
    public const string RequiredPathPrefix = "assets/T7_N1_F1/";

    public const int RequiredEntryCount = 3;

    // Stage tags (used by T7AssetBundleFailedException.Stage).
    public const string StageNone = "none";
    public const string StageInput = "input";
    public const string StageEntryCount = "entry-count";
    public const string StageEntryKind = "entry-kind";
    public const string StageEntryPath = "entry-path";
    public const string StageEntryBytes = "entry-bytes";
    public const string StageDuplicateKind = "duplicate-kind";
    public const string StageMissingKind = "missing-kind";
}
