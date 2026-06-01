// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) — IFrameSource
// contract. Implementations produce deterministic frame files on
// disk and return their paths + a content hash binding.

namespace SharedLibrary.Intelligence.Lab.TierA.Frames;

/// <summary>
/// Lab-Surface frame-source contract. The producer is responsible
/// for writing real image bytes to disk; the returned
/// <see cref="FrameSourceResult"/> binds the (paths, content hash)
/// pair that downstream planners and producers hash over.
/// </summary>
public interface IFrameSource
{
    /// <summary>
    /// Produce one or more frame files for the given seed at the
    /// requested resolution. Same <paramref name="seed"/> +
    /// <paramref name="widthPx"/> + <paramref name="heightPx"/> MUST
    /// yield byte-equal frame pixels (charter rule #4).
    /// </summary>
    FrameSourceResult Produce(string seed, int widthPx, int heightPx);
}
