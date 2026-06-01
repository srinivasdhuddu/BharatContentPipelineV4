// Bharat Master P0d · src/CinemaOS/Cvs/VfxActivation.cs
//
// Pillar VII Cinematic VFX Substrate typed activation record per
// audit §9.8. Sealed record, primary-ctor only (charter rule #6).
//
// Reason MUST be of the shape "cinema.cvs.<axis>...".

namespace CinemaOS.Cvs;

public sealed record VfxActivation(
    VfxCategory Category,
    string PrimitiveName,
    float Intensity,
    string Reason);
