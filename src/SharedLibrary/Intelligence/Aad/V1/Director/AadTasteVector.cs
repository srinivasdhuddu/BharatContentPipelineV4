// Bharat Cinema OS · N5 sub-step N5.3 · AadTasteVector.
//
// Signed per-scene taste output of the Autonomous Artistic
// Director. AIM §14. All numeric fields are integer (basis points /
// milli) so canonical JSON is byte-stable across cultures.
//
// Schema tag: cinema.aad.taste.v1
// Ns:         cinema.aad.taste
//
// OperatorOverrideTag MUST be empty for a valid taste vector — the
// §14 "no operator in the loop" contract. Any non-empty value
// triggers the AAD gate's "director-violation".

namespace SharedLibrary.Intelligence.Aad.V1.Director;

public sealed record AadTasteVector(
    string Schema,
    string AnchorHashBlake2b,
    string PriorFeatureHashBlake2b,
    string BeatHashBlake2b,
    long   Seed,
    string RasaWeightsCsv,
    int    RhythmBiasMilli,
    string LightingMotifTag,
    string PaletteSkewLabMilli,
    int    VisemeRestraintBp,
    string OperatorOverrideTag,
    string TasteHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.aad.taste.v1";

    /// <summary>The eight canonical Rasa axes used by the contract.</summary>
    public static readonly System.Collections.Generic.IReadOnlyList<string> RasaAxes =
        new[] { "adbhuta", "bhayanaka", "bibhatsa", "hasya", "karuna", "raudra", "shanta", "shringara" };

    /// <summary>The 24-entry lighting-motif lookup, locked.</summary>
    public static readonly System.Collections.Generic.IReadOnlyList<string> LightingMotifs =
        new[]
        {
            "warm-3500K-hero",      "cool-5600K-clinic",       "candle-2200K-intimate",
            "moonlit-blue-night",   "dawn-3000K-gradient",     "noon-6500K-hardshadow",
            "overcast-5000K-soft",  "neon-3200K-cyan-magenta", "stormgrey-5500K-flat",
            "firelight-1800K-glow", "marigold-2700K-festival", "templebrass-2400K-arati",
            "monsoon-4800K-rain",   "silvermoon-7200K-cold",   "saffron-3300K-pre-dusk",
            "indigo-4400K-twilight","sandalwood-2900K-warm",   "lotus-4100K-ethereal",
            "ember-1900K-low-key",  "rangoli-3000K-courtyard", "starlight-9000K-keylight",
            "kerosene-2100K-village","ghee-lamp-1700K-diya",   "silver-screen-6500K-stage",
        };
}
