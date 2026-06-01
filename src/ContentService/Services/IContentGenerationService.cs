using SharedLibrary.Models;

namespace ContentService.Services;

public interface IContentGenerationService
{
    Task<GeneratedScript> GenerateAsync(ScriptRequest request, CancellationToken ct = default);
}
