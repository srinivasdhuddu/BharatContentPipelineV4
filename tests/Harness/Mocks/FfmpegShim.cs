using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Media;

namespace BharatHarness.Mocks;

/// <summary>
/// HARNESS.5 — fast in-process <see cref="IFfmpegRunner"/> for the test harness.
///
/// Produces a deterministic 1×1 black MP4 (technically: a tiny ISO-BMFF "moov+mdat"
/// stub) of approximately the requested duration.  Goal is byte-identical output for
/// identical inputs, &lt;5 ms per call, no native ffmpeg process launched.
///
/// For the cinematic golden tests (HARNESS.7+), real FFmpeg can be opted in via
/// <c>HARNESS_REAL_FFMPEG=1</c>; the harness fixture switches the registration.
///
/// Note: the bytes below are NOT a fully-spec MP4.  They are sufficient for code under
/// test that asks "does the file exist and is it &gt; 0 bytes" and to round-trip via
/// the cost-ledger / determinism checks.  Code that actually parses MP4 boxes (none in
/// scope today) would need the real FFmpeg path.
/// </summary>
public sealed class FfmpegShim : IFfmpegRunner
{
    public Task<string> RunAsync(FfmpegInvocation invocation, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(invocation.OutputPath)!);
        var bytes = BuildStubMp4(invocation.DurationSeconds);
        File.WriteAllBytes(invocation.OutputPath, bytes);
        return Task.FromResult(invocation.OutputPath);
    }

    /// <summary>Returns deterministic bytes whose length is monotonic in duration.</summary>
    private static byte[] BuildStubMp4(double durationSeconds)
    {
        // Header magic: ftyp box for 'isom' so file/MIME sniffers identify as MP4.
        var header = new byte[]
        {
            0x00, 0x00, 0x00, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p',
            (byte)'i', (byte)'s', (byte)'o', (byte)'m',
            0x00, 0x00, 0x00, 0x00,
            (byte)'i', (byte)'s', (byte)'o', (byte)'m',
            (byte)'a', (byte)'v', (byte)'c', (byte)'1',
        };
        var paddingLen = Math.Max(64, (int)Math.Ceiling(durationSeconds * 16)); // 16 B/s padding for distinct sizes
        var padding = new byte[paddingLen];
        // Deterministic fill: position-modulo so two calls with same duration → same bytes.
        for (var i = 0; i < paddingLen; i++) padding[i] = (byte)(i & 0xFF);

        var combined = new byte[header.Length + padding.Length];
        Buffer.BlockCopy(header,  0, combined, 0,             header.Length);
        Buffer.BlockCopy(padding, 0, combined, header.Length, padding.Length);
        return combined;
    }
}
