// Phase A3 — bridge from a signed SpeechClip envelope to an A2 LipSync clip.
//
// One-line wire-through: given a signed SpeechClip and a rig, produce a
// signed jaw-driven ActionClip ready for the A1 BlenderRunner / A2
// ActionScriptEmitter. The envelope is the speech clip's own envelope
// — same int-thousandths, same frame count, same fps — so the result
// is fully deterministic.
//
// Ns: cinema.rcos.runtime.tts.bridge

using System.Numerics;
using SharedLibrary.Intelligence.Runtime.Action.V1;
using ActionRig = SharedLibrary.Intelligence.Runtime.Action.V1.Rig;

namespace SharedLibrary.Intelligence.Runtime.Tts.V1;

public static class SpeechToLipSyncBridge
{
    public const string Ns = "cinema.rcos.runtime.tts.bridge";

    public static ActionClip BuildLipSync(
        SpeechClip speech, ActionRig rig, string clipId,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (speech is null) throw new System.ArgumentNullException(nameof(speech));
        if (rig is null) throw new System.ArgumentNullException(nameof(rig));
        if (speech.EnvelopeThousandths.IsDefault || speech.EnvelopeThousandths.Length == 0)
            throw new System.InvalidOperationException($"{Ns}|speech-envelope-empty");
        return ActionPrimitives.LipSync(
            jobId: speech.JobId,
            clipId: clipId,
            rig: rig,
            envelopeThousandths: speech.EnvelopeThousandths,
            d: d, eExp: eExp, n: n,
            fps: speech.FramesPerSecond);
    }
}
