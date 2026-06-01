// Bharat Master P0f — Pillar Symbol · sealed records.
// Primary-constructor only (Lock-Practice Charter rule #6).
//
// Reason-trace namespace: cinema.symbol.

using System.Collections.Immutable;

namespace CinemaOS.Symbol;

/// <summary>
/// A symbol's static cinematic grammar: how much it nudges each of
/// the eight <see cref="CinemaOS.Field.FieldAxis"/> channels when a
/// cell wears this symbol. <see cref="LeitmotifMotifId"/> is a
/// forward-reference to the Motif DNA registry that P0j will
/// land — for now it is an opaque string consumed by no solver but
/// signed by every ledger byte so downstream layers can hash on it.
/// </summary>
public sealed record SymbolMeaning(
    SymbolToken Token,
    ImmutableArray<double> FieldAxisModifiers,
    double MoodIntensity,
    string LeitmotifMotifId);

/// <summary>
/// A symbol attached to one world cell. <see cref="Weight"/> in [0,1]
/// scales the meaning's modifier when applied to the field.
/// </summary>
public sealed record SymbolTag(
    string CellId,
    SymbolToken Token,
    double Weight,
    string Reason);
