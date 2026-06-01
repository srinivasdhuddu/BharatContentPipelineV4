// Bharat Cinema OS · Tier 4.7 · Lipsync signers + aligner.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lipsync.V1;

public static class MultilingualLipsyncScheduleSigner
{
    public const string Ns = "cinema.lipsync.schedule";

    public static MultilingualLipsyncSchedule Mint(
        long beatIndex,
        string renderedTextSha256,
        IReadOnlyList<LipsyncEvent> events,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ValidateInputs(beatIndex, renderedTextSha256, events);

        var total = events[^1].StartTimeMs + events[^1].DurationMs;
        var cid   = ComputeContentId(beatIndex, renderedTextSha256, events);

        var draft = new MultilingualLipsyncSchedule(
            Schema:                MultilingualLipsyncSchedule.SchemaTag,
            BeatIndex:             beatIndex,
            RenderedTextSha256:    renderedTextSha256,
            Events:                events,
            TotalDurationMs:       total,
            ContentIdBlake2bHex:   cid,
            ScheduleHashBlake2bHex:"",
            SignatureHex:          "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ScheduleHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MultilingualLipsyncSchedule s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != MultilingualLipsyncSchedule.SchemaTag) return false;
        try { ValidateInputs(s.BeatIndex, s.RenderedTextSha256, s.Events); } catch { return false; }
        var expectedTotal = s.Events[^1].StartTimeMs + s.Events[^1].DurationMs;
        if (expectedTotal != s.TotalDurationMs) return false;
        var expectedCid = ComputeContentId(s.BeatIndex, s.RenderedTextSha256, s.Events);
        if (!string.Equals(expectedCid, s.ContentIdBlake2bHex, StringComparison.Ordinal)) return false;

        var draft = s with { ScheduleHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.ScheduleHashBlake2bHex, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static void ValidateInputs(long beat, string sha, IReadOnlyList<LipsyncEvent> events)
    {
        if (beat < 0)
            throw new InvalidOperationException(Reason($"beat-negative|{beat}"));
        if (string.IsNullOrEmpty(sha))
            throw new InvalidOperationException(Reason("text-sha-blank"));
        if (events is null || events.Count < MultilingualLipsyncSchedule.MinEventCount)
            throw new InvalidOperationException(Reason("events-too-few"));
        long prevEnd = -1;
        for (int i = 0; i < events.Count; i++)
        {
            var ev = events[i];
            if (ev.StartTimeMs < 0)
                throw new InvalidOperationException(Reason($"event-start-negative|{i}"));
            if (ev.DurationMs < LipsyncEvent.MinDurationMs || ev.DurationMs > LipsyncEvent.MaxDurationMs)
                throw new InvalidOperationException(Reason($"event-dur-oor|{i}|{ev.DurationMs}"));
            if (!Enum.IsDefined(typeof(VisemeId), ev.Viseme))
                throw new InvalidOperationException(Reason($"viseme-undef|{i}|{ev.Viseme}"));
            if ((int)ev.Viseme != ev.VisemeOrdinal)
                throw new InvalidOperationException(Reason($"viseme-ordinal-mismatch|{i}"));
            if (ev.StartTimeMs < prevEnd)
                throw new InvalidOperationException(Reason($"event-overlap|{i}"));
            prevEnd = ev.StartTimeMs + ev.DurationMs;
        }
    }

    private static string ComputeContentId(long beat, string sha, IReadOnlyList<LipsyncEvent> events)
    {
        var sb = new StringBuilder();
        sb.Append(beat).Append('|').Append(sha).Append('|');
        foreach (var e in events)
            sb.Append(e.StartTimeMs).Append(':').Append(e.DurationMs).Append(':').Append(e.VisemeOrdinal).Append(';');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    private static byte[] CanonicalJson(MultilingualLipsyncSchedule s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",      s.Schema);
            w.WriteNumber("beat",        s.BeatIndex);
            w.WriteString("text_sha",    s.RenderedTextSha256);
            w.WriteString("content_id",  s.ContentIdBlake2bHex);
            w.WriteNumber("total_ms",    s.TotalDurationMs);
            w.WriteStartArray("events");
            foreach (var e in s.Events)
            {
                w.WriteStartObject();
                w.WriteNumber("t", e.StartTimeMs);
                w.WriteNumber("d", e.DurationMs);
                w.WriteNumber("v", e.VisemeOrdinal);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class PhonemeToVisemeMapSigner
{
    public const string Ns = "cinema.lipsync.phoneme.map";

    public static PhonemeToVisemeMap Mint(
        string voiceDnaHashHex,
        IReadOnlyList<string> phonemeTokens,
        IReadOnlyList<VisemeId> visemes,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(voiceDnaHashHex) || voiceDnaHashHex.Length != PhonemeToVisemeMap.HashHexBytes)
            throw new InvalidOperationException(Reason("voice-dna-hex-len"));
        if (phonemeTokens is null || phonemeTokens.Count < PhonemeToVisemeMap.MinPhonemeCount)
            throw new InvalidOperationException(Reason("phonemes-too-few"));
        if (visemes is null || visemes.Count != phonemeTokens.Count)
            throw new InvalidOperationException(Reason("viseme-count-mismatch"));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < phonemeTokens.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(phonemeTokens[i]))
                throw new InvalidOperationException(Reason("phoneme-blank"));
            if (!seen.Add(phonemeTokens[i]))
                throw new InvalidOperationException(Reason($"phoneme-dup|{phonemeTokens[i]}"));
            if (!Enum.IsDefined(typeof(VisemeId), visemes[i]))
                throw new InvalidOperationException(Reason($"viseme-undef|{visemes[i]}"));
        }

        var draft = new PhonemeToVisemeMap(
            Schema:           PhonemeToVisemeMap.SchemaTag,
            VoiceDnaHashHex:  voiceDnaHashHex,
            PhonemeTokens:    phonemeTokens,
            VisemeForPhoneme: visemes,
            MapHashBlake2bHex:"",
            SignatureHex:     "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            MapHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PhonemeToVisemeMap m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (m.Schema != PhonemeToVisemeMap.SchemaTag) return false;
        if (m.PhonemeTokens is null || m.VisemeForPhoneme is null) return false;
        if (m.PhonemeTokens.Count != m.VisemeForPhoneme.Count) return false;

        var draft = m with { MapHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.MapHashBlake2bHex, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(PhonemeToVisemeMap m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  m.Schema);
            w.WriteString("voice",   m.VoiceDnaHashHex);
            w.WriteStartArray("pairs");
            for (int i = 0; i < m.PhonemeTokens.Count; i++)
            {
                w.WriteStartObject();
                w.WriteString("p", m.PhonemeTokens[i]);
                w.WriteNumber("v", (int)m.VisemeForPhoneme[i]);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class LipsyncAligner
{
    public const string Ns = "cinema.lipsync.aligner";

    /// <summary>
    /// Verifies the observed viseme event stream (from rendered shape
    /// keys or audio-derived phonemes) matches the signed schedule
    /// event-for-event with per-event start-time tolerance toleranceMs.
    /// Same viseme and duration required exactly; only start time may
    /// drift within tolerance.
    /// </summary>
    public static bool AlignsWithin(
        MultilingualLipsyncSchedule schedule,
        IReadOnlyList<LipsyncEvent> observed,
        long toleranceMs)
    {
        if (schedule is null || observed is null) return false;
        if (toleranceMs < 0) return false;
        if (schedule.Events.Count != observed.Count) return false;
        for (int i = 0; i < observed.Count; i++)
        {
            var e = schedule.Events[i];
            var o = observed[i];
            if (e.Viseme != o.Viseme) return false;
            if (e.DurationMs != o.DurationMs) return false;
            if (Math.Abs(o.StartTimeMs - e.StartTimeMs) > toleranceMs) return false;
        }
        return true;
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
