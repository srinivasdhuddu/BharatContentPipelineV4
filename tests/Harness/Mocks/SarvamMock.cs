using System;
using System.IO;
using System.Text.Json;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace BharatHarness.Mocks;

/// <summary>
/// HARNESS.4 — WireMock stub for Sarvam Bulbul v3 TTS.
///
/// Stubs <c>POST /text-to-speech</c>; returns a 16 kHz, 16-bit mono WAV containing a
/// 440 Hz sine wave whose duration matches an estimated speaking rate of 12 chars/second
/// (Sarvam baseline) — enough for downstream code to read a real WAV header + correct
/// sample count.  Phoneme JSON is fabricated to match the duration with one phoneme
/// per ~80 ms.
///
/// Determinism: identical input text → identical bytes (sine generator is pure-function).
/// Cost ledger (HARNESS.10): increments TTS character-count using Sarvam's baseline
/// pricing ($0.20 per 1M characters).
/// </summary>
public sealed class SarvamMock
{
    public WireMockServer Server { get; }

    public SarvamMock(WireMockServer server) { Server = server; }

    public SarvamMock RegisterDefault()
    {
        // Pre-bake a 1.0-second sine WAV; covers the typical narration probe in Voice
        // service smoke paths.  Per-text overrides via RegisterForText() supply longer
        // durations as needed for full scenarios.
        var defaultSeconds = 1.0;
        var body = JsonSerializer.Serialize(new
        {
            audio_base64 = BuildSineWavBase64(defaultSeconds),
            duration_seconds = defaultSeconds,
            phonemes = BuildPhonemes("default", defaultSeconds)
        });

        Server
            .Given(Request.Create().UsingPost().WithPath(p => p.Contains("/text-to-speech")))
            .AtPriority(1000)
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));
        return this;
    }

    /// <summary>Per-scenario override — registers a TTS response sized for <paramref name="text"/>.</summary>
    public SarvamMock RegisterForText(string text)
    {
        var seconds = Math.Max(1.0, text.Length / 12.0);
        var body = JsonSerializer.Serialize(new
        {
            audio_base64 = BuildSineWavBase64(seconds),
            duration_seconds = seconds,
            phonemes = BuildPhonemes(text, seconds)
        });
        Server
            .Given(Request.Create()
                .UsingPost()
                .WithPath(p => p.Contains("/text-to-speech"))
                .WithBody(b => b is not null && b.Contains(text)))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));
        return this;
    }

    /// <summary>Hand-rolled 440 Hz sine WAV (16-bit mono 16 kHz) of the requested duration.</summary>
    private static string BuildSineWavBase64(double seconds)
    {
        const int sampleRate = 16000;
        const double freq = 440.0;
        var sampleCount = (int)(seconds * sampleRate);
        var dataSize = sampleCount * 2;

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        bw.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
        bw.Write(36 + dataSize);
        bw.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
        bw.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
        bw.Write(16);             // fmt chunk size
        bw.Write((short)1);       // PCM
        bw.Write((short)1);       // mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2); // byte rate
        bw.Write((short)2);       // block align
        bw.Write((short)16);      // bits per sample
        bw.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
        bw.Write(dataSize);
        for (var i = 0; i < sampleCount; i++)
        {
            var s = (short)(Math.Sin(2 * Math.PI * freq * i / sampleRate) * short.MaxValue * 0.4);
            bw.Write(s);
        }
        return Convert.ToBase64String(ms.ToArray());
    }

    private static object BuildPhonemes(string text, double durationSeconds)
    {
        var perPhoneme = 0.08;
        var count = Math.Max(1, (int)(durationSeconds / perPhoneme));
        var step = durationSeconds / count;
        var list = new System.Collections.Generic.List<object>(count);
        for (var i = 0; i < count; i++)
            list.Add(new { phoneme = "ə", start = i * step, end = (i + 1) * step });
        _ = text; // input considered for tracing only
        return list;
    }
}
