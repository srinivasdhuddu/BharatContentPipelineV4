// Bharat Cinema OS · E7.M3 — Stem render receipt.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Music.V1.Stem;

/// <summary>
/// Per-stem provenance entry on a <see cref="StemRenderReceipt"/>.
/// </summary>
public sealed record StemEntry(
    string StemTag,
    int SampleCount,
    int SampleRateHz,
    string StemHashBlake2b);

/// <summary>
/// Signed receipt witnessing that a deterministic procedural render
/// of a signed <see cref="Orchestrator.MotifArrangement"/> produced
/// the listed per-stem PCM buffers (identified by Blake2b-256 hash).
/// </summary>
public sealed record StemRenderReceipt(
    string Schema,
    string MotifId,
    string ArrangementHashBlake2b,
    int SampleRateHz,
    ImmutableArray<StemEntry> Stems,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.stem.receipt.v1";
}
