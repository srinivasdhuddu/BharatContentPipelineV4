// Bharat Cinema OS · Stage-1 Development · E1.A5 (D5) — on-disk
// file cache for RenderSlice values. One JSON file per key.
//
// Charter rules honoured:
//   #4 determinism : round-trip yields byte-equal RenderSlice
//                    (compared field-by-field; ManifestJsonHex,
//                    Reason, Engine, ScriptSource, blends, HDRI,
//                    CyclesShotIndices).
//   #5 reason-trace: Ns prefix used in IO errors.
//   #7             : sealed class; only mutable state is the
//                    cache directory path captured at ctor.
//   #12 honest     : in-process file cache only. No Redis. No
//                    distributed coherence.
//
// File layout: {dir}/{key}.json — one JSON document per key. Keys
// are 64-hex Blake2b-256 strings from CacheKey.Compute(...).

using System.Collections.Immutable;
using System.Text.Json;
using SharedLibrary.Intelligence.Fusion;

namespace SharedLibrary.Intelligence.Lab.TierA.Cache;

/// <summary>
/// File-system <see cref="IRenderSliceCache"/>. One JSON file per
/// key under a configurable directory.
/// </summary>
public sealed class FileRenderSliceCache : IRenderSliceCache
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.cache.file";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null, // exact property names
    };

    private readonly string _directory;

    public FileRenderSliceCache(string? directory = null)
    {
        _directory = directory
            ?? Path.Combine(Path.GetTempPath(), "bcp-cinema-cache");
        System.IO.Directory.CreateDirectory(_directory);
    }

    /// <summary>Cache directory (absolute path).</summary>
    public string Directory => _directory;

    public bool TryGet(string key, out RenderSlice slice)
    {
        ArgumentNullException.ThrowIfNull(key);
        var path = PathFor(key);
        if (!File.Exists(path))
        {
            slice = null!;
            return false;
        }

        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<SliceDto>(json, Options)
            ?? throw new InvalidOperationException(
                $"{Ns}.deserialize-null.key={key[..8].ToLowerInvariant()}");
        slice = dto.ToSlice();
        return true;
    }

    public void Put(string key, RenderSlice slice)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(slice);
        var dto = SliceDto.From(slice);
        var json = JsonSerializer.Serialize(dto, Options);
        var path = PathFor(key);
        // Atomic-ish: write to temp then move.
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, json);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        File.Move(tmp, path);
    }

    private string PathFor(string key) =>
        Path.Combine(_directory, $"{key}.json");

    // Mutable DTO is required for System.Text.Json to round-trip
    // ImmutableArray<T> cleanly without a custom converter. We hold
    // it private to this file and convert at the API boundary.
    private sealed class SliceDto
    {
        public string TraceId { get; set; } = "";
        public string Engine { get; set; } = "";
        public string ScriptSource { get; set; } = "";
        public string[] CharacterBlends { get; set; } = Array.Empty<string>();
        public string HdriEnv { get; set; } = "";
        public int[] CyclesShotIndices { get; set; } = Array.Empty<int>();
        public string ManifestJsonHex { get; set; } = "";
        public string Reason { get; set; } = "";

        public static SliceDto From(RenderSlice s) => new()
        {
            TraceId = s.TraceId.Value,
            Engine = s.Engine,
            ScriptSource = s.ScriptSource,
            CharacterBlends = s.CharacterBlends.ToArray(),
            HdriEnv = s.HdriEnv,
            CyclesShotIndices = s.CyclesShotIndices.ToArray(),
            ManifestJsonHex = s.ManifestJsonHex,
            Reason = s.Reason,
        };

        public RenderSlice ToSlice() => new(
            TraceId: new KernelTraceId(TraceId),
            Engine: Engine,
            ScriptSource: ScriptSource,
            CharacterBlends: CharacterBlends.ToImmutableArray(),
            HdriEnv: HdriEnv,
            CyclesShotIndices: CyclesShotIndices.ToImmutableArray(),
            ManifestJsonHex: ManifestJsonHex,
            Reason: Reason);
    }
}
