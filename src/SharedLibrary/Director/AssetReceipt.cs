// BCOS-D11 — sealed records for signed asset receipts and YouTube master.
// Pure data; signing/verification live in JourneyAssetReceiptWriter +
// YouTubeMasterSigner. Mirrors RecipeSigner / CharacterBakeLocker shape.

namespace SharedLibrary.Director;

/// <summary>One produced asset (mp4, viseme json, lipsync sidecar, …)
/// bound to the JourneyRun that emitted it. Signed with the charter
/// fixture triple via <see cref="JourneyAssetReceiptWriter"/>.</summary>
public sealed record AssetReceipt(
    string AssetId,
    string AssetKind,
    string AssetPathHint,
    string AssetSha256Hex,
    string JourneyRunHash,
    string ShotId,
    DateTimeOffset WrittenAtUtc,
    string ContentHashHex,
    string SignatureHex);

/// <summary>Verdict from <see cref="JourneyAssetReceiptWriter.Write"/>.
/// Either Ok=true with a signed Receipt, or Ok=false with a charter-Ns
/// Reason and Receipt=null.</summary>
public sealed record AssetReceiptVerdict(
    bool Ok,
    AssetReceipt? Receipt,
    string Reason);

/// <summary>Final published-artifact bundle (one per FilmId). Signed by
/// <see cref="YouTubeMasterSigner"/>. Canonical body covers title,
/// description, tags (ordered), mp4 sha-256, and JourneyRunHash.</summary>
public sealed record YouTubeMaster(
    string Title,
    string Description,
    IReadOnlyList<string> Tags,
    string Mp4Sha256Hex,
    string JourneyRunHash,
    DateTimeOffset MasteredAtUtc,
    string ContentHashHex,
    string SignatureHex);

/// <summary>Verdict from <see cref="YouTubeMasterSigner.Sign"/>.</summary>
public sealed record YouTubeMasterVerdict(
    bool Ok,
    YouTubeMaster? Master,
    string Reason);
