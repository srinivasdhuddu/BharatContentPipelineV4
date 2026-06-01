namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS §H — pluggable text translator surface for the multilingual compiler.
///
/// <para>
/// SharedLibrary keeps no network deps; the real translator (LLM-backed, Azure/OpenAI/etc.)
/// lives in <c>TranslationService</c> and is injected as an <see cref="ITranslator"/> at the
/// orchestrator layer. SharedLibrary ships <see cref="IdentityTranslator"/> for tests and
/// for the source-language pass-through case.
/// </para>
/// <para>
/// Determinism contract: a translator is permitted to be non-deterministic (LLMs are), but
/// the multilingual compiler that consumes it must remain deterministic <i>for a fixed
/// translator output</i>. Tests inject deterministic stubs.
/// </para>
/// </summary>
public interface ITranslator
{
    /// <summary>Translate <paramref name="text"/> from <paramref name="sourceLanguageCode"/>
    /// to <paramref name="targetLanguageCode"/>. Empty input returns empty output.</summary>
    string Translate(string text, string sourceLanguageCode, string targetLanguageCode);
}
