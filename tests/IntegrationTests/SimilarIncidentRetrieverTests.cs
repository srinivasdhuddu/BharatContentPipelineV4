using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SimilarIncidentRetrieverTests
{
    [Fact]
    public void Retrieve_NullQuery_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SimilarIncidentRetriever.Retrieve(null!, Array.Empty<TaggedIncident>()));
    }

    [Fact]
    public void Retrieve_NullCorpus_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SimilarIncidentRetriever.Retrieve(Array.Empty<string>(), null!));
    }

    [Fact]
    public void Policy_InvalidTopK_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetrievalPolicy(TopK: 0));
    }

    [Fact]
    public void Policy_InvalidMinSimilarity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetrievalPolicy(MinSimilarity: 1.5));
    }

    [Fact]
    public void Retrieve_EmptyCorpus_NoMatches()
    {
        var report = SimilarIncidentRetriever.Retrieve(new[] { "a" }, Array.Empty<TaggedIncident>());
        Assert.Empty(report.Matches);
        Assert.Contains("VL.cog.similarity", report.Reason);
    }

    [Fact]
    public void Retrieve_JaccardCorrect()
    {
        var corpus = new[]
        {
            new TaggedIncident("I1", new[] { "a", "b" }),
        };
        var report = SimilarIncidentRetriever.Retrieve(new[] { "a", "c" }, corpus);
        // |∩|=1, |∪|=3 -> 1/3
        Assert.InRange(report.Matches[0].Similarity, 0.333, 0.334);
        Assert.Equal(1, report.Matches[0].Intersection);
        Assert.Equal(3, report.Matches[0].Union);
    }

    [Fact]
    public void Retrieve_TopK_LimitsResults()
    {
        var corpus = new[]
        {
            new TaggedIncident("I1", new[] { "a" }),
            new TaggedIncident("I2", new[] { "a" }),
            new TaggedIncident("I3", new[] { "a" }),
        };
        var report = SimilarIncidentRetriever.Retrieve(new[] { "a" }, corpus, new RetrievalPolicy(TopK: 2));
        Assert.Equal(2, report.Matches.Count);
    }

    [Fact]
    public void Retrieve_MinSimilarity_FiltersOut()
    {
        var corpus = new[]
        {
            new TaggedIncident("I1", new[] { "x" }),
        };
        var report = SimilarIncidentRetriever.Retrieve(new[] { "a" }, corpus, new RetrievalPolicy(MinSimilarity: 0.5));
        Assert.Empty(report.Matches);
    }

    [Fact]
    public void Retrieve_OrdersBySimilarityDesc()
    {
        var corpus = new[]
        {
            new TaggedIncident("Low", new[] { "a", "x", "y", "z" }),
            new TaggedIncident("High", new[] { "a" }),
        };
        var report = SimilarIncidentRetriever.Retrieve(new[] { "a" }, corpus);
        Assert.Equal("High", report.Matches[0].IncidentId);
    }

    [Fact]
    public void Retrieve_EmptyUnion_ZeroSimilarity()
    {
        var corpus = new[] { new TaggedIncident("I1", Array.Empty<string>()) };
        var report = SimilarIncidentRetriever.Retrieve(Array.Empty<string>(), corpus);
        Assert.Equal(0.0, report.Matches[0].Similarity);
    }
}
