using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Agents;

/// <summary>
/// The output of <see cref="ICharacterAgent.Decide"/> — the character's
/// post-step state plus a short label describing the dominant intent that
/// caused the transition. Pure data; no behaviour.
/// </summary>
/// <param name="NextState">The character's state after this step.</param>
/// <param name="Intent">Short stable label, e.g. "hold", "escalate", "collapse", "release".</param>
public sealed record AgentDecision(CharacterState NextState, string Intent)
{
    /// <summary>Intent label: character holds steady; trivial state movement.</summary>
    public const string IntentHold = "hold";

    /// <summary>Intent label: character escalates — stress and energy climb.</summary>
    public const string IntentEscalate = "escalate";

    /// <summary>Intent label: character flips to desperation when stress crosses the threshold.</summary>
    public const string IntentCollapse = "collapse";

    /// <summary>Intent label: stress and energy decay; emotion moves toward "resolve" / "calm".</summary>
    public const string IntentRelease = "release";
}
