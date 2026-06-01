using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Slideshow.Compositor;

/// <summary>
/// INNOVATION-LOCK Phase 1.7 — fake ffmpeg runner used by determinism
/// tests and CI. Instead of invoking ffmpeg.exe, it writes the canonical
/// manifest bytes as the "MP4" content. This guarantees the file produced
/// is content-equal whenever the manifest is byte-equal — i.e. it
/// preserves the determinism contract end-to-end without external infra.
/// A real RealFfmpegRunner can be substituted with the same interface.
/// </summary>
public sealed class FakeFfmpegRunner : IFfmpegRunner
{
    private readonly string _workDir;
    public FakeFfmpegRunner(string workDir) => _workDir = workDir;

    public Task<FfmpegRunResult> RunAsync(CompositorManifest manifest, CancellationToken ct = default)
    {
        Directory.CreateDirectory(_workDir);
        var bytes = SlideshowCompositor.CanonicalJson(manifest);
        var outPath = Path.Combine(_workDir, manifest.OutputMp4Path);
        File.WriteAllBytes(outPath, bytes);

        var hash = Blake2bHash.Hash(bytes, 32);
        return Task.FromResult(new FfmpegRunResult(
            Success: true,
            Mp4ContentHashBlake2b: Convert.ToHexString(hash.Digest),
            Reason: $"VL.cog.slideshow.fakeff manifest={manifest.ManifestHashBlake2b[..8]}... out={Path.GetFileName(outPath)}"));
    }
}
