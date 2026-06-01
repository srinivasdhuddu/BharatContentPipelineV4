namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16 — additive delta a single <see cref="InteractionRule"/> applies
/// to a target's <see cref="EntityState"/>. All four axes are signed; the
/// propagator clamps the result back to <c>[0, 1]</c>.
/// </summary>
public sealed record InteractionEffect(
    double EnergyDelta,
    double StabilityDelta,
    double AggressionDelta,
    double ReactivityDelta)
{
    /// <summary>The no-op effect — used as a safe default.</summary>
    public static readonly InteractionEffect Zero = new(0.0, 0.0, 0.0, 0.0);
}
