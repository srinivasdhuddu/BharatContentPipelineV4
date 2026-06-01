using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using SharedLibrary.Contracts;
using SharedLibrary.Services;
using SharedLibrary.Slideshow;
using SharedLibrary.Slideshow.Compositor;
using SharedLibrary.Slideshow.Providers;
using Xunit;

namespace IntegrationTests;

public class SlideshowEndToEndDeterminismTests
{
    private static readonly SignatureKeys Keys = new(
        D: new BigInteger(2753), E: new BigInteger(17), N: new BigInteger(3233));

    private static JobContract MakeJob(string id, long seed) => new(
        JobId: id,
        MasterSeed: seed,
        Mode: JobMode.Slideshow,
        Topic: "How EPF works in India",
        PrimaryLanguage: "hi",
        AdditionalLanguages: new List<string>(),
        DurationSeconds: 60,
        KernelVersion: "5.9jn",
        CreatedUtc: new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc));

    private static string[] Beats() => new[]
    {
        "EPF kya hai", "Kaun yogdaan deta hai", "Brokerage aur byaaj", "Nikalne ke niyam", "Tax laabh"
    };

    private static string FreshTempDir()
    {
        var p = Path.Combine(Path.GetTempPath(), "bcp-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(p);
        return p;
    }

    [Fact]
    public async Task TwoRuns_SameJob_Produce_ContentEqual_MP4_AndManifest()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job1 = MakeJob("job-e2e-001", 12345L);
        var job2 = MakeJob("job-e2e-001", 12345L);

        var r1 = SlideshowSaga.Run(job1, Beats(), new SeedService(job1.MasterSeed), fixedTime, Keys);
        var r2 = SlideshowSaga.Run(job2, Beats(), new SeedService(job2.MasterSeed), fixedTime, Keys);

        var dir1 = FreshTempDir();
        var dir2 = FreshTempDir();
        try
        {
            var images1 = new FakeImageProvider();
            var voices1 = new FakeVoiceProvider();
            var images2 = new FakeImageProvider();
            var voices2 = new FakeVoiceProvider();

            var o1 = await SlideshowCompositor.RenderAsync(r1, images1, voices1, new FakeFfmpegRunner(dir1), dir1);
            var o2 = await SlideshowCompositor.RenderAsync(r2, images2, voices2, new FakeFfmpegRunner(dir2), dir2);

            Assert.True(o1.Success);
            Assert.True(o2.Success);
            Assert.Equal(o1.Manifest.ManifestHashBlake2b, o2.Manifest.ManifestHashBlake2b);
            Assert.Equal(o1.Mp4ContentHashBlake2b, o2.Mp4ContentHashBlake2b);

            var bytes1 = File.ReadAllBytes(Path.Combine(dir1, o1.Manifest.OutputMp4Path));
            var bytes2 = File.ReadAllBytes(Path.Combine(dir2, o2.Manifest.OutputMp4Path));
            Assert.Equal(bytes1, bytes2);
        }
        finally
        {
            Directory.Delete(dir1, true);
            Directory.Delete(dir2, true);
        }
    }

    [Fact]
    public async Task DifferentSeed_Produces_DifferentMP4()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var jobA = MakeJob("job-e2e-002", 1L);
        var jobB = MakeJob("job-e2e-002", 2L);

        var rA = SlideshowSaga.Run(jobA, Beats(), new SeedService(jobA.MasterSeed), fixedTime, Keys);
        var rB = SlideshowSaga.Run(jobB, Beats(), new SeedService(jobB.MasterSeed), fixedTime, Keys);

        var dirA = FreshTempDir();
        var dirB = FreshTempDir();
        try
        {
            var oA = await SlideshowCompositor.RenderAsync(rA, new FakeImageProvider(), new FakeVoiceProvider(), new FakeFfmpegRunner(dirA), dirA);
            var oB = await SlideshowCompositor.RenderAsync(rB, new FakeImageProvider(), new FakeVoiceProvider(), new FakeFfmpegRunner(dirB), dirB);
            Assert.NotEqual(oA.Mp4ContentHashBlake2b, oB.Mp4ContentHashBlake2b);
        }
        finally
        {
            Directory.Delete(dirA, true);
            Directory.Delete(dirB, true);
        }
    }

    [Fact]
    public async Task ImageCache_HitsOnSecondCall_ForSameRequest()
    {
        var images = new FakeImageProvider();
        var req = new ImageRenderRequest("seed1", "test", 1920, 1080, "indic", 42);
        var r1 = await images.RenderAsync(req);
        var r2 = await images.RenderAsync(req);
        Assert.False(r1.FromCache);
        Assert.True(r2.FromCache);
        Assert.Equal(r1.PngBytes, r2.PngBytes);
        Assert.Equal(r1.CacheKey, r2.CacheKey);
    }

    [Fact]
    public async Task VoiceCache_HitsOnSecondCall_AndDurationHonoured()
    {
        var voices = new FakeVoiceProvider();
        var req = new VoiceRenderRequest("hello", "hi", "indic-hi-female-01", 2.5, 99);
        var v1 = await voices.SynthesizeAsync(req);
        var v2 = await voices.SynthesizeAsync(req);
        Assert.False(v1.FromCache);
        Assert.True(v2.FromCache);
        Assert.Equal(v1.PcmBytes, v2.PcmBytes);
        Assert.Equal(2.5, v1.ActualDurationSeconds, 3);
        // 22050 Hz * 2.5s * 2 bytes (16-bit mono).
        Assert.Equal(22050 * 2 * 2 + (int)Math.Round(0.5 * 22050) * 2, v1.PcmBytes.Length);
    }

    [Fact]
    public async Task Manifest_Contains_PerShotImage_And_Voice_Inputs()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job = MakeJob("job-e2e-003", 7L);
        var r = SlideshowSaga.Run(job, Beats(), new SeedService(job.MasterSeed), fixedTime, Keys);
        var dir = FreshTempDir();
        try
        {
            var o = await SlideshowCompositor.RenderAsync(r, new FakeImageProvider(), new FakeVoiceProvider(), new FakeFfmpegRunner(dir), dir);
            Assert.Equal(r.Plan.Shots.Count, o.Manifest.Images.Count);
            Assert.Equal(r.Plan.Shots.Count, o.Manifest.Voices.Count);
            Assert.Contains("zoompan", o.Manifest.FilterGraph);
            Assert.Contains("concat=n=", o.Manifest.FilterGraph);
        }
        finally { Directory.Delete(dir, true); }
    }
}
