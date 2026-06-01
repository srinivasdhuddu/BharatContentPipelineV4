// Bharat Cinema OS - Phase PCDU-1 - PcduKind.
//
// 13 node-kinds populate the Persistent Content-addressed
// Diegetic Universe. Every cinema artefact (character, world,
// performance, render-output, critique report) is one of these.
//
// The enum is locked: adding a new kind is a charter-grade
// schema change. Use canonical Ordinal string conversion via
// JsonStringEnumConverter so signature is stable across .NET
// versions.
//
// Reason-trace Ns for any code observing this enum:
//   "rcos.pcdu.kind" or domain-specific descendant.

namespace SharedLibrary.Intelligence.Pcdu.V1;

public enum PcduKind
{
    // Identity-bearing primitive: the character "soul" — name,
    // archetype, proportion seed, costume reference, voice ref.
    Character = 1,

    // Environment: battlefield, forest, palace-hall, etc.
    World = 2,

    // Inanimate object (bow, crown, banner, throne).
    Prop = 3,

    // Voice timbre + cadence reference (not the wav bytes
    // themselves; those are bound via hash).
    Voice = 4,

    // Musical motif / raga seed / rhythm signature.
    Motif = 5,

    // Performance plan: action timeline + camera-intent +
    // emotion curve for a single shot/beat.
    Performance = 6,

    // Concrete frame or mp4 produced from a PerformancePlan.
    RenderArtifact = 7,

    // Reflective critic verdict over a RenderArtifact.
    CritiqueReport = 8,

    // Persistent narrative memory: "the lead character remembers their companion
    // hesitating on the field".
    Memory = 9,

    // Costume / appearance layer atop a Character.
    Costume = 10,

    // Lighting recipe (key/fill/rim, time-of-day, mood).
    Lighting = 11,

    // Camera grammar: shot list + lens/dolly/track choices.
    CameraGrammar = 12,

    // Relationship edge between two Character nodes (love,
    // duty, rivalry, devotion).
    Relationship = 13,
}
