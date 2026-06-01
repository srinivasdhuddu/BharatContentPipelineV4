// Bharat Cinema OS · E7.M2 — Procedural orchestrator: arrangement.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Music.V1.Orchestrator;

/// <summary>
/// A signed, deterministic arrangement plan emitted by
/// <see cref="ProceduralOrchestrator"/>. Pure data; signed via
/// <see cref="MotifArrangementSigner"/>.
/// </summary>
public sealed record MotifArrangement(
    string Schema,
    string MotifId,
    string MotifHashBlake2b,
    long Seed,
    int TempoBpm,
    int BarCount,
    int BeatsPerBar,
    ImmutableArray<NoteEvent> NoteEvents,
    string ArrangementHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.arrangement.v1";

    public const int PulsesPerQuarter = 480;

    public const string StemLead = "lead";
    public const string StemPad = "pad";
    public const string StemPerc = "perc";
    public const string StemBass = "bass";
}
