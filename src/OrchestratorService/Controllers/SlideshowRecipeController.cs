using Microsoft.AspNetCore.Authorization;
using System.Linq;
using System.Numerics;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Contracts;
using SharedLibrary.Security;
using SharedLibrary.Services;
using SharedLibrary.Slideshow;

namespace OrchestratorService.Controllers;

/// <summary>
/// INNOVATION-LOCK Phase 1.9 — Slideshow recipe endpoint backing the
/// Angular Creator Console "Recipe Inspector" surface and the four
/// Playwright phase-1 gates. The endpoint is purely a deterministic
/// projection of (jobId, masterSeed, topic) -&gt; SlideshowRecipe; it
/// does not touch the orchestrator DB. Two calls with the same query
/// string MUST yield byte-equal canonical JSON and the same RSA
/// signature. This is the on-the-wire proof of the determinism claim.
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/innovation-lock/slideshow")]
public class SlideshowRecipeController : ControllerBase
{
    // P1.5 — RSA triple flows in via IKeyProvider. Development binding is
    // the charter triple (D=2753, E=17, N=3233), matching the test fixture
    // so Playwright + xUnit + server signatures remain identical.
    private readonly SignatureKeys Keys;

    public SlideshowRecipeController(IKeyProvider keyProvider)
    {
        if (keyProvider is null) throw new System.ArgumentNullException(nameof(keyProvider));
        Keys = keyProvider.GetReceiptSigningKeys();
    }

    private static readonly DateTime FixedCreatedUtc =
        new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// GET /api/innovation-lock/slideshow/recipe?jobId=...&amp;seed=...&amp;topic=...&amp;language=hi&amp;duration=60
    /// Returns the signed SlideshowRecipe in canonical JSON shape.
    /// </summary>
    [HttpGet("recipe")]
    public ActionResult<SlideshowRecipe> GetRecipe(
        [FromQuery] string jobId = "demo-job-001",
        [FromQuery] long seed = 12345L,
        [FromQuery] string topic = "How EPF works in India",
        [FromQuery] string language = "hi",
        [FromQuery] int duration = 60)
    {
        var beats = DefaultBeatsFor(language);
        var job = new JobContract(
            JobId: jobId,
            MasterSeed: seed,
            Mode: JobMode.Slideshow,
            Topic: topic,
            PrimaryLanguage: language,
            AdditionalLanguages: System.Array.Empty<string>(),
            DurationSeconds: duration,
            KernelVersion: "5.9jn",
            CreatedUtc: FixedCreatedUtc);

        var recipe = SlideshowSaga.Run(job, beats, new SeedService(seed), FixedCreatedUtc, Keys);
        return Ok(recipe);
    }

    /// <summary>
    /// GET /api/innovation-lock/slideshow/verify?jobId=...&amp;seed=...
    /// Reproduces the recipe server-side and verifies its RSA signature.
    /// Returns { valid, expectedSignatureHex, actualSignatureHex, contentHash }.
    /// </summary>
    [HttpGet("verify")]
    public ActionResult<object> Verify(
        [FromQuery] string jobId = "demo-job-001",
        [FromQuery] long seed = 12345L,
        [FromQuery] string topic = "How EPF works in India",
        [FromQuery] string language = "hi",
        [FromQuery] int duration = 60)
    {
        var beats = DefaultBeatsFor(language);
        var job = new JobContract(
            JobId: jobId, MasterSeed: seed, Mode: JobMode.Slideshow, Topic: topic,
            PrimaryLanguage: language, AdditionalLanguages: System.Array.Empty<string>(),
            DurationSeconds: duration, KernelVersion: "5.9jn", CreatedUtc: FixedCreatedUtc);

        var recipe = SlideshowSaga.Run(job, beats, new SeedService(seed), FixedCreatedUtc, Keys);
        bool ok = RecipeSigner.Verify(recipe, Keys.E, Keys.N);

        return Ok(new
        {
            valid = ok,
            jobId = recipe.JobId,
            shotCount = recipe.Plan.Shots.Count,
            contentHash = recipe.ContentHashBlake2b,
            signatureHex = recipe.SignatureHex,
            reasonCount = recipe.Reasons.Count,
            reasonNamespaces = recipe.Reasons.Select(r => r.Namespace).Distinct().OrderBy(x => x).ToArray()
        });
    }

    private static string[] DefaultBeatsFor(string language) => language switch
    {
        "hi" => new[] { "EPF kya hai", "Kaun yogdaan deta hai", "Brokerage aur byaaj", "Nikalne ke niyam", "Tax laabh" },
        "en" => new[] { "What is EPF", "Who contributes", "Interest mechanics", "Withdrawal rules", "Tax benefits" },
        _    => new[] { "Topic intro", "Key drivers", "How it works", "Rules and limits", "Why it matters" },
    };
}
