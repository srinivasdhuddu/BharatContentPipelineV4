namespace SharedLibrary.Narrative.Performance;

/// <summary>
/// BNOS Layer 6 — coarse camera-movement taxonomy used by the Performance IR.
/// Style profiles (e.g. <c>IndianEpicDrama</c>, <c>Hollywood</c>) map emotion
/// labels to (<see cref="ShotType"/>, <see cref="CameraMove"/>) pairs.
/// </summary>
public enum CameraMove
{
    /// <summary>Locked-off camera. No movement.</summary>
    Static = 0,

    /// <summary>Pan — yaw movement on a fixed pivot.</summary>
    Pan = 1,

    /// <summary>Dolly — translation parallel to the subject.</summary>
    Dolly = 2,

    /// <summary>Handheld — small irregular shake; emotional intensity.</summary>
    Handheld = 3,

    /// <summary>Crane — vertical translation. Reveals scale.</summary>
    Crane = 4,

    /// <summary>Push-in — slow translation toward subject. Builds intimacy / dread.</summary>
    PushIn = 5,

    /// <summary>Pull-out — slow translation away from subject. Releases tension / reveals context.</summary>
    PullOut = 6,
}
