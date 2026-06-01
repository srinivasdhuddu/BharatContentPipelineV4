using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharedLibrary.Contracts;
using SharedLibrary.Services;
using SharedLibrary.Slideshow;
using Xunit;

namespace IntegrationTests;

public class SlideshowSagaDeterminismTests
{
    // Small RSA key triple (textbook only; for determinism tests).
    // n = p*q, p=61, q=53, phi=3120, e=17, d=2753.
    private static readonly SignatureKeys Keys = new(
        D: new BigInteger(2753),
        E: new BigInteger(17),
        N: new BigInteger(3233));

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

    private static IReadOnlyList<string> Beats() => new[]
    {
        "EPF kya hai",
        "Kaun yogdaan deta hai",
        "Brokerage aur byaaj",
        "Nikalne ke niyam",
        "Tax laabh"
    };

    [Fact]
    public void TwoRuns_SameInputs_Produce_ByteEqual_Recipe()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job1 = MakeJob("job-001", 12345L);
        var job2 = MakeJob("job-001", 12345L);

        var r1 = SlideshowSaga.Run(job1, Beats(), new SeedService(job1.MasterSeed), fixedTime, Keys);
        var r2 = SlideshowSaga.Run(job2, Beats(), new SeedService(job2.MasterSeed), fixedTime, Keys);

        var b1 = RecipeSigner.CanonicalJson(r1);
        var b2 = RecipeSigner.CanonicalJson(r2);
        Assert.Equal(b1, b2);
        Assert.Equal(r1.ContentHashBlake2b, r2.ContentHashBlake2b);
        Assert.Equal(r1.SignatureHex, r2.SignatureHex);
    }

    [Fact]
    public void Different_MasterSeed_Produces_Different_Plan()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var jobA = MakeJob("job-002", 1L);
        var jobB = MakeJob("job-002", 2L);

        var rA = SlideshowSaga.Run(jobA, Beats(), new SeedService(jobA.MasterSeed), fixedTime, Keys);
        var rB = SlideshowSaga.Run(jobB, Beats(), new SeedService(jobB.MasterSeed), fixedTime, Keys);

        Assert.NotEqual(rA.ContentHashBlake2b, rB.ContentHashBlake2b);
    }

    [Fact]
    public void Signature_Verifies_With_PublicExponent()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job = MakeJob("job-003", 99L);
        var r = SlideshowSaga.Run(job, Beats(), new SeedService(job.MasterSeed), fixedTime, Keys);
        Assert.True(RecipeSigner.Verify(r, Keys.E, Keys.N));
    }

    [Fact]
    public void Tampered_Recipe_Fails_Verification()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job = MakeJob("job-004", 7L);
        var r = SlideshowSaga.Run(job, Beats(), new SeedService(job.MasterSeed), fixedTime, Keys);

        // Mutate one shot's caption text — signature must fail.
        var tamperedShots = r.Plan.Shots.ToList();
        var s0 = tamperedShots[0];
        tamperedShots[0] = s0 with { CaptionText = "TAMPERED" };
        var tampered = r with { Plan = r.Plan with { Shots = tamperedShots } };

        Assert.False(RecipeSigner.Verify(tampered, Keys.E, Keys.N));
    }

    [Fact]
    public void Reasons_Carry_VL_cog_Namespaces()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job = MakeJob("job-005", 5L);
        var r = SlideshowSaga.Run(job, Beats(), new SeedService(job.MasterSeed), fixedTime, Keys);
        Assert.NotEmpty(r.Reasons);
        Assert.All(r.Reasons, t => Assert.StartsWith("VL.cog.", t.Namespace));
    }

    [Fact]
    public void Plan_Honours_Duration_Within_Tolerance()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job = MakeJob("job-006", 11L);
        var r = SlideshowSaga.Run(job, Beats(), new SeedService(job.MasterSeed), fixedTime, Keys);
        double total = 0;
        foreach (var s in r.Plan.Shots) total += s.DurationSeconds;
        Assert.InRange(total, job.DurationSeconds - 0.5, job.DurationSeconds + 0.5);
    }

    [Fact]
    public void Voice_And_Caption_Counts_Match_Shots()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job = MakeJob("job-007", 21L);
        var r = SlideshowSaga.Run(job, Beats(), new SeedService(job.MasterSeed), fixedTime, Keys);
        Assert.Equal(r.Plan.Shots.Count, r.Voice.Count);
        Assert.Equal(r.Plan.Shots.Count, r.Captions.Count);
    }

    [Fact]
    public void Caption_Timeline_Is_Non_Overlapping_And_Contiguous()
    {
        var fixedTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var job = MakeJob("job-008", 31L);
        var r = SlideshowSaga.Run(job, Beats(), new SeedService(job.MasterSeed), fixedTime, Keys);
        for (int i = 1; i < r.Captions.Count; i++)
        {
            Assert.True(r.Captions[i - 1].EndSeconds <= r.Captions[i].StartSeconds + 1e-6,
                $"caption {i - 1} overruns caption {i}");
            Assert.True(Math.Abs(r.Captions[i - 1].EndSeconds - r.Captions[i].StartSeconds) < 1e-3,
                $"gap between caption {i - 1} and {i}");
        }
    }
}
