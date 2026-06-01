// Bharat Cinema OS - SceneComposer §3.3b.
//
// Composer input. References the upstream UpcPerformancePlanReceipt
// by hash only (no transitive type coupling), the §3.3a env
// archetype, the §3.2 material binding hash, the per-shot blocking
// (already laid out by the beat planner), the focal role for camera
// attention, and an integer attention intensity 0..100 from
// CinematicAttentionDeriver. The composer is pure-static and
// stateless — these inputs are the only knobs it consults.
//
// Reason-trace Ns = "rcos.scene".

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record SceneInput(
    string PlanHashBlake2b,
    string ShotId,
    EnvironmentArchetypeId Environment,
    string MaterialBindingHashBlake2b,
    IReadOnlyList<SceneBlocking> Blocking,
    string FocalRole,
    int AttentionIntensity,
    int PropSeed,
    string CreatedUtcIso);
