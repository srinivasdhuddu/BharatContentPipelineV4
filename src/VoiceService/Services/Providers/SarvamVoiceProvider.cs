// Cinema OS A.1 (KAN-15) — Sarvam adapter for IVoiceProvider.
// Wraps the existing SarvamVoiceService.SynthesizeBytesAsync. Voice id == Sarvam
// speaker name (e.g. "arya", "abhilash", "manisha"). Language is taken from the
// request and mapped to Sarvam's "xx-IN" code internally.

using SharedLibrary.Enums;
using SharedLibrary.Voice;

namespace VoiceService.Services.Providers;

public sealed class SarvamVoiceProvider : IVoiceProvider
{
    private static readonly IReadOnlyList<VoiceDescriptor> KnownVoices =
    [
        new("anushka", "Anushka (Hindi/Bengali/Punjabi female)", "hi-IN", "female"),
        new("manisha", "Manisha (Tamil/Marathi/Odia female)",   "ta-IN", "female"),
        new("vidya",   "Vidya (Telugu/Malayalam female)",       "te-IN", "female"),
        new("arya",    "Arya (English/Kannada/Gujarati female narrator)", "en-IN", "female"),
        new("abhilash","Abhilash (Hindi male)",                 "hi-IN", "male"),
        new("karun",   "Karun (Hindi male warm)",               "hi-IN", "male"),
        new("hitesh",  "Hitesh (Hindi male young)",             "hi-IN", "male")
    ];

    private readonly SarvamVoiceService _sarvam;
    private readonly ILogger<SarvamVoiceProvider> _log;

    public SarvamVoiceProvider(SarvamVoiceService sarvam, ILogger<SarvamVoiceProvider> log)
    {
        _sarvam = sarvam;
        _log = log;
    }

    public string Id => "sarvam";
    public string DisplayName => "Sarvam AI (cloud, paid)";
    public bool IsAvailable => true; // Cloud — assume available; failures surface at synth time.

    public IReadOnlyList<VoiceDescriptor> ListVoices() => KnownVoices;

    public async Task<VoiceSynthesisResult> SynthesizeAsync(
        VoiceSynthesisRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<Language>(request.Language, ignoreCase: true, out var lang))
        {
            // Sarvam language strings come in as either enum names ("English") or
            // BCP-47 ("en-IN"). Map BCP-47 to enum.
            lang = MapBcp47(request.Language);
        }

        _log.LogInformation("Sarvam provider: synth voice={Voice} lang={Lang} chars={Chars}",
            request.VoiceId, lang, request.Text.Length);

        var bytes = await _sarvam.SynthesizeBytesAsync(request.Text, lang, request.VoiceId, ct)
            .ConfigureAwait(false);
        var duration = WavInspector.GetDurationSeconds(bytes);
        return new VoiceSynthesisResult(bytes, duration, Id, request.VoiceId);
    }

    private static Language MapBcp47(string code) => code.ToLowerInvariant() switch
    {
        "en-in" or "en" => Language.English,
        "hi-in" or "hi" => Language.Hindi,
        "te-in" or "te" => Language.Telugu,
        "ta-in" or "ta" => Language.Tamil,
        "kn-in" or "kn" => Language.Kannada,
        "ml-in" or "ml" => Language.Malayalam,
        "bn-in" or "bn" => Language.Bengali,
        "mr-in" or "mr" => Language.Marathi,
        "gu-in" or "gu" => Language.Gujarati,
        "pa-in" or "pa" => Language.Punjabi,
        "od-in" or "or-in" or "od" or "or" => Language.Odia,
        _ => Language.English
    };
}
