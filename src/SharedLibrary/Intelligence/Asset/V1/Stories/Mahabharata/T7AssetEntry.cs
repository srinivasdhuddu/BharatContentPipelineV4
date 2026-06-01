// Bharat Cinema OS - Phase M2 - T7AssetEntry.
//
// A single signed-bundle entry naming an asset on disk for the
// locked T7-krishna-arjuna / N1-telugu / F1-full-3d-runtime-cinema  // FORBIDDEN-LITERAL-ALLOWED: documents the locked T7 first-cinema axis-cell consumer of this universal asset-entry record.
// cell. Bytes are NOT carried by this record - the receipt records
// only the path, size, and Blake2b-256 hash, so the signed
// asset-bundle receipt is small + deterministic and the actual
// .glb/.blend binaries stay outside git.
//
// Schema tag: cinema.asset.t7.entry.v1.

namespace SharedLibrary.Intelligence.Asset.V1;

public sealed record T7AssetEntry(
    string Kind,
    string RelativePath,
    long SizeBytes,
    string HashBlake2b)
{
    public const string SchemaTag = "cinema.asset.t7.entry.v1";

    // Locked asset kinds. The bundle MUST contain exactly one of
    // each. M3 (I1 real scene composition) consumes these by kind.
    public const string KindKrishna = "krishna-character";
    public const string KindArjuna = "arjuna-character";
    public const string KindKurukshetra = "kurukshetra-environment";
}
