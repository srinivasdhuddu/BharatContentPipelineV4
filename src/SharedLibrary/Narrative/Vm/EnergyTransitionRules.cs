using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Layer 3 — energy delta rules per <see cref="NarrativePhase"/>.
///
/// These are the cinematic-physics constants that govern how Tension /
/// Conflict / DialoguePressure shift as the VM executes a node. Every node's
/// <c>Payload.*Override</c> field can replace the rule-derived delta on a per-node
/// basis without touching this table.
/// </summary>
/// <remarks>
/// Tuned conservatively so a typical 30-min hero arc with 4 conflict nodes
/// reaches <c>Tension ≈ 0.85</c> at the Peak — exactly the band the
/// "Cinematic OS Development.docx" §6 example targets.
/// </remarks>
public static class EnergyTransitionRules
{
    /// <summary>Resolves the (tension, conflict, dialoguePressure) delta to apply when the given node executes.</summary>
    public static (double Tension, double Conflict, double DialoguePressure) DeltaFor(NarrativeNode node)
    {
        var (defaultTension, defaultConflict, defaultDialogue) = DefaultDeltaFor(node.Phase);

        var tension = node.Payload.TensionDeltaOverride ?? defaultTension;
        var conflict = node.Payload.ConflictDeltaOverride ?? defaultConflict;
        var dialogue = node.Payload.DialoguePressureDeltaOverride ?? defaultDialogue;

        return (tension, conflict, dialogue);
    }

    private static (double Tension, double Conflict, double DialoguePressure) DefaultDeltaFor(NarrativePhase phase) =>
        phase switch
        {
            NarrativePhase.Hook            => (+0.15, +0.05, +0.05),
            NarrativePhase.Setup           => (+0.05, +0.00, +0.05),
            NarrativePhase.RisingConflict  => (+0.15, +0.10, +0.10),
            NarrativePhase.Conflict        => (+0.20, +0.15, +0.15),
            NarrativePhase.Peak            => (+0.25, +0.20, +0.20),
            NarrativePhase.Resolution      => (-0.30, -0.20, -0.10),
            _                              => (0.0, 0.0, 0.0),
        };
}
