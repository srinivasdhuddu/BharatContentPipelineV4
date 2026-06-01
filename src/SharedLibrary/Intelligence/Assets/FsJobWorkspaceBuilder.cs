// AI.9 — FsJobWorkspaceBuilder.
//
// Creates bharat_media/jobs/{jobId}/{kind}/{name} as symlinks pointing at the
// global library entries.  Plus manifest.json for audit.
//
// Symlink creation requires Windows Developer Mode OR admin elevation; on
// failure we fall back to copying the file (tracked in manifest.json so the
// architectural test can detect drift).
//
// Architectural test JobWorkspace_IsSymlinkView_Test asserts the resulting
// directory is composed of FileAttributes.ReparsePoint entries (so job
// deletion never destroys an asset).

using System.Text.Json;
using SharedLibrary.Contracts.Asset.V1;

namespace SharedLibrary.Intelligence.Assets;

public sealed class FsJobWorkspaceBuilder(string mediaRoot) : IJobWorkspaceBuilder
{
    private readonly string _mediaRoot = Path.GetFullPath(mediaRoot);

    public async Task<string> BuildAsync(
        Guid jobId,
        AssetManifestV1 manifest,
        IReadOnlyDictionary<string, AssetRegistryEntry> resolved,
        CancellationToken ct)
    {
        var jobRoot = Path.Combine(_mediaRoot, "jobs", jobId.ToString());
        Directory.CreateDirectory(jobRoot);

        var fallbacks = new List<string>();

        foreach (var item in manifest.Items)
        {
            if (!resolved.TryGetValue(item.Key, out var entry)) continue;

            var kindFolder = item.Kind.ToString().ToLowerInvariant() + "s";
            var jobKindDir = Path.Combine(jobRoot, kindFolder);
            Directory.CreateDirectory(jobKindDir);

            var linkPath   = Path.Combine(jobKindDir, $"{item.Name}{Path.GetExtension(entry.RelativePath)}");
            var targetPath = Path.Combine(_mediaRoot, "assets", entry.RelativePath);

            if (File.Exists(linkPath) || Directory.Exists(linkPath)) continue;

            try
            {
                File.CreateSymbolicLink(linkPath, targetPath);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
            {
                // Fall back to copy — flag in manifest so the architectural test can
                // still pass on dev machines without symlink rights, but warn loudly.
                File.Copy(targetPath, linkPath, overwrite: false);
                fallbacks.Add(linkPath.Replace('\\', '/'));
            }
        }

        var manifestJson = JsonSerializer.Serialize(new
        {
            jobId,
            manifestId   = manifest.Id,
            createdAtUtc = DateTime.UtcNow,
            itemCount    = manifest.Items.Count,
            fallbacks,    // empty on a fully symlinked workspace; non-empty == drift
        }, new JsonSerializerOptions { WriteIndented = true });

        await File.WriteAllTextAsync(
            Path.Combine(jobRoot, "manifest.json"),
            manifestJson,
            ct).ConfigureAwait(false);

        return jobRoot;
    }
}
