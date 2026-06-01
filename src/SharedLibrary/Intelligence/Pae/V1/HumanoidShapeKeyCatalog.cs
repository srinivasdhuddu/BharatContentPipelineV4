// Bharat Cinema OS - Phase E1.2 - HumanoidVisemeCatalog.
//
// 12 visemes (mouth shape-keys) + 8 emotion shape-keys exposed by
// every Humanoid PCDU citizen. Names locked: the bpy emitter
// writes Blender shape-keys with EXACTLY these names so any
// downstream interpreter (Rhubarb / Allosaurus lipsync; E3.3) can
// drive them by string match without further mapping.
//
// Schema tag: rcos.pae.humanoid.shapekeys.v1.

namespace SharedLibrary.Intelligence.Pae.V1;

public static class HumanoidShapeKeyCatalog
{
    public const string Schema = "rcos.pae.humanoid.shapekeys.v1";

    // 12 visemes following the Preston Blair / Rhubarb mouth chart.
    public static readonly string[] Visemes = new[]
    {
        "viseme.rest",  // neutral closed
        "viseme.ai",    // /aɪ/, open
        "viseme.e",     // /e/, mid-open
        "viseme.i",     // /i/, smile-wide
        "viseme.o",     // /oʊ/, rounded
        "viseme.u",     // /uː/, tight round
        "viseme.m",     // /m b p/, lips together
        "viseme.b",     // /b/, plosive
        "viseme.f",     // /f v/, lower-lip teeth
        "viseme.l",     // /l/, tongue-up
        "viseme.t",     // /t d n/, tip-of-tongue
        "viseme.ch",    // /ʃ tʃ/, slight pucker
    };

    // 8 emotion shape-keys (face-rig drivers).
    public static readonly string[] Emotions = new[]
    {
        "emo.joy",
        "emo.grief",
        "emo.awe",
        "emo.fear",
        "emo.anger",
        "emo.serenity",
        "emo.determination",
        "emo.wonder",
    };
}
