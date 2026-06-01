// Bharat Master P0d · src/CinemaOS/Ccg/StoryBeat.cs
//
// Discrete cinematic story-beat enum per audit §9.9. Stable order:
// CameraDirector.Resolve indexes by it. Beats are intentionally a
// small, opinionated grammar — not "every beat in cinema" — so the
// resolver remains deterministic and reason-traceable.

namespace CinemaOS.Ccg;

public enum StoryBeat
{
    Establishing = 0, // open shot, place audience in the world
    Reveal       = 1, // first sight of the subject
    Dialogue     = 2, // two-shot, conversational coverage
    Tension      = 3, // rising stakes, close on subject
    Climax       = 4, // peak action, biggest framing
    Resolution   = 5, // de-escalation, breathing room
    Reflection   = 6, // interior beat, lingering close-up
}
