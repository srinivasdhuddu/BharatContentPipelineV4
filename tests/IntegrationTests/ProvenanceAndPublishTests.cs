using System;
using System.Collections.Generic;
using System.Numerics;
using SharedLibrary.Provenance;
using Xunit;

namespace IntegrationTests;

public class ProvenanceManifestTests
{
    // Test RSA triple per Innovation-Lock spec: D=2753, E=17, N=3233.
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ProvenanceClaim Claim(string job = "j1") => new(
        JobId: job,
        Producer: "bharat-content-pipeline",
        ManifestVersion: "VL.prov.v1",
        CreatedAtUtc: "2026-05-04T12:00:00Z",
        RecipeHashBlake2b: "deadbeef".PadRight(64, '0'),
        VideoContentHash: "feedface".PadRight(64, '1'),
        PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1, ["sign"] = 1 });

    [Fact]
    public void CanonicalJson_Is_Byte_Equal_For_Same_Inputs()
    {
        var a = ProvenanceManifest.CanonicalJson(Claim());
        var b = ProvenanceManifest.CanonicalJson(Claim());
        Assert.Equal(a, b);
    }

    [Fact]
    public void Sign_Then_Verify_Round_Trips_Hash_And_Signature()
    {
        var signed = ProvenanceManifest.SignClaim(Claim(), D, N);
        Assert.False(string.IsNullOrEmpty(signed.ContentHashBlake2b));
        Assert.False(string.IsNullOrEmpty(signed.SignatureHex));
        var v = ProvenanceManifest.Verify(signed, E, N);
        Assert.True(v.HashMatches);
        Assert.True(v.SignatureValid);
    }

    [Fact]
    public void Tampering_With_VideoHash_Breaks_Verification()
    {
        var signed = ProvenanceManifest.SignClaim(Claim(), D, N);
        var tampered = signed with { VideoContentHash = "00000000".PadRight(64, '2') };
        var v = ProvenanceManifest.Verify(tampered, E, N);
        Assert.False(v.HashMatches);
    }

    [Fact]
    public void Missing_Hash_Or_Signature_Verifies_False()
    {
        var c = Claim();
        var v1 = ProvenanceManifest.Verify(c, E, N);
        Assert.False(v1.HashMatches);
        Assert.False(v1.SignatureValid);
    }
}

public class YouTubePublishSinkTests
{
    private static List<ThumbnailCandidate> Thumbs() => new()
    {
        new("a", 1280, 720, LaplacianVariance: 100, SaliencyMean: 0.4),
        new("b", 1280, 720, LaplacianVariance: 200, SaliencyMean: 0.7),
        new("c", 1280, 720, LaplacianVariance: 50,  SaliencyMean: 0.9),
    };

    [Fact]
    public void Score_Picks_Highest_Combined_Score()
    {
        var scores = FakeYouTubePublishSink.ScoreThumbnails(Thumbs());
        // 'b' should win: lapNorm=1.0, sal=0.7 -> 0.6+0.28 = 0.88.
        Assert.Equal("b", scores[1].Id);
        Assert.True(scores[1].Score > scores[0].Score);
        Assert.True(scores[1].Score > scores[2].Score);
    }

    [Fact]
    public void Publish_Same_Inputs_Same_PublishHash_And_External_Id()
    {
        var sink = new FakeYouTubePublishSink();
        var prov = ProvenanceManifest.SignClaim(new ProvenanceClaim(
            "j", "p", "VL.prov.v1", "2026-05-04T12:00:00Z",
            "abcd".PadRight(64, '0'), "1234".PadRight(64, '0'),
            new Dictionary<string, int> { ["x"] = 1 }), 2753, 3233);
        var req = new PublishRequest("j", "1234".PadRight(64, '0'),
            "Title", "Description", new[] { "tag1" }, "en", Thumbs(), prov);
        var r1 = sink.Publish(req);
        var r2 = sink.Publish(req);
        Assert.Equal(r1.PublishHash, r2.PublishHash);
        Assert.Equal(r1.ExternalVideoId, r2.ExternalVideoId);
        Assert.Equal(r1.PublishedAtUtc, r2.PublishedAtUtc);
        Assert.Equal("b", r1.ChosenThumbnailId);
    }

