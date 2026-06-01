// Bharat Master P0b — EEVEE-xvfb Vulkan + ACES + light-link gate.
//
// Host-side static analysis gate for src/BlenderWorker/blender_scripts/
// render_eevee_xvfb.py. Confirms that Master P0b's 5.1 capability
// uplift (audit Section 8.10) is wired in via the _blender51 helper
// module: Vulkan backend, EEVEE-Next cache warm, AgX/ACES view
// transform, hero-collection light linking, and Path Template output.
//
// Why host-side (audit Section 8.13 honesty):
//   * The exact bpy attribute spellings inside Blender 5.1.1 (e.g.
//     prefs.system.gpu_backend) are verify-monday items. The Python
//     side keeps them guarded with hasattr() + truthful ATTACHED/SKIP
//     logs (Lock-Practice Charter rule #12). What we CAN test
//     deterministically on the host is that the script calls the
//     helpers at all — that's this gate.
//
// What this test does NOT do:
//   * It does not launch Blender or xvfb.
//   * It does not exercise any GPU code.
//   * It does not depend on Docker.
//
// Reason-trace namespace: b51.gate.eevee_xvfb
//
// To run:
//   dotnet test --filter "FullyQualifiedName~EeveeXvfbVulkanAcesGate"

namespace IntegrationTests.Blender51;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0b")]
public sealed class EeveeXvfbVulkanAcesGate
{
    private const string Ns = "b51.gate.eevee_xvfb";

    private static readonly string ScriptPath = Path.Combine(
        FindRepoRoot(), "src", "BlenderWorker", "blender_scripts",
        "render_eevee_xvfb.py");

    [Fact]
    public void Script_Imports_Blender51_Helpers()
    {
        var py = ReadScript();
        Assert.Contains("from _blender51 import", py);

        // All five P0b helpers must be imported.
        foreach (var symbol in new[]
        {
            "apply_aces_pipeline",
            "boot_banner",
            "link_lights_to_hero_collection",
            "render_path_template",
            "set_vulkan_backend",
            "warm_eevee_cache",
        })
        {
            Assert.True(
                py.Contains(symbol),
                $"[{Ns}] render_eevee_xvfb.py is missing import of {symbol}");
        }
    }

    [Fact]
    public void Main_Calls_Vulkan_Cache_Aces_LightLink_PathTemplate()
    {
        var py = ReadScript();

        // Each helper must have at least one call-site (presence as
        // import is not enough — they must be invoked).
        foreach (var call in new[]
        {
            "_set_vulkan_backend()",
            "_warm_eevee_cache()",
            "_apply_aces_pipeline()",
            "_link_lights_to_hero_collection(",
            "_render_path_template(",
            "_boot_banner(",
        })
        {
            Assert.True(
                py.Contains(call),
                $"[{Ns}] render_eevee_xvfb.py never calls {call}");
        }
    }

    [Fact]
    public void Engine_Is_EEVEE_NEXT_Not_Cycles()
    {
        var py = ReadScript();

        // Tier-C C3 contract: EEVEE-Next entrypoint. Hard fail if
        // someone has switched it back to CYCLES.
        Assert.True(
            py.Contains("_set_eevee_next_or_die"),
            $"[{Ns}] render_eevee_xvfb.py no longer enforces EEVEE-Next");

        // Hard guard: CYCLES must not be the active engine setting in
        // this script. Look for any line that assigns CYCLES to engine.
        Assert.DoesNotContain("engine = \"CYCLES\"", py);
        Assert.DoesNotContain("engine = 'CYCLES'", py);
    }

    private static string ReadScript()
    {
        Assert.True(
            File.Exists(ScriptPath),
            $"[{Ns}] render_eevee_xvfb.py missing at {ScriptPath}");
        return File.ReadAllText(ScriptPath);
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
