// Bharat Cinema OS - PAE - ReptileShellShapeKeyCatalog.
//
// Tiny shape-key surface: reptiles have minimal facial expressivity.
// 3 muzzle visemes (rest / open / hiss) + 4 emotions tuned to the
// reptile expressive range (calm / alert / defensive / curious).
//
// Schema tag: rcos.pae.reptile.shapekeys.v1.

namespace SharedLibrary.Intelligence.Pae.V1;

public static class ReptileShellShapeKeyCatalog
{
    public const string Schema = "rcos.pae.reptile.shapekeys.v1";

    public static readonly string[] Visemes = new[]
    {
        "viseme.rest",
        "viseme.open",
        "viseme.hiss",
    };

    public static readonly string[] Emotions = new[]
    {
        "emo.calm",
        "emo.alert",
        "emo.defensive",
        "emo.curious",
    };
}
