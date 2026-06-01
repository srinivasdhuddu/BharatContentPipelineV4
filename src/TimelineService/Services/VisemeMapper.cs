using SharedLibrary.Models.World;

namespace TimelineService.Services;

public interface IVisemeMapper
{
    /// <summary>
    /// 6-viseme canonical lip-sync lane (spec Slice 8):
    ///   0=Rest/M (closed), 1=A (open-wide), 2=E (mid-spread),
    ///   3=I (teeth-near), 4=O (rounded), 5=U (pursed).
    /// </summary>
    int Map(string phoneme);

    /// <summary>Scene-scoped phoneme stream → character-track keyframes with `viseme` property.</summary>
    IReadOnlyList<Keyframe> BuildKeyframes(
        IReadOnlyList<PhonemeFrame> phonemes,
        string sceneId,
        string entityId);
}

public sealed class DefaultVisemeMapper : IVisemeMapper
{
    public int Map(string phoneme)
    {
        if (string.IsNullOrWhiteSpace(phoneme)) return 0;
        var p = phoneme.Trim().ToLowerInvariant();

        // IPA-ish + ARPAbet-ish coverage; anything unknown falls to Rest.
        if (p is "m" or "b" or "p" or "sil" or "sp" or "rest" or "_") return 0;
        if (p.StartsWith('a') || p is "aa" or "ah" or "ae" or "aw" or "ay") return 1;
        if (p.StartsWith('e') || p is "eh" or "ey" or "er")                 return 2;
        if (p.StartsWith('i') || p is "ih" or "iy")                         return 3;
        if (p.StartsWith('o') || p is "oh" or "ow" or "ao" or "oy")         return 4;
        if (p.StartsWith('u') || p is "uh" or "uw")                         return 5;

        // Consonants that shape the mouth similarly to a preceding vowel default to Rest;
        // the previous keyframe's viseme interpolates across it in the renderer.
        return 0;
    }

    public IReadOnlyList<Keyframe> BuildKeyframes(
        IReadOnlyList<PhonemeFrame> phonemes,
        string sceneId,
        string entityId)
    {
        if (phonemes.Count == 0) return Array.Empty<Keyframe>();

        var result = new List<Keyframe>();
        foreach (var p in phonemes
                     .Where(p => string.Equals(p.SceneId, sceneId, StringComparison.Ordinal) &&
                                 string.Equals(p.EntityId, entityId, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(p => p.AtSec))
        {
            var v = (double)Map(p.Phoneme);
            result.Add(new Keyframe(p.AtSec * 1000.0,
                new Dictionary<string, double> { ["viseme"] = v, ["opacity"] = 1.0 }));
            // Release to Rest at end of phoneme so consonants reset the mouth.
            result.Add(new Keyframe((p.AtSec + p.DurationSec) * 1000.0,
                new Dictionary<string, double> { ["viseme"] = 0, ["opacity"] = 1.0 }));
        }
        return result;
    }
}
