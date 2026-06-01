// Cinema OS Phase X · M.1b.2 (KAN-21) — FirstMovie speaker preset registry.
//
// Locks the three canonical speakers used by the M.1 (KAN-9) talking-head
// pipeline to specific provider+voice combinations on the IndicTtsService
// (AI4Bharat Indic-Parler-TTS) sidecar. These ids are the ones the Python
// sidecar registers in its VOICES catalog (see src/IndicTtsService/app.py),
// so the mapping is stable across restarts and surface area.
//
// Adding speakers here is honest evolution; renaming is breaking. Do not
// silently swap voice ids — the determinism story requires that the same
// `voiceSpeaker` always resolves to the same provider+voice+language tuple.

namespace VoiceService.Services;

public sealed record FirstMovieSpeakerPreset(
    string SpeakerKey,        // canonical, lower-case: "krishna" | "arjuna" | "narrator"
    string ProviderId,        // e.g. "indic-tts"
    string VoiceId,           // e.g. "krishna-male-warm" — exists in IndicTtsService /voices
    string Language,          // BCP-47, e.g. "en-IN"
    string Description);      // short prose describing what the preset sounds like

public static class FirstMovieSpeakerPresets
{
    public const string ProviderId = "indic-tts";

    private static readonly Dictionary<string, FirstMovieSpeakerPreset> _byKey =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["krishna"] = new(
                SpeakerKey: "krishna",
                ProviderId: ProviderId,
                VoiceId:    "krishna-male-warm",
                Language:   "en-IN",
                Description:"Calm, deep male voice with a warm, wise tone."),

            ["arjuna"] = new(
                SpeakerKey: "arjuna",
                ProviderId: ProviderId,
                VoiceId:    "arjuna-male-young",
                Language:   "en-IN",
                Description:"Young male voice with an earnest, slightly anxious tone."),

            ["narrator"] = new(
                SpeakerKey: "narrator",
                ProviderId: ProviderId,
                VoiceId:    "narrator-female-epic",
                Language:   "en-IN",
                Description:"Confident female narrator with an authoritative, poised tone."),
        };

    public static IReadOnlyCollection<FirstMovieSpeakerPreset> All => _byKey.Values;

    public static IReadOnlyCollection<string> Keys => _byKey.Keys;

    public static bool TryGet(string speaker, out FirstMovieSpeakerPreset preset)
    {
        if (string.IsNullOrWhiteSpace(speaker)) { preset = null!; return false; }
        return _byKey.TryGetValue(speaker.Trim(), out preset!);
    }

    public static FirstMovieSpeakerPreset Get(string speaker)
        => TryGet(speaker, out var p)
            ? p
            : throw new KeyNotFoundException(
                $"Unknown FirstMovie voiceSpeaker '{speaker}'. " +
                $"Expected one of: {string.Join(", ", _byKey.Keys)}.");
}
