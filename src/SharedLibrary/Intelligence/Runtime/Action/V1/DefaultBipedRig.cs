// Phase A2 — Default biped rig.
//
// 17 bones, bind-pose offsets in integer millimetres, hierarchy explicit
// via ParentName. Same shape as a glTF skeleton, deterministic by data.
//
// Ns: cinema.rcos.runtime.action.rig

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Runtime.Action.V1;

public static class DefaultBipedRig
{
    public const string Ns = "cinema.rcos.runtime.action.rig";
    public const string RigName = "bcp-biped-default-v1";

    public static Rig Build() => new(
        Name: RigName,
        Bones: ImmutableArray.Create(
            new Bone("root",         "",              0,   0,    0),
            new Bone("pelvis",       "root",          0, 920,    0),
            new Bone("spine",        "pelvis",        0, 180,    0),
            new Bone("chest",        "spine",         0, 220,    0),
            new Bone("neck",         "chest",         0, 180,    0),
            new Bone("head",         "neck",          0,  90,    0),
            new Bone("shoulder.l",   "chest", -190, 180,    0),
            new Bone("upperarm.l",   "shoulder.l",    0,-110,    0),
            new Bone("forearm.l",    "upperarm.l",    0,-280,    0),
            new Bone("hand.l",       "forearm.l",     0,-260,    0),
            new Bone("shoulder.r",   "chest",  190, 180,    0),
            new Bone("upperarm.r",   "shoulder.r",    0,-110,    0),
            new Bone("forearm.r",    "upperarm.r",    0,-280,    0),
            new Bone("hand.r",       "forearm.r",     0,-260,    0),
            new Bone("hip.l",        "pelvis",  -90,   0,    0),
            new Bone("hip.r",        "pelvis",   90,   0,    0),
            new Bone("jaw",          "head",     0, -40,   60)
        ));
}
