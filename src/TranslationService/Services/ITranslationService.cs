using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace TranslationService.Services;

public interface ITranslationService
{
    /// <summary>Translate the English master script into a single target language.</summary>
    Task<LanguageVariant> TranslateAsync(Script script, Language targetLanguage,
        CancellationToken ct = default);

    /// <summary>Translate to all 11 languages in parallel.</summary>
    Task<List<LanguageVariant>> TranslateAllAsync(Script script,
        CancellationToken ct = default);
}
