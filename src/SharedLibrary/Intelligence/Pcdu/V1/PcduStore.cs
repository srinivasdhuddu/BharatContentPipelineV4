// Bharat Cinema OS - Phase PCDU-2 - PcduStore.
//
// Append-only content-addressed disk store for PcduNode citizens.
// Layout on disk:
//   <root>/<nodeId[0..2]>/<nodeId>.json
//
// Properties:
//   - Content-addressed (nodeId is the filename) → idempotent Put.
//   - Append-only (Put never overwrites an existing payload-changed
//     file; identical bytes are a no-op).
//   - Merkle-verified on Get (re-validates NodeId + signature; if
//     the on-disk bytes have been tampered with, Get throws).
//   - Walk-parents traversal returns the closed ancestor set.
//
// This kernel is NOT thread-safe across processes - operators
// running concurrent renders must use a per-job subdir or external
// lock. Single-process xUnit usage is safe.
//
// Reason-trace Ns = "rcos.pcdu.store".

namespace SharedLibrary.Intelligence.Pcdu.V1;

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class PcduStoreException : Exception
{
    public string Stage { get; }
    public PcduStoreException(string stage, string reason) : base(reason)
    {
        Stage = stage;
    }
}

public sealed class PcduStore
{
    public const string Ns = "rcos.pcdu.store";

    public const string StagePut = "put";
    public const string StageGet = "get";
    public const string StageWalk = "walk";
    public const string StageRoot = "root";

    private readonly string _root;
    private readonly BigInteger _eExp;
    private readonly BigInteger _n;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    public PcduStore(string root, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(root))
            throw new PcduStoreException(StageRoot, $"{Ns}|root-empty");
        _root = root;
        _eExp = eExp;
        _n = n;
        Directory.CreateDirectory(_root);
    }

    public string Root => _root;

    /// <summary>
    /// Append a node. Returns the on-disk path. Idempotent for
    /// byte-identical nodes (no-op write). Verifies signature
    /// before persisting.
    /// </summary>
    public string Put(PcduNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!PcduSigner.Verify(node, _eExp, _n))
            throw new PcduStoreException(StagePut, $"{Ns}|put-signature-invalid|nodeId={node.NodeId}");

        var path = PathFor(node.NodeId);
        var dir = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);

        var bytes = Serialize(node);

        if (File.Exists(path))
        {
            var existing = File.ReadAllBytes(path);
            if (!BytesEqual(existing, bytes))
            {
                throw new PcduStoreException(
                    StagePut,
                    $"{Ns}|put-collision|nodeId={node.NodeId}|on-disk-differs");
            }
            return path; // idempotent
        }

        File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>
    /// Retrieve a node by content-id. Verifies the on-disk bytes
    /// against NodeId + signature; throws on tamper.
    /// </summary>
    public PcduNode Get(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
            throw new PcduStoreException(StageGet, $"{Ns}|get-nodeid-empty");

        var path = PathFor(nodeId);
        if (!File.Exists(path))
            throw new PcduStoreException(StageGet, $"{Ns}|get-not-found|nodeId={nodeId}");

        var bytes = File.ReadAllBytes(path);
        PcduNode? node;
        try
        {
            node = JsonSerializer.Deserialize<PcduNode>(bytes, JsonOpts);
        }
        catch (JsonException jx)
        {
            throw new PcduStoreException(
                StageGet,
                $"{Ns}|get-deserialise-failed|nodeId={nodeId}|{jx.Message}");
        }

        if (node is null)
            throw new PcduStoreException(StageGet, $"{Ns}|get-null|nodeId={nodeId}");

        if (!string.Equals(node.NodeId, nodeId, StringComparison.OrdinalIgnoreCase))
            throw new PcduStoreException(
                StageGet,
                $"{Ns}|get-nodeid-mismatch|expected={nodeId}|on-disk={node.NodeId}");

        if (!PcduSigner.Verify(node, _eExp, _n))
            throw new PcduStoreException(
                StageGet,
                $"{Ns}|get-signature-invalid|nodeId={nodeId}");

        return node;
    }

    public bool Has(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId)) return false;
        return File.Exists(PathFor(nodeId));
    }

    /// <summary>
    /// Walk all ancestors of <paramref name="nodeId"/> (parents,
    /// grandparents, ...). The starting node IS included. Returns
    /// node-ids in deterministic Ordinal-ascending order. Throws
    /// if any ancestor is missing or tampered.
    /// </summary>
    public IReadOnlyList<string> WalkAncestors(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
            throw new PcduStoreException(StageWalk, $"{Ns}|walk-nodeid-empty");

        var visited = new SortedSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        stack.Push(nodeId);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (!visited.Add(current)) continue;
            var node = Get(current); // re-verifies signature on each hop
            foreach (var p in node.ParentIds)
            {
                if (!visited.Contains(p)) stack.Push(p);
            }
        }

        return new List<string>(visited);
    }

    private string PathFor(string nodeId)
    {
        var prefix = nodeId.Length >= 2 ? nodeId.Substring(0, 2).ToLowerInvariant() : "00";
        return Path.Combine(_root, prefix, nodeId.ToLowerInvariant() + ".json");
    }

    /// <summary>
    /// E7.2 — find all sibling-render branches: scan every node
    /// in the store and return those whose ParentIds include
    /// <paramref name="parentNodeId"/>. Optional kind filter.
    /// Returns NodeIds in deterministic Ordinal-ascending order.
    /// Each child's signature is re-verified.
    /// </summary>
    public IReadOnlyList<string> FindChildren(
        string parentNodeId, PcduKind? kindFilter = null)
    {
        if (string.IsNullOrWhiteSpace(parentNodeId))
            throw new PcduStoreException(StageWalk, $"{Ns}|find-children-parent-empty");
        var result = new SortedSet<string>(StringComparer.Ordinal);
        if (!Directory.Exists(_root)) return new List<string>(result);
        foreach (var file in Directory.EnumerateFiles(_root, "*.json", SearchOption.AllDirectories))
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(file); }
            catch (IOException) { continue; }
            PcduNode? node;
            try { node = JsonSerializer.Deserialize<PcduNode>(bytes, JsonOpts); }
            catch (JsonException) { continue; }
            if (node is null) continue;
            if (kindFilter.HasValue && node.Kind != kindFilter.Value) continue;
            bool match = false;
            foreach (var p in node.ParentIds)
            {
                if (string.Equals(p, parentNodeId, StringComparison.OrdinalIgnoreCase))
                { match = true; break; }
            }
            if (!match) continue;
            if (!PcduSigner.Verify(node, _eExp, _n))
                throw new PcduStoreException(
                    StageWalk,
                    $"{Ns}|find-children-signature-invalid|nodeId={node.NodeId}");
            result.Add(node.NodeId);
        }
        return new List<string>(result);
    }

    private static byte[] Serialize(PcduNode node)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, node, JsonOpts);
        return ms.ToArray();
    }

    private static bool BytesEqual(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }
}
