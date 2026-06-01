// Bharat Cinema OS · E7.M5 — Unified music composition receipt v1.

namespace SharedLibrary.Intelligence.Music.V1.Receipt;

/// <summary>
/// Unified receipt witnessing the full owned-IP music render chain:
/// motif → arrangement → stems → mix-policy → mixed audio.
/// Each upstream artefact is identified by its Blake2b-256 hash so
/// the receipt + upstream signatures together reconstitute the
/// complete provenance of the final audio.
/// </summary>
public sealed record MusicCompositionReceipt(
    string Schema,
    string MotifId,
    string MotifHashBlake2b,
    string ArrangementHashBlake2b,
    string StemRenderReceiptHashBlake2b,
    string MixPolicyHashBlake2b,
    string MixedAudioHashBlake2b,
    int SampleRateHz,
    int SampleCount,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.composition.receipt.v1";
}
