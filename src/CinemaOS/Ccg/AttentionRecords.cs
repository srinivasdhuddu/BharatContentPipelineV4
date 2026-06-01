// Bharat Master P0h — Pillar CCG · Cinematic Gravity Tensor records.
//
// Sealed records, primary-constructor only (Lock-Practice Charter rule #6).

using System.Collections.Immutable;
using CinemaOS.Symbol;

namespace CinemaOS.Ccg;

/// <summary>
/// One cell's gravity scalar plus its four signed components — kept
/// in the record so reason-trace can quote the source mix instead of
/// just the final number.
/// </summary>
public sealed record GravityCell(
    string CellId,
    double EmotionalConvergence,
    double SymbolicResonance,
    double SpatialHarmony,
    double MemoryDensity,
    double Gamma);

/// <summary>
/// Cinematic Gravity Tensor — Γ(x,t) ∈ [0,1] per world cell.
/// </summary>
public sealed record CinematicGravityTensor(
    DateTimeOffset TimestampUtc,
    ImmutableArray<GravityCell> Cells,
    double WeightEmotional,
    double WeightSymbolic,
    double WeightSpatial,
    double WeightMemory);

/// <summary>
/// Inputs to <see cref="GravityTensorBuilder.Build"/>. Caller fuses
/// the outputs of the prior phases (WorldTick) plus the symbol tags
/// applied this tick and the bindings between targets and cells.
/// </summary>
public sealed record GravityTensorInput(
    DateTimeOffset Timestamp,
    CinemaOS.Field.EmotionalField Field,
    ImmutableArray<SymbolTag> SymbolTags,
    ImmutableArray<(string TargetPath, string CellId)> GravityBindings,
    CinemaOS.World.MemoryGravityField Gravity,
    double WeightEmotional,
    double WeightSymbolic,
    double WeightSpatial,
    double WeightMemory);

/// <summary>
/// One attention-camera directive produced by <see cref="AttentionCamera"/>
/// — names the cell, names the bound target (if any), and gives a
/// dwell hint plus an intensity scalar derived from Γ.
/// </summary>
public sealed record AttentionDirective(
    string FocusCellId,
    string? FocusTargetPath,
    double FocusGamma,
    double DwellSeconds,
    double Intensity,
    string Reason);
