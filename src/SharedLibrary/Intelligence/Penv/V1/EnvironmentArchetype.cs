// Bharat Cinema OS - Phase E2 - Procedural environment kernel.
//
// 5 environment archetypes per 15_PCDU_AIM_ROADMAP.md.
//
// E2.1 lands the topological classification; per-archetype
// emitters land in E2.2+ (open-battlefield first).

namespace SharedLibrary.Intelligence.Penv.V1;

public enum EnvironmentArchetype
{
    OpenBattlefield = 1, // open-battlefield plains
    SacredGrove     = 2, // Vrindavan-style forest clearing
    PalaceCourtyard = 3, // stylised stone court
    RiverCrossing   = 4, // riverbank + water plane
    MountainPass    = 5, // canyon + peaks horizon
}
