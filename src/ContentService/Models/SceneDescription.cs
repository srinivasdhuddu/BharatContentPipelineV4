namespace ContentService.Models;

/// <summary>
/// A single scene unit within a video script.
/// Carries every parameter needed by the image generator, voice synthesiser,
/// and video assembler so each service can work from this record alone.
/// </summary>
public class SceneDescription
{
    /// <summary>1-based position of this scene in the video.</summary>
    public int SceneNumber { get; set; }

    /// <summary>
    /// Full image-generation prompt for this scene — written as a self-contained
    /// description that references character IDs in <see cref="CharactersInScene"/>
    /// and is conditioned on each character's <see cref="Character.ReferenceImageUrl"/>.
    /// </summary>
    public string VisualDescription { get; set; } = string.Empty;

    /// <summary>The narration text spoken over this scene by the voice synthesiser.</summary>
    public string NarrationSegment { get; set; } = string.Empty;

    /// <summary>Target screen time for this scene in seconds.</summary>
    public int DurationSeconds { get; set; }

    /// <summary>Emotional tone that drives background music selection and image-prompt mood tokens.</summary>
    public MoodKeyword Mood { get; set; }

    /// <summary>
    /// Background music volume as a 0.0–1.0 multiplier applied during audio mixing.
    /// Typically lower (0.1–0.2) under narration, higher (0.4–0.6) during silent visuals.
    /// </summary>
    public double BGMVolumeLevel { get; set; }

    /// <summary>
    /// Character IDs (matching <see cref="Character.CharacterId"/>) that appear in
    /// this scene. Used to pull each character's reference image for visual conditioning.
    /// </summary>
    public List<string> CharactersInScene { get; set; } = [];

    /// <summary>
    /// Physical location and environment description injected into the image prompt
    /// (e.g. "banks of the Yamuna river at golden hour, lush forest backdrop").
    /// </summary>
    public string SceneSetting { get; set; } = string.Empty;

    /// <summary>
    /// Cinematographic framing instruction appended to the image prompt
    /// (e.g. "wide shot", "close-up", "medium shot", "over-the-shoulder").
    /// </summary>
    public string CameraAngle { get; set; } = string.Empty;

    /// <summary>
    /// Lighting atmosphere appended to the image prompt
    /// (e.g. "soft dawn light", "dramatic chiaroscuro", "warm candlelight", "moonlit").
    /// </summary>
    public string LightingMood { get; set; } = string.Empty;
}
