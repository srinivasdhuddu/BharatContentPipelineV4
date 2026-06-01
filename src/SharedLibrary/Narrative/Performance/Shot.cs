namespace SharedLibrary.Narrative.Performance;

/// <summary>
/// BNOS Layer 6 — atomic Performance IR row.
///
/// A <c>Shot</c> is the row of the Performance IR. It is the smallest unit
/// that downstream layers (CinematicRenderService, TimelineService, future
/// CameraService) can plan against. Shots are produced deterministically from
/// <see cref="Script.Beat"/>s by the <see cref="IPerformanceCompiler"/>.
/// </summary>
/// <remarks>
/// All references are by stable string id — no object refs — so a Shot can be
/// hashed, persisted, replayed, and re-loaded without graph rehydration.
/// Pure data; no behaviour.
/// </remarks>
/// <param name="Id">Stable id (e.g. "scene_2_beat_4_shot_0"). Unique within a NarrativePlan.</param>
/// <param name="BeatId">FK to the parent <see cref="Script.Beat"/>.</param>
/// <param name="OrderInBeat">0-based position within the beat's shot list (1 shot per beat for now; reserved for multi-shot beats in future commits).</param>
/// <param name="Type">Shot taxonomy label.</param>
/// <param name="DurationSeconds">Wall-clock duration of this shot. Always &gt; 0.</param>
/// <param name="CameraMove">Camera-movement taxonomy label.</param>
/// <param name="LensMm">Photographic focal length in mm (e.g. 35, 50, 85). Style-profile driven.</param>
/// <param name="Notes">Free-text directorial notes (rendered from the rule's NotesTemplate; may be empty).</param>
/// <param name="StyleProfileName">Name of the StyleProfile that emitted this shot — for audit / replay.</param>
public sealed record Shot(
    string Id,
    string BeatId,
    int OrderInBeat,
    ShotType Type,
    int DurationSeconds,
    CameraMove CameraMove,
    int LensMm,
    string Notes,
    string StyleProfileName);
