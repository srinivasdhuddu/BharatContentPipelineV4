using SharedLibrary.Models;

namespace ContentService.Services;

public interface IClaudeApiService
{
    Task<GeneratedScript> GenerateScriptAsync(ScriptRequest request);
}
