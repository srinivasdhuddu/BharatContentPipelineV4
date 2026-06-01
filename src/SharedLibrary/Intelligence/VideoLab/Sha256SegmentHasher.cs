// VL.1 — SHA-256 segment hasher (deterministic, canonical-byte-form).
// Same hash for same logical content even across machine/process restarts. Drives the
// segment cache hit rate — if the hash function is non-deterministic the cache becomes
// useless. We sort everything before serialising and use Ordinal string comparison.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RenderIRDoc = SharedLibrary.Models.World.RenderIR;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed class Sha256SegmentHasher : ISegmentHasher
{
    public string Hash(
        RenderIRDoc ir,
        IReadOnlyList<string> inputIds,
        IReadOnlyList<int> layerOrders,
        IReadOnlyList<string> filterNames)
    {
        var sb = new StringBuilder(2048);
        sb.Append("ir_version=").Append(ir.Version).Append('\n');

        // Inputs: sort by id, write Kind|ContentHash|Path. ContentHash already encodes Path's bytes
        // (it was computed by the producer over the file content) — including Path makes the segment
        // hash sensitive to relocation, which is what we want (a moved file is a new render).
        var inputsById = ir.Inputs.ToDictionary(i => i.Id, StringComparer.Ordinal);
        foreach (var id in inputIds.OrderBy(x => x, StringComparer.Ordinal))
        {
            if (!inputsById.TryGetValue(id, out var input)) continue;
            sb.Append("in:").Append(input.Id).Append('|')
              .Append(input.Kind).Append('|')
              .Append(input.ContentHash).Append('|')
              .Append(input.Path).Append('\n');
        }

        // Layers: sort by Order, write each Param key=value pair sorted by key.
        var layersByOrder = ir.Layers.ToDictionary(l => l.Order);
        foreach (var order in layerOrders.OrderBy(x => x))
        {
            if (!layersByOrder.TryGetValue(order, out var layer)) continue;
            sb.Append("la:").Append(order.ToString(CultureInfo.InvariantCulture))
              .Append('|').Append(layer.InputId);
            foreach (var kv in layer.Params.OrderBy(p => p.Key, StringComparer.Ordinal))
                sb.Append('|').Append(kv.Key).Append('=').Append(kv.Value);
            sb.Append('\n');
        }

        // Filters: filter names may repeat within an IR; we hash all params for every filter
        // whose name appears in filterNames. Deterministic via sort-by-name then sort-by-param-key.
        var filterNameSet = new HashSet<string>(filterNames, StringComparer.Ordinal);
        foreach (var f in ir.Filters
                            .Where(f => filterNameSet.Contains(f.Name))
                            .OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            sb.Append("fi:").Append(f.Name);
            foreach (var kv in f.Params.OrderBy(p => p.Key, StringComparer.Ordinal))
                sb.Append('|').Append(kv.Key).Append('=').Append(kv.Value);
            sb.Append('\n');
        }

        // Audio + output are global to the IR — include them so a global edit invalidates all segments.
        sb.Append("au:").Append(ir.Audio.MusicInputId ?? "")
          .Append('|').Append(string.Join(",", ir.Audio.VoiceInputIds.OrderBy(x => x, StringComparer.Ordinal)))
          .Append('|').Append(string.Join(",", ir.Audio.SfxInputIds.OrderBy(x => x, StringComparer.Ordinal)))
          .Append('\n');
        sb.Append("ou:").Append(ir.Output.WidthPx).Append('x').Append(ir.Output.HeightPx)
          .Append('@').Append(ir.Output.Fps)
          .Append('/').Append(ir.Output.Codec).Append('/').Append(ir.Output.Container)
          .Append('\n');

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var sha = SHA256.HashData(bytes);
        return Convert.ToHexString(sha).ToLowerInvariant(); // 64-char lowercase hex
    }
}
