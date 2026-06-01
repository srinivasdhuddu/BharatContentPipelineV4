// Bharat Cinema OS - Phase D3 - ArkitBlendshapeKeyframeBundle.
//
// Signed bundle of (TimeMs, Channel, Weight) keyframes produced by
// the D3 keyframe emitter from an aligned phoneme stream + optional
// emotion track. Consumed by the future bpy emitter (D4) which
// writes Blender shape-key keyframes one-for-one.
//
// Reason-trace Ns = "rcos.pae.keyframes" (declared on the emitter).

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Pae.V1;

/// <summary>
/// One Blender shape-key keyframe. TimeMs anchored at audio t=0.
/// Channel is one of the 52 names in
/// <see cref="ArkitBlendshapeCatalog.Channels"/>. Weight ∈ [0,1].
/// </summary>
public readonly record struct ArkitBlendshapeKeyframe(double TimeMs, string Channel, double Weight);

/// <summary>
/// Time-stamped emotion onset, mirror of
/// <see cref="SharedLibrary.Intelligence.Ctve.V1.PhonemeOnset"/>.
/// Label is one of <see cref="HumanoidShapeKeyCatalog.Emotions"/>.
/// </summary>
public readonly record struct EmotionOnset(double TimeMs, string Label);

/// <summary>
/// Signed bundle of ARKit blendshape keyframes for one beat.
/// </summary>
public sealed record ArkitBlendshapeKeyframeBundle(
    string Schema,
    string BeatId,
    string NativityAxisTag,
    int    PhonemeCount,
    int    EmotionCount,
    int    KeyframeCount,
    IReadOnlyList<ArkitBlendshapeKeyframe> Keyframes,
    string SourcePhonemeTrackHashBlake2b,
    string SourceEmotionTrackHashBlake2b,
    string KeyframeHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.pae.arkit-keyframes.v1";
}
