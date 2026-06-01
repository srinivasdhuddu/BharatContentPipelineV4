using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharedLibrary.Contracts;
using SharedLibrary.Services;
using SharedLibrary.Slideshow;
using Xunit;

namespace IntegrationTests;

public class LipsyncTimingPlannerTests
{
    private static readonly SignatureKeys Keys = new(
        D: new BigInteger(2753), E: new BigInteger(17), N: new BigInteger(3233));
    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    private static SlideshowRecipe MakeRecipe(string lang)
    {
        var beats = new[] { "Topic intro", "Key drivers", "How it works", "Rules", "Why" };
        var job = new JobContract(
            JobId: "lipsync-001",
            MasterSeed: 12345L,
            Mode: JobMode.Slideshow,
            Topic: "demo",
            PrimaryLanguage: lang,
            AdditionalLanguages: Array.Empty<string>(),
            DurationSeconds: 60,
            KernelVersion: "5.9jn",
            CreatedUtc: FixedUtc);
        return SlideshowSaga.Run(job, beats, new SeedService(job.MasterSeed), FixedUtc, Keys);
    }

    [Fact]
    public void Plan_Produces_OneTrackPerVoiceLine_With_Phonemes()
    {
        var r = MakeRecipe("hi");
        var tracks = LipsyncTimingPlanner.PlanAll(r.Voice);
        Assert.Equal(r.Voice.Count, tracks.Count);
        Assert.All(tracks, t => Assert.NotEmpty(t.Phonemes));
    }

    [Fact]
    public void Coverage_RMS_Below_80ms_Across_All_Indic_Languages()
    {
        foreach (var lang in MultilingualSaga.SupportedLanguages)
        {
            var r = MakeRecipe(lang);
            var tracks = LipsyncTimingPlanner.PlanAll(r.Voice);
            double rms = LipsyncTimingPlanner.CoverageErrorRms(tracks);
            Assert.True(rms <= 0.080, $"language {lang} RMS={rms:F4}s exceeds 80ms gate");
        }
    }

    [Fact]
    public void Phoneme_Timestamps_Are_Monotonic_NonOverlapping_Within_VoiceWindow()
    {
        var r = MakeRecipe("ta");
        foreach (var v in r.Voice)
        {
            var t = LipsyncTimingPlanner.PlanFor(v);
            Assert.True(t.Phonemes[0].StartSeconds >= v.StartSeconds - 1e-6);
            Assert.True(t.Phonemes[^1].EndSeconds <= v.EndSeconds + 1e-6);
            for (int i = 1; i < t.Phonemes.Count; i++)
                Assert.True(t.Phonemes[i].StartSeconds >= t.Phonemes[i - 1].EndSeconds - 1e-6);
        }
    }

    [Fact]
    public void Same_VoiceLine_Yields_Identical_Track()
    {
        var r = MakeRecipe("en");
        var v = r.Voice[2];
        var t1 = LipsyncTimingPlanner.PlanFor(v);
        var t2 = LipsyncTimingPlanner.PlanFor(v);
        Assert.Equal(t1.Phonemes.Count, t2.Phonemes.Count);
        for (int i = 0; i < t1.Phonemes.Count; i++)
        {
            Assert.Equal(t1.Phonemes[i].StartSeconds, t2.Phonemes[i].StartSeconds);
            Assert.Equal(t1.Phonemes[i].EndSeconds, t2.Phonemes[i].EndSeconds);
            Assert.Equal(t1.Phonemes[i].Viseme, t2.Phonemes[i].Viseme);
        }
    }

    [Fact]
    public void Reason_Carries_VL_cog_multilingual_lipsync_Namespace()
    {
        var r = MakeRecipe("hi");
        var t = LipsyncTimingPlanner.PlanFor(r.Voice[0]);
        Assert.StartsWith("VL.cog.multilingual.lipsync", t.Reason);
    }
}
