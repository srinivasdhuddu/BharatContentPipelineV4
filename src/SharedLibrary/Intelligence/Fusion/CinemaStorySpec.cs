// Bharat Cinema OS · Fusion F2 — Story spec.
//
// Sealed primary-ctor record (Lock-Practice Charter #6). Equality is
// structural so two specs with identical fields hash identically.
//
// Honest scope (charter #12): F2's job is to chain P0e..P0j over a
// frozen story description and emit a signed MeaningBundle. The
// spec therefore carries the MINIMAL inputs every pillar needs and
// no convenience knobs:
//   - StoryId      → fed into KernelTraceId.
//   - Seed         → fed into KernelTraceId (deterministic).
//   - TimestampUtc → fixed UTC fixture per charter #10.
//   - Field setup  → cell count + decay + propagation.
//   - Impulses     → seeded into P0e.
//   - SymbolTags   → applied at P0f.
//   - Gravity bind → world targets ↔ cells (P0g + P0h).
//   - Characters   → P0i scene pressure population.
//   - Relations    → P0i directed bonds.
//
// Music palette is intentionally not in the spec — F2 always uses
// MotifLibrary.Default() (charter rule "Music must NEVER call SaaS"
// + the lock plan keeps the palette frozen at producer level).

using System.Collections.Immutable;
using CinemaOS.Cpf;
using CinemaOS.Field;
using CinemaOS.Symbol;

namespace SharedLibrary.Intelligence.Fusion;

/// <summary>
/// Frozen description of one story slice that the
/// <see cref="MeaningBundleProducer"/> can chain through the P0e..P0j
/// Cinema OS Meaning Stack.
/// </summary>
public sealed record CinemaStorySpec(
    string StoryId,
    string Seed,
    DateTimeOffset TimestampUtc,
    int FieldCellCount,
    double FieldDecay,
    double FieldPropagation,
    ImmutableArray<FieldImpulse> Impulses,
    ImmutableArray<SymbolTag> SymbolTags,
    ImmutableArray<(string TargetPath, string CellId)> GravityBindings,
    ImmutableArray<CharacterPressure> Characters,
    ImmutableArray<CharacterRelation> Relations,
    string Reason);
