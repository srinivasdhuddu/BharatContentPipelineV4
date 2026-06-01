// Bharat Master P0d · src/CinemaOS/Ccg/CameraDirector.cs
//
// CCG (Cinematic Camera Grammar) resolver per audit §9.9. Pure-
// static, stateless, deterministic — charter rules #4, #7. Reason-
// trace ns "cinema.ccg.camera" — charter rule #5.
//
// Maps (EmotionAxis × StoryBeat × CharacterCount) ->
// CameraDirectorState. The resolver is a discrete cinematic
// grammar: framing is decided by StoryBeat + CharacterCount;
// emotion drives lens/aperture/shake modulation; tracking subject
// is the literal ARP rig name passed by the caller via the
// `subject` argument (no implicit "look up character N" magic —
// honest, reason-trace-able).

using System.Collections.Immutable;
using System.Globalization;
using CinemaOS.Eci;

namespace CinemaOS.Ccg;

public static class CameraDirector
{
    private const string Ns = "cinema.ccg.camera";

    // Base shake amplitude per emotion. Cross-references audit §9.3
    // EnvironmentReaction.CameraShakeAmplitude values so the camera
    // grammar and environment grammar agree at full intensity.
    private static readonly ImmutableDictionary<EmotionAxis, float> ShakeByAxis =
        new Dictionary<EmotionAxis, float>
        {
            [EmotionAxis.Calm]    = 0.00f,
            [EmotionAxis.Sorrow]  = 0.05f,
            [EmotionAxis.Joy]     = 0.02f,
            [EmotionAxis.Love]    = 0.00f,
            [EmotionAxis.Fear]    = 0.30f,
            [EmotionAxis.Wonder]  = 0.05f,
            [EmotionAxis.Courage] = 0.10f,
            [EmotionAxis.Fury]    = 0.55f,
        }.ToImmutableDictionary();

    // Emotion -> (lensMm, fStop). Wider lens + lower f-stop for
    // intimate emotions; longer lens + higher f-stop for action.
    private static readonly ImmutableDictionary<EmotionAxis, (float Lens, float FStop)>
        OpticsByAxis =
            new Dictionary<EmotionAxis, (float, float)>
            {
                [EmotionAxis.Calm]    = (35.0f, 4.0f),
                [EmotionAxis.Sorrow]  = (50.0f, 2.0f),
                [EmotionAxis.Joy]     = (35.0f, 2.8f),
                [EmotionAxis.Love]    = (50.0f, 1.8f),
                [EmotionAxis.Fear]    = (24.0f, 4.0f),
                [EmotionAxis.Wonder]  = (28.0f, 4.0f),
                [EmotionAxis.Courage] = (50.0f, 4.0f),
                [EmotionAxis.Fury]    = (85.0f, 2.8f),
            }.ToImmutableDictionary();

    /// <summary>
    /// Resolve the deterministic camera state for an emotion +
    /// story beat + character count + tracking-subject name.
    /// CharacterCount is clamped to [0, int.MaxValue]; values
    /// outside the small grammar are still defined (graceful fall-
    /// through). Empty/null subject becomes "".
    /// </summary>
    public static CameraDirectorState Resolve(
        EmotionAxis axis,
        StoryBeat beat,
        int characterCount,
        string? subject = null)
    {
        var subj = subject ?? string.Empty;
        var count = characterCount < 0 ? 0 : characterCount;

        var framing = ChooseFraming(beat, count);
        var (lens, fStop) = OpticsByAxis.TryGetValue(axis, out var optics)
            ? optics
            : (35.0f, 4.0f);
        var shake = ShakeByAxis.TryGetValue(axis, out var s) ? s : 0.0f;

        // Reflection beat tightens aperture by 1 stop; Climax loosens
        // by 1 stop. Pure deterministic modulation — no randomness.
        fStop = beat switch
        {
            StoryBeat.Reflection => Math.Min(fStop + 1.0f, 11.0f),
            StoryBeat.Climax     => Math.Max(fStop - 0.5f, 1.4f),
            _ => fStop,
        };

        var focusTarget = subj;
        var reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0}.axis={1}.beat={2}.count={3}.framing={4}.lens={5:F1}.fstop={6:F2}.shake={7:F2}",
            Ns, axis, beat, count, framing, lens, fStop, shake);

        return new CameraDirectorState(
            framing, lens, fStop, focusTarget, shake, subj, reason);
    }

    private static CameraFraming ChooseFraming(StoryBeat beat, int count) =>
        beat switch
        {
            StoryBeat.Establishing                  => CameraFraming.Establishing,
            StoryBeat.Reveal                        => CameraFraming.Wide,
            StoryBeat.Dialogue when count >= 2      => CameraFraming.TwoShot,
            StoryBeat.Dialogue                      => CameraFraming.Medium,
            StoryBeat.Tension                       => CameraFraming.MediumClose,
            StoryBeat.Climax when count >= 2        => CameraFraming.Medium,
            StoryBeat.Climax                        => CameraFraming.CloseUp,
            StoryBeat.Resolution                    => CameraFraming.Wide,
            StoryBeat.Reflection                    => CameraFraming.ExtremeClose,
            _                                       => CameraFraming.Medium,
        };
}
