// Bharat Master P0c — physics_cache_audit.py host-side lint gate.
//
// Static analysis of tools/tier-c/physics_cache_audit.py. We confirm
// (without launching Blender) that the operator-staged audit script:
//   * Reason-trace namespace == cinema.pcr.physics_audit
//   * Probes Mantaflow (FLUID), Cloth (CLOTH), Particle (PARTICLE_SYSTEM),
//     and Rigid Body (rigidbody_world).
//   * Writes a manifest with field `physicsCacheShas`.
//   * Returns non-zero on phase-red (cache dir missing).

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0c")]
public sealed class PhysicsCacheAuditScriptLintTests
{
    private const string Ns = "cinema.pcr.physics_audit.lint";

    private static readonly string ScriptPath = Path.Combine(
        FindRepoRoot(), "tools", "tier-c", "physics_cache_audit.py");

    [Fact]
    public void Script_Exists()
    {
        Assert.True(File.Exists(ScriptPath),
            $"[{Ns}] physics_cache_audit.py missing at {ScriptPath}");
    }

    [Fact]
    public void Script_Probes_All_Four_Physics_Modifier_Kinds()
    {
        var py = File.ReadAllText(ScriptPath);
        foreach (var kind in new[] { "FLUID", "CLOTH", "PARTICLE_SYSTEM", "RIGID_BODY" })
        {
            Assert.True(py.Contains(kind),
                $"[{Ns}] script does not probe modifier kind {kind}");
        }
        // Rigid body world is scene-level, not modifier-level.
        Assert.Contains("rigidbody_world", py);
    }

    [Fact]
    public void Script_Uses_Correct_ReasonTrace_Namespace()
    {
        var py = File.ReadAllText(ScriptPath);
        Assert.Contains("cinema.pcr.physics_audit", py);
    }

    [Fact]
    public void Manifest_Has_Required_Fields()
    {
        var py = File.ReadAllText(ScriptPath);
        foreach (var field in new[]
        {
            "physicsCacheShas",
            "blenderVersion",
            "gpuModel",
            "phaseRedEntries",
        })
        {
            Assert.True(py.Contains(field),
                $"[{Ns}] manifest does not emit field {field}");
        }
    }

    [Fact]
    public void Script_Returns_NonZero_On_PhaseRed()
    {
        var py = File.ReadAllText(ScriptPath);
        // Phase-red contract (audit S9.4): cache-miss must fail loudly.
        Assert.Contains("phase_red", py);
        Assert.Contains("return 3", py);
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
