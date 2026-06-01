// Bharat Cinema OS — INTEL.7 — IntelSeedData.
//
// N18 Phase U Wave U.3: this file is now a story-agnostic facade.
// All pilot literals have been migrated to
// `Stories/T7KrishnaArjunaSeed.cs` and are loaded through the
// universal `IIntelSeedFactory` contract. The static accessors
// kept here preserve the pre-U.3 call surface for INTEL.8 / S07 /
// S08 harness scenarios — they delegate to `Default.Create()` which
// is pre-wired to the pilot factory for backward compatibility.
//
// To activate a different story's seed (for a non-pilot universe
// under U.6+), set `IntelSeedData.Default` to the new factory
// before invoking the harness. The hook is intentionally settable:
// the U.4 / U.5 signed registries will perform the substitution at
// composition root.
//
// Determinism contract (INTEL.7 + S07): same outputs every call on
// the same build. Because the default factory is the pilot, U.3
// does not move the harness golden snapshot.
//
// Reason-trace Ns: cinema.intel.seed.facade.

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;
using SharedLibrary.Intelligence.Seed.Stories;

namespace SharedLibrary.Intelligence.Seed;

/// <summary>
/// Story-agnostic facade over <see cref="IIntelSeedFactory"/>. The
/// active factory determines which story's identities / scenes /
/// asset graph the harness scenarios see.
/// </summary>
public static class IntelSeedData
{
    private static IIntelSeedFactory _factory = new T7KrishnaArjunaSeedFactory();

    /// <summary>
    /// The active seed factory. Defaults to the pilot factory for
    /// backward compatibility with INTEL.7 harness scenarios
    /// written before U.3. Composition roots may swap this for a
    /// different signed factory.
    /// </summary>
    public static IIntelSeedFactory Default
    {
        get => _factory;
        set => _factory = value ?? throw new ArgumentNullException(nameof(value));
    }

    private static IIntelSeed Active => _factory.Create();

    public static Guid SampleJobId => Active.SampleJobId;

    public static IReadOnlyList<CharacterIdentity> Identities => Active.Identities;

    public static IReadOnlyList<SceneIntel> Scenes => Active.Scenes;

    public static AssetPriorityGraph BuildAssetGraph() => Active.BuildAssetGraph();

    public static IReadOnlyList<DecisionTrainingExample> ColdStartTrainingExamples()
        => Active.ColdStartTrainingExamples();

    public static IReadOnlyList<LabFeedbackEvent> LabFeedbackEvents()
        => Active.LabFeedbackEvents();

    /// <summary>
    /// Deterministic 384-d unit-norm pseudo-CLIP embedding helper.
    /// Same <paramref name="seed"/> always returns the same vector;
    /// different seeds collide in cosine at &lt; 0.10 (verified by
    /// `IntelArtefactsLintTests`). Kept on the facade because it is
    /// pure math and is consumed by every seed factory.
    /// </summary>
    public static float[] SyntheticEmbedding(int seed, int dim)
    {
        var rnd = new Random(seed);
        var v = new float[dim];
        double norm = 0;
        for (int i = 0; i < dim; i++) { v[i] = (float)(rnd.NextDouble() - 0.5); norm += v[i] * v[i]; }
        var inv = 1.0 / Math.Sqrt(norm);
        for (int i = 0; i < dim; i++) v[i] = (float)(v[i] * inv);
        return v;
    }
}
