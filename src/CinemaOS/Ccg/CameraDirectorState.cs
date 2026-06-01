// Bharat Master P0d · src/CinemaOS/Ccg/CameraDirectorState.cs
//
// Typed cinematic-grammar bundle per audit §9.9. Sealed record,
// primary-ctor only (charter rule #6). No body validators.
//
// Reason MUST be of the shape "cinema.ccg.camera...".

namespace CinemaOS.Ccg;

public enum CameraFraming
{
    Establishing = 0,
    Wide         = 1,
    Medium       = 2,
    MediumClose  = 3,
    CloseUp      = 4,
    ExtremeClose = 5,
    TwoShot      = 6,
}

public sealed record CameraDirectorState(
    CameraFraming Framing,
    float LensMm,
    float FStop,
    string FocusTargetObject,
    float ShakeAmplitude,
    string TrackingSubject,
    string Reason);
