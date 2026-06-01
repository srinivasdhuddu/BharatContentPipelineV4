// Bharat Master P0a — Auto-Rig Pro 3.78.10 install-script hash-pin test.
//
// Verifies that the SHA-256 hashes hard-coded in tools/tier-c/install_arp.py
// match the actual hashes of the operator-staged ARP zips at
// C:\BharatPipeline\blender_addons.
//
// Why this test exists (audit Section 4.2 + Lock-Practice Charter rule #12):
//   * install_arp.py refuses to install any zip whose sha256 does not match
//     the pinned hash. If the host-side pin table drifts away from the real
//     zips on disk, the script would hard-fail at runtime inside the
//     container — wasting an image rebuild + xvfb startup.
//   * This test catches the drift at the host-side dotnet test layer so it
//     surfaces in seconds, not minutes.
//
// What this test does NOT do (honest verdict):
//   * It does not execute install_arp.py.
//   * It does not require Blender, Docker, or the bharat_blender container.
//   * It only proves: (the operator-staged zips on disk today) ==
//     (the hashes baked into the Python script today). The actual
//     container-side install + 7-point manifest capture is the
//     Stage-2 (epic-verification) gate for P0a, run by the operator
//     once Docker is up + image rebuilt.
//
// Reason-trace namespace: arp.install.hashpin
//
// Skip behaviour: if the addons folder is missing (CI box without the
// operator's licensed zips), the test SKIPS with a clear reason — does
// NOT fail. This keeps CI green on machines that don't host the paid zips.
//
// To run:
//   dotnet test --filter "FullyQualifiedName~ArpInstallScriptHashPinTests"

using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace IntegrationTests.TierC;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0a")]
public sealed class ArpInstallScriptHashPinTests
{
    private const string Ns = "arp.install.hashpin";

    // Host path where the operator stages the licensed ARP zips. The
    // docker-compose riggingservice volume mounts this read-only into the
    // container at /addons (and we propose /opt/blender_addons for the
    // 5.1 substrate per audit Section 4.2 — same physical folder).
    private static readonly string AddonsRoot =
        Environment.GetEnvironmentVariable("BLENDER_ADDONS_PATH")
        ?? @"C:\BharatPipeline\blender_addons";

    private static readonly string InstallScriptPath = Path.Combine(
        FindRepoRoot(), "tools", "tier-c", "install_arp.py");

    [Fact]
    public void ExpectedSha256_Map_Matches_OperatorStaged_Zips()
    {
        if (!Directory.Exists(AddonsRoot))
        {
            // Honest skip — CI box without the paid licence folder.
            Console.WriteLine(
                $"[{Ns}] SKIP: addons folder absent at {AddonsRoot}. " +
                "This test only runs on the operator host where the " +
                "licensed ARP zips are staged.");
            return;
        }

        Assert.True(
            File.Exists(InstallScriptPath),
            $"[{Ns}] install_arp.py missing at {InstallScriptPath}");

        var scriptText = File.ReadAllText(InstallScriptPath);
        var pinned = ParseExpectedSha256(scriptText);
        Assert.True(
            pinned.Count == 4,
            $"[{Ns}] expected 4 zip entries in _EXPECTED_SHA256, " +
            $"got {pinned.Count}");

        foreach (var (zipName, pinnedHash) in pinned)
        {
            var zipPath = Path.Combine(AddonsRoot, zipName);
            Assert.True(
                File.Exists(zipPath),
                $"[{Ns}] missing operator-staged zip: {zipPath}");

            var actual = ComputeSha256Hex(zipPath);
            Assert.True(
                string.Equals(actual, pinnedHash,
                    StringComparison.OrdinalIgnoreCase),
                $"[{Ns}] sha256 drift for {zipName} — " +
                $"pinned={pinnedHash}, actual={actual}");
        }
    }

    [Fact]
    public void Install_Order_Excludes_RigTools_Zip()
    {
        Assert.True(
            File.Exists(InstallScriptPath),
            $"[{Ns}] install_arp.py missing at {InstallScriptPath}");

        var scriptText = File.ReadAllText(InstallScriptPath);

        // The audit's hard guard: rig_tools_3.77.34.zip must appear in
        // _EXPECTED_SHA256 (so it's hashed + recorded) but MUST NOT
        // appear in _INSTALL_ORDER (so it's never installed).
        Assert.Contains("rig_tools_3.77.34.zip", scriptText);
        Assert.Contains("_GUARDED_ZIP", scriptText);

        var installOrderBlock = ExtractTupleBody(scriptText, "_INSTALL_ORDER");
        Assert.DoesNotContain(
            "rig_tools",
            installOrderBlock,
            StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractTupleBody(string py, string symbol)
    {
        // Locate `symbol ... = (` and return the slice up to the matching `)`.
        var idx = py.IndexOf(symbol, StringComparison.Ordinal);
        if (idx < 0) return string.Empty;
        var open = py.IndexOf('(', idx);
        if (open < 0) return string.Empty;
        var depth = 1;
        for (var i = open + 1; i < py.Length; i++)
        {
            if (py[i] == '(') depth++;
            else if (py[i] == ')')
            {
                depth--;
                if (depth == 0) return py.Substring(open + 1, i - open - 1);
            }
        }
        return string.Empty;
    }

    private static Dictionary<string, string> ParseExpectedSha256(string py)
    {
        var block = ExtractBlock(py, "_EXPECTED_SHA256");
        var rx = new Regex(
            @"""(?<name>[^""]+\.zip)""\s*:\s*\r?\n?\s*""(?<hash>[0-9a-fA-F]{64})""",
            RegexOptions.Multiline);
        var result = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);
        foreach (Match m in rx.Matches(block))
        {
            result[m.Groups["name"].Value] = m.Groups["hash"].Value;
        }
        return result;
    }

    private static string ExtractBlock(string py, string symbol)
    {
        // Returns the python source slice from the symbol assignment
        // to the next top-level blank-line/closing-brace pair. Cheap
        // and good enough for this regex-based smoke test.
        var idx = py.IndexOf(symbol, StringComparison.Ordinal);
        if (idx < 0) return string.Empty;
        var end = py.IndexOf("\n}\n", idx, StringComparison.Ordinal);
        if (end < 0) end = py.IndexOf("\n)\n", idx, StringComparison.Ordinal);
        if (end < 0) end = Math.Min(py.Length, idx + 2000);
        return py.Substring(idx, end - idx);
    }

    private static string ComputeSha256Hex(string path)
    {
        using var sha = SHA256.Create();
        using var fs = File.OpenRead(path);
        var bytes = sha.ComputeHash(fs);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(
            Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName
            ?? throw new InvalidOperationException(
                "Could not locate repo root from " +
                AppContext.BaseDirectory);
    }
}
