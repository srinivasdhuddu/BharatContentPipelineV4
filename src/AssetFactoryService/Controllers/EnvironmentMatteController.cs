// Cinema OS A.6 (KAN-6) — Environment matte controller.
//
// POST /api/environment/matte
// Body: { envId, index, prompt, loraFileName?, seed? }
// Response: 200 { envId, index, localFilePath, publicUrl, seed, prompt }
//          502 ComfyUI unreachable / workflow failure
//          504 timeout

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using AssetFactoryService.Services.Environments;
using Microsoft.AspNetCore.Mvc;

namespace AssetFactoryService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/environment")]
public sealed class EnvironmentMatteController : ControllerBase
{
    private readonly IEnvironmentMatteService _matte;
    private readonly ILogger<EnvironmentMatteController> _log;

    public EnvironmentMatteController(IEnvironmentMatteService matte,
        ILogger<EnvironmentMatteController> log)
    {
        _matte = matte;
        _log = log;
    }

    public sealed record GenerateRequest(string EnvId, int Index, string Prompt,
        string? LoraFileName, long Seed);

    [HttpPost("matte")]
    public async Task<IActionResult> Generate([FromBody] GenerateRequest body, CancellationToken ct)
    {
        if (body is null || string.IsNullOrWhiteSpace(body.EnvId) || string.IsNullOrWhiteSpace(body.Prompt))
            return BadRequest(new { error = "envId and prompt are required." });

        try
        {
            var result = await _matte.GenerateAsync(body.EnvId, body.Index, body.Prompt,
                body.LoraFileName, body.Seed, ct).ConfigureAwait(false);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            _log.LogWarning(ex, "Env matte gen failed env={Env} idx={Idx}", body.EnvId, body.Index);
            return StatusCode(502, new { error = ex.Message });
        }
        catch (TimeoutException ex)
        {
            _log.LogError(ex, "ComfyUI timeout env={Env}", body.EnvId);
            return StatusCode(504, new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Unexpected env-matte error.");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}
