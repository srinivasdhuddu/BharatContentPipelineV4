// RM.4 — RenderDirector contract.
// Picks (Archetype, Environment, CameraPreset) for BlenderAutoDirectedEngine.
// Heuristic impl ships now; ML.NET-backed RenderDirector lands at MLN.x and
// trains on lab-feedback rows for kinds {ChangeEmotion, AdjustMotion, PinRenderMode}.

using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.RenderEngines.Blender;

namespace SharedLibrary.Ml;

/// <summary>One director decision per scene.</summary>
public sealed record RenderDirectorDecision(
    int SceneNumber,
    string Archetype,
    string Environment,
    string CameraPreset,
    /// <summary>0..1 — how aggressively to use procedural fill.</summary>
    float ProceduralIntensity,
    IReadOnlyList<string> Rationale);

/// <summary>
/// RM.4 — selects archetype/environment/camera for a scene.  Inputs: scene
/// signal bundle + locked character identities (so a lead-character scene gets
/// <c>DivineWarrior</c>, never <c>CommonPerson</c>).
/// </summary>
public interface IRenderDirector
{
    RenderDirectorDecision Direct(SceneIntel scene, IReadOnlyList<CharacterIdentity> characters);
}

/// <summary>
/// Cold-start director — deterministic gates over scene signals + character
/// names.  Replaceable by <c>MlRenderDirector</c> at MLN.x without contract churn.
/// </summary>
public sealed class HeuristicRenderDirector : IRenderDirector
{
    public RenderDirectorDecision Direct(SceneIntel scene, IReadOnlyList<CharacterIdentity> characters)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(characters);
        var reasons = new List<string>();

        // Archetype: emotion + character-count picks.
        // P-CLEAN S9: explicit pilot-character branch removed (lead+companion →
        // DivineWarrior) removed. The N18 Phase U `CharacterRegistry`
        // returns `RigArchetypeId` directly per character; this heuristic
        // director will consult that registry in Phase U-5 wiring.
        string archetype;
        if (scene.EmotionIntensity >= 0.70f && characters.Count <= 2)
        {
            archetype = BlenderArchetypes.Sage;
            reasons.Add($"emotion={scene.EmotionIntensity:0.00} ≥ 0.70 + ≤2 characters → Sage");
        }
        else if (characters.Count >= 4)
        {
            archetype = BlenderArchetypes.CommonPerson;
            reasons.Add($"{characters.Count} characters → CommonPerson (crowd)");
        }
        else
        {
            archetype = BlenderArchetypes.Devotee;
            reasons.Add("default → Devotee");
        }

        // Environment: complexity + asset availability gate.
        string env;
        if (scene.Complexity >= 0.75f)
        {
            env = BlenderEnvironments.Battlefield;
            reasons.Add($"complexity={scene.Complexity:0.00} ≥ 0.75 → Battlefield");
        }
        else if (archetype == BlenderArchetypes.Sage)
        {
            env = BlenderEnvironments.Forest;
            reasons.Add("Sage archetype → Forest");
        }
        else if (scene.AssetAvailability < 0.40f)
        {
            env = BlenderEnvironments.Studio;
            reasons.Add($"asset-avail={scene.AssetAvailability:0.00} < 0.40 → Studio (procedural fallback)");
        }
        else
        {
            env = BlenderEnvironments.Palace;
            reasons.Add("default → Palace");
        }

        // Camera: emotion + complexity gate.
        string camera;
        if (scene.EmotionIntensity >= 0.80f)
        {
            camera = BlenderCameraPresets.LockedClose;
            reasons.Add($"emotion={scene.EmotionIntensity:0.00} ≥ 0.80 → LockedClose (85mm)");
        }
        else if (scene.Complexity >= 0.70f)
        {
            camera = BlenderCameraPresets.Crane;
            reasons.Add($"complexity={scene.Complexity:0.00} ≥ 0.70 → Crane");
        }
        else if (scene.EmotionIntensity >= 0.50f)
        {
            camera = BlenderCameraPresets.ShoulderTrack;
            reasons.Add($"emotion={scene.EmotionIntensity:0.00} ≥ 0.50 → ShoulderTrack (35mm)");
        }
        else
        {
            camera = BlenderCameraPresets.OrbitWide;
            reasons.Add("default → OrbitWide (24mm)");
        }

        // Procedural intensity: inversely proportional to asset availability.
        var procedural = Math.Clamp(1f - scene.AssetAvailability, 0f, 1f);

        return new RenderDirectorDecision(
            SceneNumber: scene.SceneNumber,
            Archetype: archetype,
            Environment: env,
            CameraPreset: camera,
            ProceduralIntensity: procedural,
            Rationale: reasons);
    }
}
