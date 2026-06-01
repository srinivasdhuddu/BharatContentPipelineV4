using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Energy;

/// <summary>
/// BNOS Layer 3 — Energy Engine.
///
/// Promotes <see cref="EnergyState"/> from a passive scalar struct (Commit 1)
/// into an active dynamical system. The engine is responsible for ALL
/// energy-state evolution between VM steps. Implementations MUST be pure
/// (no I/O, no clock, deterministic given the same inputs).
/// </summary>
/// <remarks>
/// The Narrative VM (Commit 1) added energy via the bare additive deltas in
/// <c>EnergyTransitionRules</c>. Commit 3 layers proper dynamics on top:
/// cross-coupling (conflict pumps tension), per-axis decay, and a soft
/// saturation that pulls overshoot back inside <c>[0, 1]</c>.
/// </remarks>
public interface IEnergyEngine
{
    /// <summary>
    /// Advance the energy state by one VM step.
    /// </summary>
    /// <param name="current">Current energy scalars.</param>
    /// <param name="node">The node whose execution this step represents.</param>
    /// <param name="dtSeconds">Wall-clock duration of the step (node duration), in seconds.</param>
    /// <returns>The post-step energy state, clamped into <c>[0, SaturationCeiling]</c>.</returns>
    EnergyState Step(EnergyState current, NarrativeNode node, int dtSeconds);
}
