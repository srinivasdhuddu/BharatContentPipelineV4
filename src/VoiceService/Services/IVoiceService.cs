using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace VoiceService.Services;

public interface IVoiceService
{
    /// <summary>
    /// Synthesise narration audio for a language variant using ElevenLabs. // LAW-6-FALLBACK-OK
    /// Returns the path to the saved MP3 file.
    /// </summary>
    Task<string> SynthesiseAsync(LanguageVariant variant, CancellationToken ct = default);
}
