using Microsoft.AspNetCore.Authorization;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Contracts;
using SharedLibrary.Security;
using SharedLibrary.Services;
using SharedLibrary.Slideshow;

namespace OrchestratorService.Controllers;

/// <summary>
/// INNOVATION-LOCK Phase 2.1 — multilingual recipe endpoint.
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/innovation-lock/multilingual")]
public class MultilingualRecipeController : ControllerBase
{
    // P1.5 — RSA triple flows in via IKeyProvider (charter triple in
    // Development; env-bound triple in non-Development).
    private readonly SignatureKeys Keys;

    public MultilingualRecipeController(IKeyProvider keyProvider)
    {
        if (keyProvider is null) throw new System.ArgumentNullException(nameof(keyProvider));
        Keys = keyProvider.GetReceiptSigningKeys();
    }

    private static readonly System.DateTime FixedCreatedUtc =
        new(2026, 5, 4, 12, 0, 0, System.DateTimeKind.Utc);

    private static readonly Dictionary<string, string[]> Beats = new()
    {
        ["hi"] = new[] { "EPF kya hai", "Kaun yogdaan deta hai", "Brokerage aur byaaj", "Nikalne ke niyam", "Tax laabh" },
        ["en"] = new[] { "What is EPF", "Who contributes", "Interest mechanics", "Withdrawal rules", "Tax benefits" },
        ["ta"] = new[] { "EPF enna", "Yaar palikkiraar", "Vaddi vivaram", "Edukkum vidi", "Vari nanmai" },
        ["te"] = new[] { "EPF ante", "Evaru ichhatadu", "Vaddi vivaram", "Telesi tisukune", "Pannu prayojanam" },
        ["kn"] = new[] { "EPF endare", "Yaaru kotuvaru", "Bandi vivara", "Tegedu vidhi", "Tariki labha" },
        ["mr"] = new[] { "EPF kay aahe", "Kon yogadan deto", "Vyaj tapshil", "Kadhnyache niyam", "Karachi sanvad" },
        ["bn"] = new[] { "EPF ki", "Ke daay kore", "Sud bibaran", "Tola niyom", "Korer subidha" },
    };

    [HttpGet("recipe")]
    public ActionResult<MultilingualRecipe> GetRecipe(
        [FromQuery] string jobId = "demo-multilingual-001",
        [FromQuery] long seed = 12345L,
        [FromQuery] string topic = "How EPF works",
        [FromQuery] string primary = "hi",
        [FromQuery] string additional = "ta,en",
        [FromQuery] int duration = 60)
    {
        var extras = string.IsNullOrWhiteSpace(additional)
            ? System.Array.Empty<string>()
            : additional.Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);

        var job = new JobContract(
            JobId: jobId,
            MasterSeed: seed,
            Mode: JobMode.Slideshow,
            Topic: topic,
            PrimaryLanguage: primary,
            AdditionalLanguages: extras,
            DurationSeconds: duration,
            KernelVersion: "5.9jn",
            CreatedUtc: FixedCreatedUtc);

        var bundle = MultilingualSaga.Run(job, BeatsFor, new SeedService(seed), FixedCreatedUtc, Keys);
        return Ok(bundle);
    }

    [HttpGet("verify")]
    public ActionResult<object> Verify(
        [FromQuery] string jobId = "demo-multilingual-001",
        [FromQuery] long seed = 12345L,
        [FromQuery] string primary = "hi",
        [FromQuery] string additional = "ta,en")
    {
        var extras = string.IsNullOrWhiteSpace(additional)
            ? System.Array.Empty<string>()
            : additional.Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);

        var job = new JobContract(
            JobId: jobId, MasterSeed: seed, Mode: JobMode.Slideshow, Topic: "verify",
            PrimaryLanguage: primary, AdditionalLanguages: extras,
            DurationSeconds: 60, KernelVersion: "5.9jn", CreatedUtc: FixedCreatedUtc);

        var bundle = MultilingualSaga.Run(job, BeatsFor, new SeedService(seed), FixedCreatedUtc, Keys);
        bool bundleValid = MultilingualRecipeSigner.Verify(bundle, Keys.E, Keys.N);
        var perLangValid = bundle.PerLanguage
            .ToDictionary(p => p.LanguageTag, p => RecipeSigner.Verify(p.Recipe, Keys.E, Keys.N));

        // Lipsync coverage (RMS across all per-language voice tracks).
        var allTracks = bundle.PerLanguage
            .SelectMany(p => LipsyncTimingPlanner.PlanAll(p.Recipe.Voice))
            .ToList();
        double lipsyncRmsSeconds = LipsyncTimingPlanner.CoverageErrorRms(allTracks);

        return Ok(new
        {
            bundleValid,
            perLangValid,
            languages = bundle.Languages,
            bundleHash = bundle.BundleHashBlake2b,
            bundleSignature = bundle.BundleSignatureHex,
            lipsyncRmsSeconds,
            lipsyncWithinGate = lipsyncRmsSeconds <= 0.080,
        });
    }

    private static IReadOnlyList<string> BeatsFor(string lang) =>
        Beats.TryGetValue(lang, out var b) ? b : new[] { "Topic intro", "Key drivers", "How it works", "Rules", "Why" };
}
