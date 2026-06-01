using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Provenance;

/// <summary>
/// INNOVATION-LOCK Phase 6.1 — YouTube publish surface (deterministic
/// fake). Production swaps in the real YouTube Data v3 client behind
/// the same IPublishSink interface. The fake produces a stable
/// publishHash + canonical metadata bundle so the saga and the audit
/// trail can be tested end-to-end without hitting Google.
///
/// Phase 6.1 also covers thumbnail-set scoring: deterministic Laplacian-
/// variance + saliency score over the candidate list, picking the
/// highest-scoring thumbnail to attach to the published video.
/// </summary>
public interface IPublishSink
{
    PublishReceipt Publish(PublishRequest req);
}

public sealed record PublishRequest(
    string JobId,
    string VideoContentHash,
    string Title,
    string Description,
    IReadOnlyList<string> Tags,
    string Language,
    IReadOnlyList<ThumbnailCandidate> Thumbnails,
    ProvenanceClaim Provenance);

public sealed record ThumbnailCandidate(
    string Id,
    int Width,
    int Height,
    double LaplacianVariance,   // sharpness proxy
    double SaliencyMean);        // attention proxy

public sealed record ThumbnailScore(
    string Id,
    double Score,
    string Reason);

public sealed record PublishReceipt(
    string JobId,
    string ChannelId,
    string ExternalVideoId,
    string PublishHash,
    string ChosenThumbnailId,
    IReadOnlyList<ThumbnailScore> ThumbnailScores,
    DateTime PublishedAtUtc,
    string Reason);

public sealed class FakeYouTubePublishSink : IPublishSink
{
    private const string Ns = "VL.cog.publish.youtube";
    private readonly string _channelId;
    public FakeYouTubePublishSink(string channelId = "UC-test-sandbox")
    {
        _channelId = channelId ?? throw new ArgumentNullException(nameof(channelId));
    }

    public PublishReceipt Publish(PublishRequest req)
    {
        if (req is null) throw new ArgumentNullException(nameof(req));
        if (string.IsNullOrWhiteSpace(req.JobId)) throw new ArgumentException("jobId required.", nameof(req));
        if (string.IsNullOrWhiteSpace(req.VideoContentHash)) throw new ArgumentException("videoContentHash required.", nameof(req));
        if (req.Thumbnails is null || req.Thumbnails.Count == 0) throw new ArgumentException("at least one thumbnail required.", nameof(req));
        if (req.Provenance is null) throw new ArgumentException("provenance required.", nameof(req));
        if (string.IsNullOrEmpty(req.Provenance.SignatureHex)) throw new ArgumentException("provenance must be signed before publish.", nameof(req));

        var scores = ScoreThumbnails(req.Thumbnails);
        var chosen = scores.OrderByDescending(s => s.Score).First();

        // Deterministic "external video id" from the canonical bundle.
        string canonical = $"VL.publish|{req.JobId}|{req.VideoContentHash}|{req.Title}|{req.Language}|prov={req.Provenance.ContentHashBlake2b}|thumb={chosen.Id}";
        using var sha = SHA256.Create();
        string publishHash = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(canonical)));
        string externalId = "yt-" + publishHash[..11].ToLowerInvariant();

        // Deterministic fixed timestamp keyed off the hash so two runs
        // produce the same receipt.
        long ticks = 0;
        for (int i = 0; i < 8; i++) ticks = (ticks << 8) | Convert.FromHexString(publishHash)[i];
        var ts = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc)
                 .AddSeconds(Math.Abs(ticks) % 86400);

        return new PublishReceipt(
            JobId: req.JobId,
            ChannelId: _channelId,
            ExternalVideoId: externalId,
            PublishHash: publishHash,
            ChosenThumbnailId: chosen.Id,
            ThumbnailScores: scores,
            PublishedAtUtc: ts,
            Reason: $"{Ns} job={req.JobId} ext={externalId} thumb={chosen.Id} score={chosen.Score:F4}");
    }

    /// <summary>
    /// Thumbnail scoring: 0.6 · normalisedLaplacianVar + 0.4 · saliency.
    /// Pure: only depends on the candidate list.
    /// </summary>
    public static IReadOnlyList<ThumbnailScore> ScoreThumbnails(IReadOnlyList<ThumbnailCandidate> cands)
    {
        if (cands is null) throw new ArgumentNullException(nameof(cands));
        if (cands.Count == 0) return Array.Empty<ThumbnailScore>();
        double maxLap = Math.Max(1e-9, cands.Max(c => c.LaplacianVariance));
        var scores = new List<ThumbnailScore>(cands.Count);
        foreach (var c in cands)
        {
            double lapNorm = c.LaplacianVariance / maxLap;
            double s = 0.6 * lapNorm + 0.4 * Math.Clamp(c.SaliencyMean, 0, 1);
            scores.Add(new ThumbnailScore(c.Id, s, $"VL.cog.publish.thumb id={c.Id} score={s:F4}"));
        }
        return scores;
    }
}
