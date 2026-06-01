namespace SharedLibrary.Narrative.Performance;

/// <summary>
/// BNOS Layer 6 — coarse shot taxonomy used by the Performance IR.
/// Stable, language-agnostic labels — picked by the rule engine, consumed by
/// downstream rendering services.
/// </summary>
public enum ShotType
{
    /// <summary>Tight on a single subject's face (eyes / expression).</summary>
    CloseUp = 0,

    /// <summary>Subject framed from waist up. Default conversational shot.</summary>
    MediumShot = 1,

    /// <summary>Subject framed within environment. Reveals geography.</summary>
    WideShot = 2,

    /// <summary>Two-shot from behind one character's shoulder onto another.</summary>
    OverTheShoulder = 3,

    /// <summary>Cutaway to a detail (object / action). Non-character.</summary>
    Insert = 4,

    /// <summary>Wide opening of a new location. Always first beat in a scene.</summary>
    Establishing = 5,
}
