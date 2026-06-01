// Bharat Cinema OS · Stage-1 Development · E1.A6 (D6) — Tier-A
// Lab-Surface manifest sidecar. One JSON file per gated end-to-end
// render: records every DoD-required field so the test can assert
// the four Tier-A DoD axes from one place.
//
// Charter rules honoured:
//   #5 reason-trace: Ns echoed in every Reason.
//   #6 sealed record primary-ctor only.
//   #7 writer is pure static, no instance state.
//   #12 honest scope: this is a *Lab-Surface* sidecar — schema
//                     `tierA.lab.story.v1`. The production
//                     manifest format used by FirstMovieParallax-
//                     Dispatcher is unaffected.

using System.Text.Json;

namespace SharedLibrary.Intelligence.Lab.TierA.Stories;

/// <summary>
/// Per-story Lab-Surface manifest sidecar.
/// Schema = <see cref="SchemaTag"/>.
/// </summary>
public sealed record TierALabManifestSidecar(
    string Schema,
    string TierId,
    string StoryTitle,
    string Engine,
    string ProducerVersion,
    string ScriptSource,
    string FrameContentHashHex,
    string VoiceContentHashHex,
    string BgmContentHashHex,
    string AssetResolutionHashHex,
    string SliceManifestHex,
    bool CacheHit,
    string CacheKey,
    long WallTimeMs,
    string Mp4Path,
    string Mp4Sha256Hex,
    long Mp4SizeBytes,
    string Reason);

/// <summary>
/// Pure-static writer / reader for <see cref="TierALabManifestSidecar"/>.
/// </summary>
public static class TierALabManifestSidecarIo
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.story.manifest";

    /// <summary>Schema tag baked into every sidecar.</summary>
    public const string SchemaTag = "tierA.lab.story.v1";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
    };

    /// <summary>
    /// Write the sidecar to disk as canonical UTF-8 JSON.
    /// </summary>
    public static void Write(string path, TierALabManifestSidecar sidecar)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(sidecar);
        var json = JsonSerializer.Serialize(sidecar, Options);
        System.IO.File.WriteAllText(path, json, System.Text.Encoding.UTF8);
    }

    /// <summary>
    /// Read the sidecar back from disk.
    /// </summary>
    public static TierALabManifestSidecar Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var json = System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8);
        var sidecar = JsonSerializer.Deserialize<TierALabManifestSidecar>(
            json, Options);
        if (sidecar is null)
        {
            throw new InvalidOperationException(
                $"{Ns}.deserialize-null.path={path}");
        }
        return sidecar;
    }
}
