// Bharat Cinema OS · E29 — addictive creator surface signers.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.UxCreator.V1;

public static class CreatorTimelineMomentSigner
{
    public const string Ns = "cinema.ux.creator.moment";

    public static CreatorTimelineMoment Assemble(
        int momentIndex, long momentAtMicros,
        string dslBarTextHash, string tasteProposalThumbsHash,
        string pressureTensorHash, string sceneGraphHash,
        bool pullToRegenerateInvoked)
    {
        if (momentIndex < 0) throw new InvalidOperationException(Reason("moment-index-negative"));
        if (momentAtMicros <= 0) throw new InvalidOperationException(Reason("moment-at-non-positive"));
        if (string.IsNullOrEmpty(dslBarTextHash)) throw new InvalidOperationException(Reason("dsl-bar-text-hash-empty"));
        if (string.IsNullOrEmpty(tasteProposalThumbsHash)) throw new InvalidOperationException(Reason("taste-proposal-thumbs-hash-empty"));
        if (string.IsNullOrEmpty(pressureTensorHash)) throw new InvalidOperationException(Reason("pressure-tensor-hash-empty"));
        if (string.IsNullOrEmpty(sceneGraphHash)) throw new InvalidOperationException(Reason("scene-graph-hash-empty"));

        return new CreatorTimelineMoment(
            CreatorTimelineMoment.SchemaTag,
            momentIndex, momentAtMicros,
            dslBarTextHash, tasteProposalThumbsHash,
            pressureTensorHash, sceneGraphHash,
            pullToRegenerateInvoked, "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(CreatorTimelineMoment r)
    {
        var stripped = r with { MomentHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static CreatorTimelineMoment Sign(CreatorTimelineMoment r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            MomentHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CreatorTimelineMoment r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.MomentHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.MomentHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class CreatorSurfaceTimelineSigner
{
    public const string Ns = "cinema.ux.creator.timeline";

    public static CreatorSurfaceTimeline Assemble(string sessionId, string creatorId, ImmutableArray<CreatorTimelineMoment> moments)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) throw new InvalidOperationException(Reason("session-id-empty"));
        if (string.IsNullOrWhiteSpace(creatorId)) throw new InvalidOperationException(Reason("creator-id-empty"));
        if (moments.IsDefault) throw new InvalidOperationException(Reason("moments-default"));
        if (moments.IsEmpty) throw new InvalidOperationException(Reason("moments-empty"));

        for (int i = 0; i < moments.Length; i++)
        {
            var m = moments[i];
            if (string.IsNullOrEmpty(m.MomentHashBlake2b) || string.IsNullOrEmpty(m.SignatureHex))
                throw new InvalidOperationException(Reason("moment-unsigned"));
            if (m.MomentIndex != i)
                throw new InvalidOperationException(Reason("moment-index-non-sequential"));
        }

        var sb = new StringBuilder();
        sb.Append("cinema.ux.creator.timeline.merkle:").Append(moments.Length).Append('|');
        for (int i = 0; i < moments.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(moments[i].MomentHashBlake2b);
        }
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new CreatorSurfaceTimeline(
            CreatorSurfaceTimeline.SchemaTag,
            sessionId, creatorId, moments,
            Convert.ToHexString(merkle.Digest), "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(CreatorSurfaceTimeline r)
    {
        var stripped = r with { TimelineHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static CreatorSurfaceTimeline Sign(CreatorSurfaceTimeline r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            TimelineHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CreatorSurfaceTimeline r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.TimelineHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.TimelineHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
