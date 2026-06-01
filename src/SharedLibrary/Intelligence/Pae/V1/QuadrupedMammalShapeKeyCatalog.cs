// Bharat Cinema OS - PAE - QuadrupedMammalShapeKeyCatalog.
//
// Smaller shape-key surface than humanoids: a muzzle-class
// "viseme" set for vocalisation (rest/open/growl/bare-teeth/pant)
// and a 6-emotion set tuned to the mammal expressive range. Names
// are LOCKED — any downstream interpreter (lipsync / mood driver)
// reads them by exact string match.
//
// Schema tag: rcos.pae.quadruped.shapekeys.v1.

namespace SharedLibrary.Intelligence.Pae.V1;

public static class QuadrupedMammalShapeKeyCatalog
{
    public const string Schema = "rcos.pae.quadruped.shapekeys.v1";

    // 5 muzzle visemes (broader than human phonemes — quadrupeds
    // vocalise via roar / growl / pant rather than language).
    public static readonly string[] Visemes = new[]
    {
        "viseme.rest",       // muzzle closed
        "viseme.open",       // mouth open (roar / vowel)
        "viseme.growl",      // teeth slightly bared, throat tense
        "viseme.bareTeeth",  // teeth fully exposed (snarl)
        "viseme.pant",       // tongue out, mouth half-open
    };

    // 6 emotions.
    public static readonly string[] Emotions = new[]
    {
        "emo.calm",
        "emo.alert",
        "emo.aggressive",
        "emo.fear",
        "emo.curious",
        "emo.playful",
    };
}
