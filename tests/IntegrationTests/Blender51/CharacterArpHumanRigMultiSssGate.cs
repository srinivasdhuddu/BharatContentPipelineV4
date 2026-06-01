// Bharat Master P0b — render_character ARP HUMAN rig + multi-scatter SSS gate.
//
// Host-side static analysis gate for src/BlenderWorker/blender_scripts/
// render_character.py. Confirms that Master P0b's 5.1 capability uplift
// (audit Section 8.10) is wired in: Principled BSDF multi-scatter SSS
// skin via _blender51.make_skin_material, ARP HUMAN rig via
// _blender51.append_arp_human_rig (with honest fallback to the legacy
// iso-sphere + cylinder body when ARP is unavailable), and AgX/ACES
// view transform.
//
// Reason-trace namespace: b51.gate.character
//
// To run:
//   dotnet test --filter "FullyQualifiedName~CharacterArpHumanRigMultiSssGate"

namespace IntegrationTests.Blender51;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0b")]
public sealed class CharacterArpHumanRigMultiSssGate
{
    private const string Ns = "b51.gate.character";

    private static readonly string ScriptPath = Path.Combine(
        FindRepoRoot(), "src", "BlenderWorker", "blender_scripts",
        "render_character.py");

    private static readonly string HelperPath = Path.Combine(
        FindRepoRoot(), "src", "BlenderWorker", "blender_scripts",
        "_blender51.py");

    [Fact]
    public void Script_Imports_Blender51_Helpers()
    {
        var py = ReadScript();
        Assert.Contains("from _blender51 import", py);

        foreach (var symbol in new[]
        {
            "append_arp_human_rig",
            "apply_aces_pipeline",
            "boot_banner",
            "make_skin_material",
        })
        {
            Assert.True(
                py.Contains(symbol),
                $"[{Ns}] render_character.py missing import of {symbol}");
        }
    }

    [Fact]
    public void BuildCharacter_Uses_SkinMaterial_And_ArpRig()
    {
        var py = ReadScript();

        // Skin material must come from _blender51 (multi-scatter SSS),
        // not from the legacy diffuse_color path.
        Assert.True(
            py.Contains("_make_skin_material("),
            $"[{Ns}] render_character.py never calls _make_skin_material()");

        // ARP HUMAN rig must be attempted (with honest fallback to
        // legacy iso-sphere+cylinder when ARP unavailable on this build).
        Assert.True(
            py.Contains("_append_arp_human_rig("),
            $"[{Ns}] render_character.py never calls _append_arp_human_rig()");

        // AgX/ACES view transform must be applied before render.
        Assert.True(
            py.Contains("_apply_aces_pipeline()"),
            $"[{Ns}] render_character.py never calls _apply_aces_pipeline()");
    }

    [Fact]
    public void Helper_Skin_Material_Uses_Multi_Scatter_Sss()
    {
        Assert.True(
            File.Exists(HelperPath),
            $"[{Ns}] _blender51.py missing at {HelperPath}");
        var py = File.ReadAllText(HelperPath);

        // Multi-scatter SSS path: Principled BSDF + RANDOM_WALK
        // subsurface_method (audit Section 8.4.2).
        Assert.Contains("ShaderNodeBsdfPrincipled", py);
        Assert.Contains("subsurface_method", py);
        Assert.Contains("RANDOM_WALK", py);
    }

    private static string ReadScript()
    {
        Assert.True(
            File.Exists(ScriptPath),
            $"[{Ns}] render_character.py missing at {ScriptPath}");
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
