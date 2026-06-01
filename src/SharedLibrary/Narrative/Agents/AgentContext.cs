using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Agents;

/// <summary>
/// Input context for a single <see cref="ICharacterAgent.Decide"/> call.
/// All inputs are immutable snapshots — agents never reach into mutable VM state.
/// </summary>
/// <param name="Character">The character's state at the start of this step.</param>
/// <param name="Energy">Aggregate narrative energy at this step (post-engine).</param>
/// <param name="Node">The narrative node currently executing.</param>
/// <param name="DtSeconds">Wall-clock duration of this step in seconds.</param>
/// <param name="HasDialogue">True when this step contains dialogue authored to this character.</param>
public sealed record AgentContext(
    CharacterState Character,
    EnergyState Energy,
    NarrativeNode Node,
    int DtSeconds,
    bool HasDialogue);
