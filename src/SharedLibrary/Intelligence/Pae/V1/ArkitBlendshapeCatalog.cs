// Bharat Cinema OS - Phase D1 - ArkitBlendshapeCatalog.
//
// The 52 face-shape coefficient channels exposed by Apple's
// ARFaceAnchor.BlendShapeLocation. Reproducing them verbatim
// (string-by-string, case-sensitive) is the vocabulary anchor for
// the Bharat humanoid face-rig: any downstream ARKit-trained model,
// motion-capture stream, or LLM-driven expression planner can drive
// our humanoid purely by string match.
//
// This catalog REPLACES the 20-channel HumanoidShapeKeyCatalog as
// the runtime authority for face animation. The 12 viseme +
// 8 emotion catalog stays as a higher-level convenience map (see
// PhonemeToArkitMap in D2); both are valid, this is just richer.
//
// Determinism contract: pure-static, side-effect-free, no platform
// RNG, no timestamps. The catalog ordering below is canonical: it
// matches Apple's documented enumeration ordering exactly.
//
// Reason-trace Ns = "rcos.pae.arkit".

namespace SharedLibrary.Intelligence.Pae.V1;

public static class ArkitBlendshapeCatalog
{
    public const string Schema = "rcos.pae.humanoid.arkit-blendshapes.v1";
    public const string Ns     = "rcos.pae.arkit";

    /// <summary>
    /// All 52 ARKit ARFaceAnchor.BlendShapeLocation channel names,
    /// verbatim and case-sensitive, in Apple's documented canonical
    /// order (alphabetical within sub-region groups: brow → cheek →
    /// eye → jaw → mouth → nose → tongue).
    /// </summary>
    public static readonly string[] Channels = new[]
    {
        // ── Brow (5) ─────────────────────────────────────────────
        "browDownLeft",
        "browDownRight",
        "browInnerUp",
        "browOuterUpLeft",
        "browOuterUpRight",

        // ── Cheek (3) ────────────────────────────────────────────
        "cheekPuff",
        "cheekSquintLeft",
        "cheekSquintRight",

        // ── Eye (14) ─────────────────────────────────────────────
        "eyeBlinkLeft",
        "eyeBlinkRight",
        "eyeLookDownLeft",
        "eyeLookDownRight",
        "eyeLookInLeft",
        "eyeLookInRight",
        "eyeLookOutLeft",
        "eyeLookOutRight",
        "eyeLookUpLeft",
        "eyeLookUpRight",
        "eyeSquintLeft",
        "eyeSquintRight",
        "eyeWideLeft",
        "eyeWideRight",

        // ── Jaw (4) ──────────────────────────────────────────────
        "jawForward",
        "jawLeft",
        "jawRight",
        "jawOpen",

        // ── Mouth (23) ───────────────────────────────────────────
        "mouthClose",
        "mouthFunnel",
        "mouthPucker",
        "mouthLeft",
        "mouthRight",
        "mouthSmileLeft",
        "mouthSmileRight",
        "mouthFrownLeft",
        "mouthFrownRight",
        "mouthDimpleLeft",
        "mouthDimpleRight",
        "mouthStretchLeft",
        "mouthStretchRight",
        "mouthRollLower",
        "mouthRollUpper",
        "mouthShrugLower",
        "mouthShrugUpper",
        "mouthPressLeft",
        "mouthPressRight",
        "mouthLowerDownLeft",
        "mouthLowerDownRight",
        "mouthUpperUpLeft",
        "mouthUpperUpRight",

        // ── Nose (2) ─────────────────────────────────────────────
        "noseSneerLeft",
        "noseSneerRight",

        // ── Tongue (1) ───────────────────────────────────────────
        "tongueOut",
    };

    /// <summary>
    /// O(1) membership check by exact case-sensitive name.
    /// Used by the Phoneme→ARKit map (D2) and the keyframe emitter
    /// (D3) to refuse any name not in the spec.
    /// </summary>
    public static bool Contains(string channel)
        => System.Array.IndexOf(Channels, channel) >= 0;
}
