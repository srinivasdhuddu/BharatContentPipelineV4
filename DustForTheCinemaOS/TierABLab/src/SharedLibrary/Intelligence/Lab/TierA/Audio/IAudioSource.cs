// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) — IAudioSource
// contract. Implementations produce deterministic WAV files on disk
// and return their path + a content hash binding.

namespace SharedLibrary.Intelligence.Lab.TierA.Audio;

/// <summary>
/// Lab-Surface audio-source contract. The implementor writes real
/// PCM bytes to disk and returns an <see cref="AudioSourceResult"/>
/// binding the (path, content hash) pair the downstream mux planner
/// and producer hash over.
/// </summary>
public interface IAudioSource
{
    /// <summary>
    /// Produce one audio file at the requested duration. Same
    /// <paramref name="seed"/> + <paramref name="durationMs"/> MUST
    /// yield byte-equal PCM (charter rule #4). Roles (voice vs bgm)
    /// are typically distinguished by the implementation's own
    /// construction-time tag, not by an argument here.
    /// </summary>
    AudioSourceResult Produce(string seed, int durationMs);
}
