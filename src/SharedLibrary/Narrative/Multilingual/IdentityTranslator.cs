using System;

namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS §H — pass-through translator. Used for the source-language localisation case
/// (where the source code equals the target code) and as a deterministic test stub.
///
/// <para>
/// When the target language differs from the source, this translator emits a deterministic
/// language-tagged form (<c>"[{targetCode}] {original}"</c>) so downstream tests can verify
/// per-language divergence without depending on a real translation engine.
/// </para>
/// </summary>
public sealed class IdentityTranslator : ITranslator
{
    public static readonly IdentityTranslator Instance = new();

    public string Translate(string text, string sourceLanguageCode, string targetLanguageCode)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (string.IsNullOrWhiteSpace(sourceLanguageCode))
            throw new ArgumentException("Source language code must be non-empty.", nameof(sourceLanguageCode));
        if (string.IsNullOrWhiteSpace(targetLanguageCode))
            throw new ArgumentException("Target language code must be non-empty.", nameof(targetLanguageCode));

        if (string.Equals(sourceLanguageCode, targetLanguageCode, StringComparison.OrdinalIgnoreCase))
            return text;
        if (text.Length == 0)
            return text;

        return $"[{targetLanguageCode}] {text}";
    }
}
