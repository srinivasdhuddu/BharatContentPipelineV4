using System;
using System.Collections.Generic;
using SharedLibrary.Contracts;
using SharedLibrary.Services;

namespace SharedLibrary.Slideshow;

/// <summary>
/// INNOVATION-LOCK Phase 2.1 — multilingual fan-out saga.
///
/// Takes a single JobContract whose PrimaryLanguage + AdditionalLanguages
/// describe the target language set, and produces a MultilingualRecipe:
/// one signed SlideshowRecipe per language plus a top-level Blake2b
/// content hash + RSA signature over the per-language hash list, so the
/// whole multilingual bundle has a single provable identity.
///
/// Determinism contract: same (JobContract, language order) -&gt; byte-equal
/// per-language recipes AND byte-equal multilingual hash + signature.
///
/// Per-language seed derivation: SeedService.DerivePrimitive("multilingual",
/// languageTag) -&gt; per-language SeedService instance, so each language
/// fan-out is deterministic AND independent of the others.
/// </summary>
public static class MultilingualSaga
{
    private const string Ns = "VL.cog.multilingual.saga";

    /// <summary>
    /// The 7 Indic-first supported languages. Order is canonical.
    /// </summary>
    public static readonly IReadOnlyList<string> SupportedLanguages = new[]
    {
        "hi", "ta", "te", "kn", "mr", "bn", "en"
    };

    public static MultilingualRecipe Run(
        JobContract job,
        Func<string, IReadOnlyList<string>> beatsForLanguage,
        ISeedService seeds,
        DateTime fixedCreatedUtc,
        SignatureKeys keys)
    {
        if (job is null) throw new ArgumentNullException(nameof(job));
        if (beatsForLanguage is null) throw new ArgumentNullException(nameof(beatsForLanguage));
        if (seeds is null) throw new ArgumentNullException(nameof(seeds));

        var languages = ResolveLanguages(job);
        var perLanguage = new List<LanguageRecipe>(languages.Count);
        var aggregator = new ReasonAggregator();

        for (int i = 0; i < languages.Count; i++)
        {
            string lang = languages[i];
            ValidateLanguage(lang);

            var beats = beatsForLanguage(lang) ?? throw new ArgumentException(
                $"beatsForLanguage returned null for '{lang}'", nameof(beatsForLanguage));
            if (beats.Count == 0)
                throw new ArgumentException($"beatsForLanguage returned empty for '{lang}'", nameof(beatsForLanguage));

            // Per-language deterministic sub-seed.
            int subSeed = seeds.DerivePrimitive("multilingual", lang);
            var langSeeds = new SeedService(subSeed);

            // Per-language sub-job: same JobId, same masterSeed (carried for traceability)
            // but PrimaryLanguage rewritten to the current target. AdditionalLanguages cleared
            // so the per-language recipe is self-contained.
            var subJob = new JobContract(
                JobId: job.JobId,
                MasterSeed: job.MasterSeed,
                Mode: job.Mode,
                Topic: job.Topic,
                PrimaryLanguage: lang,
                AdditionalLanguages: Array.Empty<string>(),
                DurationSeconds: job.DurationSeconds,
                KernelVersion: job.KernelVersion,
                CreatedUtc: job.CreatedUtc);

            var recipe = SlideshowSaga.Run(subJob, beats, langSeeds, fixedCreatedUtc, keys);
            perLanguage.Add(new LanguageRecipe(
                LanguageTag: lang,
                ContentHashBlake2b: recipe.ContentHashBlake2b,
                SignatureHex: recipe.SignatureHex,
                Recipe: recipe));

            aggregator.Add(job.JobId, "multilingual",
                "VL.cog.multilingual",
                $"VL.cog.multilingual lang={lang} hash={recipe.ContentHashBlake2b[..16]}... shots={recipe.Plan.Shots.Count}");
        }

        aggregator.Add(job.JobId, "multilingual",
            "VL.cog.multilingual.summary",
            $"VL.cog.multilingual.summary languages={languages.Count} primary={job.PrimaryLanguage}");

        var snap = aggregator.Snapshot();
        var reasonDtos = new List<ReasonTraceDto>(snap.Count);
        foreach (var t in snap) reasonDtos.Add(new ReasonTraceDto(t.StageId, t.Namespace, t.Reason));

        var prelim = new MultilingualRecipe(
            JobId: job.JobId,
            MasterSeed: job.MasterSeed,
            PrimaryLanguage: job.PrimaryLanguage,
            Languages: languages,
            KernelVersion: job.KernelVersion,
            CreatedUtcIso: fixedCreatedUtc.ToUniversalTime().ToString(
                "yyyy-MM-ddTHH:mm:ss.fffffffZ", System.Globalization.CultureInfo.InvariantCulture),
            PerLanguage: perLanguage,
            Reasons: reasonDtos,
            BundleHashBlake2b: "",
            BundleSignatureHex: "");

        return MultilingualRecipeSigner.Sign(prelim, keys.D, keys.E, keys.N);
    }

    private static IReadOnlyList<string> ResolveLanguages(JobContract job)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<string>();
        if (!string.IsNullOrWhiteSpace(job.PrimaryLanguage) && seen.Add(job.PrimaryLanguage))
            ordered.Add(job.PrimaryLanguage);
        if (job.AdditionalLanguages is not null)
        {
            foreach (var l in job.AdditionalLanguages)
            {
                if (!string.IsNullOrWhiteSpace(l) && seen.Add(l)) ordered.Add(l);
            }
        }
        if (ordered.Count == 0)
            throw new ArgumentException("JobContract must specify at least PrimaryLanguage.");
        return ordered;
    }

    private static void ValidateLanguage(string lang)
    {
        foreach (var s in SupportedLanguages)
            if (string.Equals(s, lang, StringComparison.Ordinal)) return;
        throw new ArgumentException($"Unsupported language '{lang}'. Supported: {string.Join(",", SupportedLanguages)}");
    }
}

/// <summary>
/// One language's signed slideshow recipe inside a multilingual bundle.
/// </summary>
public sealed record LanguageRecipe(
    string LanguageTag,
    string ContentHashBlake2b,
    string SignatureHex,
    SlideshowRecipe Recipe);

/// <summary>
/// Top-level multilingual bundle. BundleHashBlake2b is the Blake2b-256 of
/// canonical JSON (stripping the bundle hash + bundle signature), and
/// BundleSignatureHex is the textbook RSA signature of that hash.
/// </summary>
public sealed record MultilingualRecipe(
    string JobId,
    long MasterSeed,
    string PrimaryLanguage,
    IReadOnlyList<string> Languages,
    string KernelVersion,
    string CreatedUtcIso,
    IReadOnlyList<LanguageRecipe> PerLanguage,
    IReadOnlyList<ReasonTraceDto> Reasons,
    string BundleHashBlake2b,
    string BundleSignatureHex);
