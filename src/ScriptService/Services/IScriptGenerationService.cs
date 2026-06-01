using SharedLibrary.Models;
using SharedLibrary.DTOs;

namespace ScriptService.Services;

public interface IScriptGenerationService
{
    Task<Script> GenerateAsync(CreateJobRequest request, Guid jobId, CancellationToken ct = default);
}
