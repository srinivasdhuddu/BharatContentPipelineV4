// Bharat Master P0b — compose_cinematic_scene 5.1 bundle-closure gate.
//
// Host-side static analysis gate for src/BlenderWorker/blender_scripts/
// compose_cinematic_scene.py. Confirms that Master P0b's 5.1 capability
// uplift (audit Section 8.10) is wired in: AgX/ACES view transform,
// CinematicSpec bundle GN loader, 4.5-stop light controls, per-strip
// Sequencer Compositor Modifier, AND that the engine has been flipped
// from CYCLES to BLENDER_EEVEE_NEXT per Tier-C C3.
//
// Reason-trace namespace: b51.gate.compose
//
// To run:
//   dotnet test --filter "FullyQualifiedName~ComposeBundleClosureGate"

namespace IntegrationTests.Blender51;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0b")]
public sealed class ComposeBundleClosureGate
{
    private const string Ns = "b51.gate.compose";

    private static readonly string ScriptPath = Path.Combine(
        FindRepoRoot(), "src", "BlenderWorker", "blender_scripts",
        "compose_cinematic_scene.py");

    [Fact]
    public void Script_Imports_Blender51_Helpers()
    {
        var py = ReadScript();
        Assert.Contains("from _blender51 import", py);

        foreach (var symbol in new[]
        {
            "apply_4_5_light_stops",
            "apply_aces_pipeline",
            "apply_sequencer_compositor_modifier",
            "boot_banner",
            "load_cinematic_spec_bundle_gn",
        })
        {
            Assert.True(
                py.Contains(symbol),
                $"[{Ns}] compose_cinematic_scene.py missing import of " +
                $"{symbol}");
        }
    }

    [Fact]
    public void Main_Calls_5p1_Capabilities()
    {
        var py = ReadScript();
        foreach (var call in new[]
        {
            "_apply_aces_pipeline()",
            "_apply_4_5_light_stops(",
            "_apply_sequencer_compositor_modifier(",
            "_load_cinematic_spec_bundle_gn(",
            "_boot_banner(",
        })
        {
            Assert.True(
                py.Contains(call),
                $"[{Ns}] compose_cinematic_scene.py never calls {call}");
        }
    }

    [Fact]
    public void Engine_Defaults_To_EEVEE_NEXT_With_Honest_Cycles_Fallback()
    {
        var py = ReadScript();

        // Tier-C C3 contract: the cinematic composer must run on
        // EEVEE-Next when a DISPLAY surface is available (i.e. under
        // xvfb-run, which is how the C3 dispatcher invokes it).
        // P0b flips the default from unconditional Cycles to
        // EEVEE-Next-under-xvfb, with Cycles GPU as honest fallback
        // for the legacy BL.4 plain-headless path (audit Section 8.10).
        Assert.True(
            py.Contains("BLENDER_EEVEE_NEXT"),
            $"[{Ns}] compose_cinematic_scene.py does not reference " +
            "BLENDER_EEVEE_NEXT");

        // Hard guard: Cycles must no longer be the unconditional default.
        // Look for the DISPLAY-gated selection logic that P0b introduces.
        Assert.True(
            py.Contains("DISPLAY") && py.Contains("BHARAT_RENDER_ENGINE"),
            $"[{Ns}] compose_cinematic_scene.py does not gate engine on " +
            "DISPLAY / BHARAT_RENDER_ENGINE — Cycles is still unconditional");
    }

    private static string ReadScript()
    {
        Assert.True(
            File.Exists(ScriptPath),
            $"[{Ns}] compose_cinematic_scene.py missing at {ScriptPath}");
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
