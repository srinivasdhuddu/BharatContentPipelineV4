using System;
using System.Collections.Generic;
using SharedLibrary.Contracts;
using SharedLibrary.Services;

namespace SharedLibrary.Slideshow;

/// <summary>
/// INNOVATION-LOCK Phase 1.3 — the slideshow saga. Pure, deterministic
/// orchestration: takes a JobContract + script beats and produces a
/// fully-formed SlideshowRecipe (plan, voice spec, caption spec, reasons,
/// hash, signature). No external services touched here — this is the
/// authoritative blueprint that downstream renderers (image API, voice
/// API, ffmpeg compositor) consume to produce the final MP4.
///
/// Determinism contract: two invocations with the same (JobContract,
/// captionBeats) MUST yield byte-equal canonical JSON.
/// </summary>
public static class SlideshowSaga
{
    private const string Ns = "VL.cog.slideshow.saga";

    public static SlideshowRecipe Run(
        JobContract job,
        IReadOnlyList<string> captionBeats,
        ISeedService seeds,
        DateTime fixedCreatedUtc,
        SignatureKeys keys)
    {
        if (job is null) throw new ArgumentNullException(nameof(job));
        if (captionBeats is null) throw new ArgumentNullException(nameof(captionBeats));
        if (captionBeats.Count == 0) throw new ArgumentException("Need at least one caption beat.", nameof(captionBeats));
        if (seeds is null) throw new ArgumentNullException(nameof(seeds));

        var aggregator = new ReasonAggregator();

        // Stage A — plan.
        var plan = SlideshowLanePlanner.Plan(job, captionBeats, seeds);
        aggregator.AddAll(job.JobId, "slideshow.plan", plan.Reasons);

        // Stage B — voice spec (timing fixed by plan; voice id deterministic per language).
        var voice = BuildVoiceLines(job, plan, seeds);
        aggregator.Add(job.JobId, "slideshow.voice",
            "VL.cog.slideshow.voice", $"VL.cog.slideshow.voice lang={job.PrimaryLanguage} lines={voice.Count}");

        // Stage C — caption track (matches voice timing, language honoured).
        var captions = BuildCaptions(plan, voice);
        aggregator.Add(job.JobId, "slideshow.caption",
            "VL.cog.slideshow.caption", $"VL.cog.slideshow.caption entries={captions.Count}");

        var snap = aggregator.Snapshot();
        var reasonDtos = new List<ReasonTraceDto>(snap.Count);
        foreach (var t in snap) reasonDtos.Add(new ReasonTraceDto(t.StageId, t.Namespace, t.Reason));

        var recipe = new SlideshowRecipe(
            JobId: job.JobId,
            MasterSeed: job.MasterSeed,
            Mode: job.Mode.ToString(),
            PrimaryLanguage: job.PrimaryLanguage,
            AdditionalLanguages: job.AdditionalLanguages,
            DurationSeconds: job.DurationSeconds,
            KernelVersion: job.KernelVersion,
            CreatedUtcIso: fixedCreatedUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", System.Globalization.CultureInfo.InvariantCulture),
            Plan: plan,
            Voice: voice,
            Captions: captions,
            Reasons: reasonDtos,
            ContentHashBlake2b: "",
            SignatureHex: "");

        return RecipeSigner.Sign(recipe, keys.D, keys.E, keys.N);
    }

    private static List<VoiceLine> BuildVoiceLines(JobContract job, SlideshowPlan plan, ISeedService seeds)
    {
        var rng = seeds.NewRandom(seeds.DerivePrimitive("slideshow.voice", "voiceId"));
        // Deterministic voice-id selection per language.
        string voiceId = job.PrimaryLanguage switch
        {
            "hi" => "indic-hi-female-01",
            "ta" => "indic-ta-female-01",
            "te" => "indic-te-female-01",
            "kn" => "indic-kn-female-01",
            "mr" => "indic-mr-female-01",
            "bn" => "indic-bn-female-01",
            "en" => "indic-en-neutral-01",
            _ => "indic-default-01"
        };

        var lines = new List<VoiceLine>(plan.Shots.Count);
        double cursor = 0.0;
        for (int i = 0; i < plan.Shots.Count; i++)
        {
            var s = plan.Shots[i];
            double start = Math.Round(cursor, 3);
            double end = Math.Round(cursor + s.DurationSeconds, 3);
            lines.Add(new VoiceLine(
                ShotIndex: i,
                Text: s.CaptionText,
                LanguageTag: job.PrimaryLanguage,
                VoiceId: voiceId,
                TargetDurationSeconds: Math.Round(s.DurationSeconds, 3),
                StartSeconds: start,
                EndSeconds: end));
            cursor = end;
        }
        return lines;
    }

    private static List<CaptionEntry> BuildCaptions(SlideshowPlan plan, IReadOnlyList<VoiceLine> voice)
    {
        var caps = new List<CaptionEntry>(voice.Count);
        for (int i = 0; i < voice.Count; i++)
        {
            var v = voice[i];
            caps.Add(new CaptionEntry(
                Index: i,
                StartSeconds: v.StartSeconds,
                EndSeconds: v.EndSeconds,
                Text: v.Text,
                LanguageTag: v.LanguageTag));
        }
        return caps;
    }
}

/// <summary>
/// RSA key triple used by RecipeSigner. In production this is loaded
/// from a secure store; tests use deterministic small primes.
/// </summary>
public sealed record SignatureKeys(System.Numerics.BigInteger D, System.Numerics.BigInteger E, System.Numerics.BigInteger N);