    [Fact]
    public void Publish_Without_Signed_Provenance_Throws()
    {
        var sink = new FakeYouTubePublishSink();
        var unsigned = new ProvenanceClaim("j", "p", "VL.prov.v1", "2026-05-04T12:00:00Z",
            "a".PadRight(64, '0'), "b".PadRight(64, '0'),
            new Dictionary<string, int>());
        var req = new PublishRequest("j", "1234".PadRight(64, '0'),
            "T", "D", new[] { "t" }, "en", Thumbs(), unsigned);
        Assert.Throws<ArgumentException>(() => sink.Publish(req));
    }
}

public class PublishSagaTests
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;

    private static PublishSagaRequest Req() => new(
        JobId: "ext-job-1",
        Producer: "ext-creator",
        CreatedAtUtc: new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc),
        RecipeHash: "1111".PadRight(64, '1'),
        VideoContentHash: "2222".PadRight(64, '2'),
        PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1, ["sign"] = 1 },
        Title: "Demo",
        Description: "external user shipping",
        Tags: new[] { "demo", "innovation-lock" },
        Language: "en",
        Thumbnails: new[]
        {
            new ThumbnailCandidate("a", 1280, 720, 100, 0.4),
            new ThumbnailCandidate("b", 1280, 720, 200, 0.7),
        });

    [Fact]
    public void Saga_Produces_Verified_AuditTrail()
    {
        var saga = new PublishSaga(new FakeYouTubePublishSink());
        var trail = saga.PublishSigned(Req(), D, E, N);
        Assert.True(trail.Verification.HashMatches);
        Assert.True(trail.Verification.SignatureValid);
        Assert.False(string.IsNullOrEmpty(trail.Receipt.ExternalVideoId));
        Assert.Equal("b", trail.Receipt.ChosenThumbnailId);
    }

    [Fact]
    public void Saga_Same_Inputs_Same_AuditTrail_Hashes()
    {
        var saga = new PublishSaga(new FakeYouTubePublishSink());
        var t1 = saga.PublishSigned(Req(), D, E, N);
        var t2 = saga.PublishSigned(Req(), D, E, N);
        Assert.Equal(t1.Provenance.ContentHashBlake2b, t2.Provenance.ContentHashBlake2b);
        Assert.Equal(t1.Provenance.SignatureHex, t2.Provenance.SignatureHex);
        Assert.Equal(t1.Receipt.PublishHash, t2.Receipt.PublishHash);
    }
}

public class ExternalUserFlowTests
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static readonly PublishSaga Saga = new(new FakeYouTubePublishSink());

    private static PublishSagaRequest Good() => new(
        "ext-user-1", "external-creator",
        new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc),
        "rrrr".PadRight(64, 'r'),
        "vvvv".PadRight(64, 'v'),
        new Dictionary<string, int> { ["seed"] = 1 },
        "Hello", "first publish",
        new[] { "first" }, "en",
        new[] { new ThumbnailCandidate("only", 1280, 720, 200, 0.7) });

    [Fact]
    public void Flow_Run_Six_Steps_All_Ok_When_Inputs_Valid()
    {
        var rep = ExternalUserFlow.Run("u1", Saga, Good(), D, E, N);
        Assert.True(rep.Success);
        Assert.Equal(6, rep.Results.Count);
        Assert.All(rep.Results, r => Assert.True(r.Ok, $"step {r.Step} failed: {r.Reason}"));
        Assert.NotNull(rep.Audit);
    }

    [Fact]
    public void Flow_Aborts_Cleanly_When_Kit_Missing()
    {
        var bad = Good() with { RecipeHash = "" };
        var rep = ExternalUserFlow.Run("u2", Saga, bad, D, E, N);
        Assert.False(rep.Success);
        Assert.Equal("kit-check", rep.Results[^1].Step);
        Assert.False(rep.Results[^1].Ok);
        Assert.Null(rep.Audit);
    }

    [Fact]
    public void Flow_Step_Names_Are_Canonical_Order()
    {
        var rep = ExternalUserFlow.Run("u3", Saga, Good(), D, E, N);
        var names = new List<string>();
        foreach (var r in rep.Results) names.Add(r.Step);
        Assert.Equal(ExternalUserFlow.Steps, names);
    }
}
