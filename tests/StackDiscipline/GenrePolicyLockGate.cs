// Bharat Cinema OS · Tier 4.1 · Genre Policies lock gate. 14 facts.

namespace StackDiscipline.Tier41GenrePolicyLock;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using Xunit;

public sealed class GenrePolicyLockGate
{
    public const string Ns      = "cinema.taxonomy.genre.lock";
    public const string EnvFlag = "RUN_GENRE_POLICY_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static GenrePolicy Pol(GenreId g, double theta, params (EmotionFieldId r, double w)[] biases) =>
        new(g, (int)g,
            biases.Select(b => new RasaBias(b.r, (int)b.r, b.w)).ToList(),
            theta);

    private static GenrePolicy UniformPolicy(GenreId g, double theta = 0.5)
    {
        var rasas = (EmotionFieldId[])Enum.GetValues(typeof(EmotionFieldId));
        var w     = 1.0 / rasas.Length;
        return Pol(g, theta, rasas.Select(r => (r, w)).ToArray());
    }

    private static IReadOnlyList<GenrePolicy> BuildAll12()
    {
        var list = new List<GenrePolicy>();
        foreach (GenreId g in Enum.GetValues(typeof(GenreId)))
            list.Add(UniformPolicy(g));
        return list;
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_GEN_1_schema_tags_pinned()
    {
        RasaBias            .SchemaTag.Should().Be("cinema.taxonomy.genre.rasa-bias.v1", Reason("bias-schema-drift"));
        GenrePolicy         .SchemaTag.Should().Be("cinema.taxonomy.genre.policy.v1",    Reason("policy-schema-drift"));
        GenrePolicyManifest .SchemaTag.Should().Be("cinema.taxonomy.genre.manifest.v1",  Reason("manifest-schema-drift"));
    }

    [Fact]
    public void G_GEN_2_canon_invariants_pinned()
    {
        GenrePolicyManifest.GenreCount    .Should().Be(12,   Reason("genre-count-drift"));
        GenrePolicy.L1NormTolerance       .Should().Be(1e-6, Reason("tolerance-drift"));
        GenrePolicy.ThetaMin              .Should().Be(0.0,  Reason("theta-min"));
        GenrePolicy.ThetaMax              .Should().Be(1.0,  Reason("theta-max"));
        ((int)GenreId.Mythology) .Should().Be(1,  Reason("mythology-ordinal"));
        ((int)GenreId.Historical).Should().Be(10, Reason("historical-ordinal"));
        ((int)GenreId.Folktale)  .Should().Be(12, Reason("folktale-ordinal"));
    }

    [Fact]
    public void G_GEN_3_namespaces_pinned()
    {
        GenrePolicyEvaluator      .Ns.Should().Be("cinema.taxonomy.genre.evaluator", Reason("eval-ns"));
        GenrePolicyManifestSigner .Ns.Should().Be("cinema.taxonomy.genre.manifest",  Reason("mfst-ns"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_GEN_4_manifest_mint_verify_full_12()
    {
        if (!Active) return;
        var m = GenrePolicyManifestSigner.Mint(BuildAll12(), D, E, N);
        GenrePolicyManifestSigner.Verify(m, E, N).Should().BeTrue(Reason("manifest-verify-rejected"));
        m.ContentIdBlake2b.Length.Should().Be(64, Reason("cid-length"));
    }

    [Fact]
    public void G_GEN_5_resolve_returns_matching_policy()
    {
        if (!Active) return;
        var m = GenrePolicyManifestSigner.Mint(BuildAll12(), D, E, N);
        var p = GenrePolicyEvaluator.Resolve(m, GenreId.Historical);
        p.Genre.Should().Be(GenreId.Historical, Reason("resolve-mismatch"));
        p.GenreOrdinal.Should().Be(10, Reason("ordinal-mismatch"));
    }

    [Fact]
    public void G_GEN_6_manifest_count_below_12_throws()
    {
        if (!Active) return;
        var partial = BuildAll12().Take(11).ToList();
        Action act = () => GenrePolicyManifestSigner.Mint(partial, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("partial-manifest-accepted"));
    }

    [Fact]
    public void G_GEN_7_rasa_bias_not_l1_normalised_throws()
    {
        if (!Active) return;
        var bad = Pol(GenreId.Mythology, 0.5,
            (EmotionFieldId.Bhaya, 0.4),
            (EmotionFieldId.Karuna, 0.4));  // sums to 0.8, not 1.0
        Action act = () => GenrePolicyEvaluator.ValidatePolicy(bad);
        act.Should().Throw<InvalidOperationException>(Reason("bad-l1-accepted"));
    }

    [Fact]
    public void G_GEN_8_rasa_weight_out_of_range_throws()
    {
        if (!Active) return;
        var bad = Pol(GenreId.Mythology, 0.5,
            (EmotionFieldId.Bhaya, 1.5),
            (EmotionFieldId.Karuna, -0.5));  // sums to 1.0 but individual weights out of range
        Action act = () => GenrePolicyEvaluator.ValidatePolicy(bad);
        act.Should().Throw<InvalidOperationException>(Reason("out-of-range-weight-accepted"));
    }

    [Fact]
    public void G_GEN_9_theta_out_of_range_throws()
    {
        if (!Active) return;
        var bad = Pol(GenreId.Mythology, 1.5, (EmotionFieldId.Bhaya, 1.0));
        Action act = () => GenrePolicyEvaluator.ValidatePolicy(bad);
        act.Should().Throw<InvalidOperationException>(Reason("theta-out-of-range-accepted"));
    }

    [Fact]
    public void G_GEN_10_duplicate_rasa_throws()
    {
        if (!Active) return;
        var bad = Pol(GenreId.Mythology, 0.5,
            (EmotionFieldId.Bhaya, 0.5),
            (EmotionFieldId.Bhaya, 0.5));
        Action act = () => GenrePolicyEvaluator.ValidatePolicy(bad);
        act.Should().Throw<InvalidOperationException>(Reason("duplicate-rasa-accepted"));
    }

    [Fact]
    public void G_GEN_11_unknown_genre_lookup_throws()
    {
        if (!Active) return;
        // Build manifest missing one genre.
        var policies = BuildAll12().Where(p => p.Genre != GenreId.Folktale).ToList();
        Action act = () => GenrePolicyManifestSigner.Mint(policies, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("partial-manifest-accepted"));
    }

    [Fact]
    public void G_GEN_12_tampered_manifest_fails_verify()
    {
        if (!Active) return;
        var m = GenrePolicyManifestSigner.Mint(BuildAll12(), D, E, N);
        var bad = m with
        {
            Policies = m.Policies.Select(p =>
                p.Genre == GenreId.Historical ? p with { ThetaLeaveCeiling = 0.99 } : p).ToList(),
        };
        GenrePolicyManifestSigner.Verify(bad, E, N).Should().BeFalse(Reason("tampered-accepted"));
    }

    [Fact]
    public void G_GEN_13_ordinals_match_enum_values_for_all_12()
    {
        if (!Active) return;
        var m = GenrePolicyManifestSigner.Mint(BuildAll12(), D, E, N);
        foreach (var p in m.Policies)
            p.GenreOrdinal.Should().Be((int)p.Genre, Reason($"ordinal-drift|{p.Genre}"));
    }

    [Fact]
    public void G_GEN_14_strictly_ascending_policy_order_enforced()
    {
        if (!Active) return;
        // Reverse insertion order — should still be re-sorted into ascending? No — we require strict-ascending input.
        var reversed = BuildAll12().Reverse().ToList();
        Action act = () => GenrePolicyManifestSigner.Mint(reversed, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("reverse-order-accepted"));
    }
}
