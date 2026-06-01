using SharedLibrary.Services;
using SharedLibrary.Contracts;
using Xunit;
using System.Collections.Generic;

namespace IntegrationTests;

public class SeedServiceTests
{
    [Fact]
    public void Same_MasterSeed_Same_Stage_Yields_Same_StageSeed()
    {
        var a = new SeedService(123456789L);
        var b = new SeedService(123456789L);
        Assert.Equal(a.DeriveStage("script"), b.DeriveStage("script"));
        Assert.Equal(a.DeriveStage("voice"), b.DeriveStage("voice"));
    }

    [Fact]
    public void Different_Stages_Yield_Different_Seeds()
    {
        var s = new SeedService(42);
        Assert.NotEqual(s.DeriveStage("script"), s.DeriveStage("voice"));
        Assert.NotEqual(s.DeriveStage("scene"), s.DeriveStage("compose"));
    }

    [Fact]
    public void Different_MasterSeeds_Yield_Different_StageSeeds()
    {
        Assert.NotEqual(new SeedService(1).DeriveStage("script"), new SeedService(2).DeriveStage("script"));
    }

    [Fact]
    public void DerivePrimitive_Stable_Across_Constructions()
    {
        var a = new SeedService(99).DerivePrimitive("scene", "VL.cog.kdtree");
        var b = new SeedService(99).DerivePrimitive("scene", "VL.cog.kdtree");
        Assert.Equal(a, b);
    }

    [Fact]
    public void FromJobId_Stable_Across_Calls()
    {
        Assert.Equal(SeedService.FromJobId("job-abc-123"), SeedService.FromJobId("job-abc-123"));
        Assert.NotEqual(SeedService.FromJobId("job-abc-123"), SeedService.FromJobId("job-abc-124"));
    }

    [Fact]
    public void NewRandom_Sequence_Reproducible()
    {
        var s = new SeedService(7);
        var r1 = s.NewRandom(s.DeriveStage("scene"));
        var r2 = s.NewRandom(s.DeriveStage("scene"));
        for (int i = 0; i < 10; i++) Assert.Equal(r1.Next(), r2.Next());
    }

    [Fact]
    public void JobContract_Roundtrips_With_Modes()
    {
        var c = new JobContract(
            JobId: "j1",
            MasterSeed: 5,
            Mode: JobMode.Slideshow,
            Topic: "EPF",
            PrimaryLanguage: "hi",
            AdditionalLanguages: new List<string> { "ta", "te" },
            DurationSeconds: 60,
            KernelVersion: "5.9jn",
            CreatedUtc: System.DateTime.UtcNow);
        Assert.Equal("j1", c.JobId);
        Assert.Equal(JobMode.Slideshow, c.Mode);
        Assert.Equal(2, c.AdditionalLanguages.Count);
    }
}
