namespace SharedLibrary.Narrative.Agents;

/// <summary>
/// BNOS Layer 4 — character agent.
///
/// Maps an <see cref="AgentContext"/> snapshot to an <see cref="AgentDecision"/>.
/// Implementations MUST be pure: no I/O, no clock, deterministic for identical inputs.
/// The Narrative VM calls one <c>Decide()</c> per character per node-step; the result
/// becomes the character's row in the next <c>NarrativeState</c>.
/// </summary>
public interface ICharacterAgent
{
    /// <summary>Compute the post-step state and intent for this character.</summary>
    AgentDecision Decide(AgentContext context);
}
