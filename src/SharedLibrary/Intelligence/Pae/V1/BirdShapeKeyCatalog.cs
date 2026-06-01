// Bharat Cinema OS - PAE - BirdShapeKeyCatalog.
//
// 4 beak-class visemes (rest / open / chirp / squawk) + 5
// emotions tuned to the bird expressive range.
//
// Schema tag: rcos.pae.bird.shapekeys.v1.

namespace SharedLibrary.Intelligence.Pae.V1;

public static class BirdShapeKeyCatalog
{
    public const string Schema = "rcos.pae.bird.shapekeys.v1";

    public static readonly string[] Visemes = new[]
    {
        "viseme.rest",
        "viseme.open",
        "viseme.chirp",
        "viseme.squawk",
    };

    public static readonly string[] Emotions = new[]
    {
        "emo.calm",
        "emo.alert",
        "emo.aggressive",
        "emo.fear",
        "emo.curious",
    };
}
