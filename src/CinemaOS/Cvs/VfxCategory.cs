// Bharat Master P0d · src/CinemaOS/Cvs/VfxCategory.cs
//
// Pillar VII (Cinematic VFX Substrate) typed-contract enum, audit
// §9.8 table. Stable order — CvsResolver.BaseTable indexes by it.
// Truthful verdict (charter rule #12): the audit does not pre-
// declare this enum anywhere; it lands here for the first time.

namespace CinemaOS.Cvs;

public enum VfxCategory
{
    Atmosphere            = 0, // Mantaflow Smoke + Volume Grid SDF
    Destruction           = 1, // Rigid Body + Cell Fracture
    Magic                 = 2, // Particles + Volume Grid + Compositor Glare
    Natural               = 3, // Mantaflow Liquid + Force Fields
    Crowds                = 4, // GN Instance-on-Points + Bone Info
    EnvironmentReaction   = 5, // Force Field + Cloth + Particles
    CinematicEnhancement  = 6, // Sequencer Compositor + Mask-to-SDF
    Simulation            = 7, // MOD_CLOTH + Mantaflow
    Procedural            = 8, // GN For-Each + Repeat
}
