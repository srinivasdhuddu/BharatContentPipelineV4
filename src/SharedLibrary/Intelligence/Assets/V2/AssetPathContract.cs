// AL1 — On-disk canonical path contract.
//
// Layout (locked):
//   {root}\{kind-folder}\{family-path-with-os-seps}\{name}\v{rev}\{file}
//
// Example (Windows, root = C:\BharatPipeline\assets):
//   C:\BharatPipeline\assets\rig\universal\indic\indo-aryan\hi-IN\<char>\v1\<char>.blend
//
// Pure-static · stateless · deterministic.  Reason-trace Ns="asset.path.contract".
// Round-trip invariant: ParseFromPath(BuildCanonicalPath(parts)) == parts
//   for every (kind, bcp47, name, rev, file) where the inputs satisfy Validate.

using System;
using System.IO;
using SharedLibrary.Intelligence.Assets.V2.NativityFamily;

namespace SharedLibrary.Intelligence.Assets.V2;

/// <summary>Decomposed view of a canonical asset path.</summary>
/// <param name="Kind">3D taxonomy classification.</param>
/// <param name="Bcp47">One of the 17 supported leaf tags.</param>
/// <param name="NativityFamilyPath">Full slash-delimited family path (e.g. "universal/indic/indo-aryan/hi-IN").</param>
/// <param name="Name">lowercase-snake asset stable name.</param>
/// <param name="Revision">1-based revision counter.</param>
/// <param name="FileName">File name only (no directories).</param>
public sealed record AssetPathParts(
    AssetKind3D Kind,
    string Bcp47,
    string NativityFamilyPath,
    string Name,
    int Revision,
    string FileName);

/// <summary>
/// Pure-static contract for the on-disk asset path layout.
/// Reason-traced Ns="asset.path.contract".
/// </summary>
public static class AssetPathContract
{
    private const string Ns = "asset.path.contract";

    /// <summary>
    /// Build the canonical absolute path for an asset binary.
    /// Throws <see cref="ArgumentException"/> if any input fails <see cref="ValidateInputs"/>.
    /// </summary>
    public static string BuildCanonicalPath(
        string root,
        AssetKind3D kind,
        string bcp47,
        string name,
        int revision,
        string fileName)
    {
        var v = ValidateInputs(root, bcp47, name, revision, fileName);
        if (!v.IsValid)
            throw new ArgumentException(v.Reason);

        // family path uses '/' canonically; on disk it becomes Path.DirectorySeparatorChar.
        var familyPath = NativityFamilyTree.PathOf(bcp47);
        var familyOsPath = familyPath.Replace(NativityFamilyTree.Separator, Path.DirectorySeparatorChar);

        return Path.Combine(
            root,
            kind.ToFolderName(),
            familyOsPath,
            name,
            $"v{revision}",
            fileName);
    }

    /// <summary>Sealed verdict of one validation pass.</summary>
    public sealed record Verdict(bool IsValid, string Reason);

    /// <summary>
    /// Validate raw inputs WITHOUT touching the filesystem.  Pure.
    /// </summary>
    public static Verdict ValidateInputs(
        string root,
        string bcp47,
        string name,
        int revision,
        string fileName)
    {
        if (string.IsNullOrWhiteSpace(root))
            return new(false, $"{Ns}: root is null/whitespace");
        if (!NativityFamilyTree.IsKnownBcp47(bcp47))
            return new(false, $"{Ns}: unknown bcp47 '{bcp47}'");
        if (string.IsNullOrWhiteSpace(name))
            return new(false, $"{Ns}: name is null/whitespace");
        if (name != name.ToLowerInvariant())
            return new(false, $"{Ns}: name must be lowercase-snake (got '{name}')");
        if (name.IndexOfAny(new[] { ' ', '/', '\\', ':', '*', '?', '"', '<', '>', '|' }) >= 0)
            return new(false, $"{Ns}: name contains forbidden character (got '{name}')");
        if (revision < 1)
            return new(false, $"{Ns}: revision must be ≥ 1 (got {revision})");
        if (string.IsNullOrWhiteSpace(fileName))
            return new(false, $"{Ns}: fileName is null/whitespace");
        if (fileName.IndexOfAny(new[] { '/', '\\' }) >= 0)
            return new(false, $"{Ns}: fileName must not contain path separators (got '{fileName}')");
        return new(true, $"{Ns}: ok");
    }

    /// <summary>
    /// Parse a canonical path back into its parts.  Returns true on success.
    /// Path must be rooted at <paramref name="root"/> (case-insensitive on Windows;
    /// ordinal elsewhere — uses <c>StringComparison.OrdinalIgnoreCase</c>).
    /// </summary>
    public static bool TryParseFromPath(string root, string path, out AssetPathParts? parts)
    {
        parts = null;
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(path))
            return false;

        var rootFull  = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var pathFull  = Path.GetFullPath(path);
        if (!pathFull.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
            return false;

        var rel = pathFull.Substring(rootFull.Length);
        if (rel.Length > 0 && (rel[0] == Path.DirectorySeparatorChar || rel[0] == Path.AltDirectorySeparatorChar))
            rel = rel.Substring(1);

        var segs = rel.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                              StringSplitOptions.None);
        // Minimum: kind / family-root(=universal) / ... / name / vN / file → ≥ 5 segments.
        if (segs.Length < 5)
            return false;

        var kind = AssetKind3DExtensions.TryFromFolderName(segs[0]);
        if (kind is null)
            return false;

        // family path occupies segments [1 .. depth].  Depth determined by walking until
        // we find a "vN" segment two-from-the-end (file is last, vN is second-to-last,
        // name is third-to-last).
        if (segs.Length < 5)
            return false;
        var fileName  = segs[^1];
        var verSeg    = segs[^2];
        var nameSeg   = segs[^3];
        if (!verSeg.StartsWith('v') || verSeg.Length < 2)
            return false;
        if (!int.TryParse(verSeg.AsSpan(1), out var revision) || revision < 1)
            return false;

        // family path = segs[1 .. ^4] joined with '/'
        var familySegs = new string[segs.Length - 4];
        Array.Copy(segs, 1, familySegs, 0, familySegs.Length);
        if (familySegs.Length == 0)
            return false;
        var familyPath = string.Join(NativityFamilyTree.Separator, familySegs);

        var leaf = familySegs[^1]; // bcp47 leaf is the last family segment
        if (!NativityFamilyTree.IsKnownBcp47(leaf))
            return false;
        if (NativityFamilyTree.PathOf(leaf) != familyPath)
            return false;

        // Inputs validation (lowercase-snake name etc.)
        var v = ValidateInputs(root, leaf, nameSeg, revision, fileName);
        if (!v.IsValid)
            return false;

        parts = new AssetPathParts(kind.Value, leaf, familyPath, nameSeg, revision, fileName);
        return true;
    }
}
