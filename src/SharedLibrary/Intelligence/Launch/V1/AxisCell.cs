// Bharat Cinema OS — Phase L6 (N18 Phase U Wave U.2) — AxisCell.
//
// Universal-cast cell carrier. The three axes (story, nativity, format)
// that pin a launch are now operator-supplied at L6 Authorise rather
// than hard-coded as `*StoryAxisTag` constants on the receipt classes.
//
// Why this exists (vow #8 ownership):
//   * Before U.2: each receipt class carried a `Launch/Witness/
//     Publication/Deploy StoryAxisTag` const pinned to the pilot
//     story tag. The pilot story was baked into the universal
//     substrate.
//   * After  U.2: the operator chooses the launch cell at Authorise
//     time (normally resolved via `IStoryRegistry.GetAxisTag(storyId)`
//     and `INicheRegistry`/`IFormatRegistry` lookups). The value
//     flows through every signed receipt as a field — pilot stories
//     become DATA in the registry, not LITERALS in the kernel.
//
// Schema-stability invariant: each receipt's `StoryAxisTag` field
// continues to carry the same string value the test fixtures supply.
// Therefore the canonical-JSON body is byte-identical and the
// Blake2b binding hashes / RSA signatures are preserved. U.2 does
// not require fixture regeneration.
//
// Reason-trace Ns: cinema.launch.onevideo.axis-cell.

namespace SharedLibrary.Intelligence.Launch.V1;

/// <summary>
/// Operator-supplied launch cell — the three axis tags that bind
/// the L6 launch and propagate through L-WIT, UAT, Grand UX, and
/// Deploy. Resolved via the universal-cast registries.
/// </summary>
public sealed record AxisCell(
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag);
