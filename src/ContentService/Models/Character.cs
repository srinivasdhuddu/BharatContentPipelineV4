namespace ContentService.Models;

/// <summary>
/// Character Bible — locks the complete visual and personality identity of a character
/// so that every scene, image generation prompt, and voice direction stays consistent
/// across the entire pipeline.
/// </summary>
public class Character
{
    public string CharacterId { get; set; } = string.Empty;

    /// <summary>Display name as it appears on screen (e.g. "Lord Hero", "Emperor Ashoka").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Narrative function: Protagonist / Supporting / Narrator.</summary>
    public string Role { get; set; } = string.Empty;

    // ── Visual Identity ──────────────────────────────────────────────────────

    /// <summary>
    /// Detailed physical description used verbatim in image-generation prompts.
    /// Cover: face shape, apparent age, skin tone, eye colour and shape, eyebrow style,
    /// nose, lips, hair colour/texture/length, build (slim/muscular/stout), height
    /// impression, posture (e.g. "upright regal bearing with relaxed shoulders").
    /// Example: "Young man of about 16, wheatish-golden complexion, almond-shaped
    /// lotus-dark eyes, high cheekbones, wavy blue-black hair falling to the shoulders,
    /// athletic yet graceful build, naturally upright posture."
    /// </summary>
    public string PhysicalDescription { get; set; } = string.Empty;

    /// <summary>
    /// Exact clothing specification for image prompts.
    /// Cover: garment names, fabric, primary and accent colours (use hex where precision
    /// matters), draping style, footwear, jewellery (material, placement), weapons
    /// (carried/sheathed/absent), and any held accessories.
    /// Example: "Saffron-yellow silk dhoti with gold zari border,
    /// bare chest adorned with a gemstone on a gold chain, garland of
    /// forest flowers, gold armlets and anklets, carrying a flute in both hands."
    /// </summary>
    public string Clothing { get; set; } = string.Empty;

    /// <summary>
    /// Unique visual identifiers that must appear in every depiction to ensure
    /// instant recognisability across scenes.
    /// Example: "Feather tucked into crown, deep-blue skin tone,
    /// crest mark on chest."
    /// </summary>
    public string DistinctiveFeatures { get; set; } = string.Empty;

    /// <summary>
    /// Default expression and body language injected into scene prompts to convey
    /// the character's inner nature even in neutral shots.
    /// Example: "Gentle, knowing smile with slightly raised left eyebrow; weight
    /// shifted lightly onto one hip (tribhanga pose); eyes radiating calm compassion."
    /// </summary>
    public string PersonalityExpression { get; set; } = string.Empty;

    // ── Art Direction ────────────────────────────────────────────────────────

    /// <summary>
    /// Style tokens and rendering notes passed to the image model.
    /// Cover: art movement (Pahari miniature / Ravi Varma oil / modern digital),
    /// line weight, colour palette mood, lighting preference, and any negative prompts.
    /// Example: "Raja Ravi Varma oil-painting style, warm golden-hour lighting,
    /// rich jewel-tone palette, soft diffused shadows, no photorealism."
    /// </summary>
    public string ArtStyleNotes { get; set; } = string.Empty;

    // ── Reference Assets ─────────────────────────────────────────────────────

    /// <summary>
    /// URL of the canonical reference image generated first and approved before
    /// any scene images are produced. All subsequent generations are conditioned
    /// on this image for visual consistency.
    /// </summary>
    public string ReferenceImageUrl { get; set; } = string.Empty;

    /// <summary>
    /// Local file-system path where the reference image is cached
    /// (e.g. "assets/characters/&lt;character&gt;_ref.png").
    /// </summary>
    public string ReferenceImagePath { get; set; } = string.Empty;
}
