// Bharat Cinema OS - Phase E1.1 - ArchetypeKind.
//
// 5 procedural archetypes per 15_PCDU_AIM_ROADMAP.md and
// 13_PROCEDURAL_ASSET_NOTE.md §3.1.
//
// The archetype is the topological skeleton + proportion-range
// envelope on which the bmesh emitter (E1.2 onward) operates.

namespace SharedLibrary.Intelligence.Pae.V1;

public enum ArchetypeKind
{
    Humanoid       = 1, // bipedal, two arms, spine, head; lead characters, anchors, kids.
    QuadrupedMammal = 2,// horse, deer, cow; spine + 4 legs.
    ReptileShell   = 3, // turtle / armored low-body.
    Bird           = 4, // wings + bipedal.
    PropStatic     = 5, // bow, crown, banner, throne; no armature.
}
