// Bharat Cinema OS · Stage-1 Development · E1.A6 (D6) tests for
// the frozen Tier-A Lab story catalog.

using SharedLibrary.Intelligence.Lab.TierA.Stories;

namespace IntegrationTests.CinemaOSDev.TierA.Stories;

[Trait("Phase", "Dev-D6")]
public sealed class TierALabStoryCatalogTests
{
    [Fact]
    public void Catalog_Has_Exactly_Three_Stories()
    {
        Assert.Equal(3, TierALabStoryCatalog.All.Length);
    }

    [Fact]
    public void Catalog_Story_Ids_Are_Distinct_And_Stable()
    {
        var ids = TierALabStoryCatalog.All.Select(s => s.Id).ToArray();
        Assert.Equal(new[] { "T1_news", "T2_devotional", "T3_motivational" }, ids);
    }

    [Fact]
    public void Catalog_Stories_All_Have_Sane_Dimensions_And_Fps()
    {
        foreach (var story in TierALabStoryCatalog.All)
        {
            Assert.InRange(story.DurationSeconds, 1, 60);
            Assert.InRange(story.WidthPx, 64, 1920);
            Assert.InRange(story.HeightPx, 64, 1080);
            Assert.InRange(story.Fps, 1, 60);
            Assert.True((story.WidthPx & 1) == 0, $"odd width on {story.Id}");
            Assert.True((story.HeightPx & 1) == 0, $"odd height on {story.Id}");
        }
    }

    [Fact]
    public void Catalog_T1News_Defaults_Match_D4_Frame_Producer_Defaults()
    {
        var t1 = TierALabStoryCatalog.T1News;
        Assert.Equal("T1_news", t1.Id);
        Assert.Equal("Resolve", t1.DominantFieldAxisHint);
        Assert.Equal(2, t1.DurationSeconds);
        Assert.Equal(480, t1.WidthPx);
        Assert.Equal(270, t1.HeightPx);
        Assert.Equal(24, t1.Fps);
    }

    [Fact]
    public void Catalog_Reasons_Echo_Story_Namespace()
    {
        foreach (var story in TierALabStoryCatalog.All)
        {
            Assert.StartsWith(TierALabStoryCatalog.Ns, story.Reason, StringComparison.Ordinal);
        }
    }
}
