// Bharat Cinema OS · Roadmap trigger-phrase lock gate.
//
// Falsifies charter rule #2 ("Trigger phrases only. User-supplied
// exact phrases gate transitions") at signature level: any drift in
// any pinned trigger phrase from 09_ROADMAP.md tampers the manifest
// hash + signature.
//
// 14 facts. 2 ungated structural pins. Rest gated on
// RUN_ROADMAP_TRIGGER_LOCK=1.
//
// Reason-trace Ns = "roadmap.trigger.lock".

namespace StackDiscipline.Roadmap;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Roadmap.V1;
using Xunit;

public sealed class RoadmapTriggerLockGate
{
    public const string Ns      = "roadmap.trigger.lock";
    public const string EnvFlag = "RUN_ROADMAP_TRIGGER_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull(Reason("repo-root-not-found"));
        return dir!.FullName;
    }

    // ─── G-RTL-1 (ungated): structural pins ─────────────────────────
    [Fact]
    public void G_RTL_1_pins()
    {
        EnvFlag.Should().Be("RUN_ROADMAP_TRIGGER_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("roadmap.trigger.lock",         Reason("ns-renamed"));
        RoadmapTriggerBinding.SchemaTag .Should().Be("rcos.roadmap.trigger.binding.v1",  Reason("binding-schema-renamed"));
        RoadmapTriggerManifest.SchemaTag.Should().Be("rcos.roadmap.trigger.manifest.v1", Reason("manifest-schema-renamed"));
        RoadmapTriggerManifest.ExpectedBindingCount.Should().Be(11, Reason("binding-count-must-be-11"));
        RoadmapTriggerBinding.PendingSentinel.Should().Be("PENDING", Reason("pending-sentinel-renamed"));
    }

    // ─── G-RTL-2 (ungated): reason-trace ────────────────────────────
    [Fact]
    public void G_RTL_2_reason_trace()
    {
        RoadmapTriggerSigner.NsBinding .Should().Be("rcos.roadmap.trigger.binding",  Reason("binding-ns-renamed"));
        RoadmapTriggerSigner.NsManifest.Should().Be("rcos.roadmap.trigger.manifest", Reason("manifest-ns-renamed"));
        RoadmapTriggerSigner.ReasonBinding ("x").Should().StartWith("rcos.roadmap.trigger.binding|",  Reason("binding-reason-prefix"));
        RoadmapTriggerSigner.ReasonManifest("x").Should().StartWith("rcos.roadmap.trigger.manifest|", Reason("manifest-reason-prefix"));
    }

    // ─── G-RTL-3: binding round-trip ────────────────────────────────
    [Fact]
    public void G_RTL_3_binding_round_trip()
    {
        if (!Active) return;
        var b = RoadmapTriggerSigner.MintBinding(
            roadmapCode: "TEST",
            phaseLabel:  "test phase",
            triggerPhrase: "brother test trigger phrase",
            specified: true,
            D, E, N);
        RoadmapTriggerSigner.VerifyBinding(b, E, N).Should().BeTrue(Reason("binding-verify-failed"));
    }

    // ─── G-RTL-4: honesty contract - specified+pending rejected ────
    [Fact]
    public void G_RTL_4_specified_plus_pending_rejected()
    {
        if (!Active) return;
        var act = () => RoadmapTriggerSigner.MintBinding(
            roadmapCode: "TEST",
            phaseLabel:  "test",
            triggerPhrase: RoadmapTriggerBinding.PendingSentinel,
            specified: true,
            D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*specified-true-with-pending-trigger*",
                        Reason("specified-pending-accepted"));
    }

    // ─── G-RTL-5: honesty contract - unspecified must use PENDING ──
    [Fact]
    public void G_RTL_5_unspecified_must_use_pending()
    {
        if (!Active) return;
        var act = () => RoadmapTriggerSigner.MintBinding(
            roadmapCode: "TEST",
            phaseLabel:  "test",
            triggerPhrase: "some other phrase",
            specified: false,
            D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*specified-false-must-use-pending-sentinel*",
                        Reason("unspecified-with-real-trigger-accepted"));
    }

    // ─── G-RTL-6: canonical manifest mints + verifies ──────────────
    [Fact]
    public void G_RTL_6_canonical_manifest_round_trip()
    {
        if (!Active) return;
        var m = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        m.Bindings.Count.Should().Be(11, Reason("manifest-count-wrong"));
        m.BindingCount.Should().Be(11, Reason("binding-count-field-drift"));
        m.ManifestHashBlake2b.Should().NotBeNullOrWhiteSpace(Reason("hash-empty"));
        m.SignatureHex.Should().NotBeNullOrWhiteSpace(Reason("sig-empty"));
        RoadmapTriggerSigner.VerifyManifest(m, E, N).Should().BeTrue(
            Reason("canonical-manifest-verify-failed"));
    }

    // ─── G-RTL-7: roadmap-code order pinned ─────────────────────────
    [Fact]
    public void G_RTL_7_roadmap_code_order()
    {
        if (!Active) return;
        var m = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        m.Bindings.Select(b => b.RoadmapCode).Should().Equal(
            CanonicalRoadmapTriggerManifest.ExpectedRoadmapCodes,
            Reason("roadmap-code-order-drift"));
    }

    // ─── G-RTL-8: every specified trigger phrase matches charter ───
    [Fact]
    public void G_RTL_8_specified_triggers_match()
    {
        if (!Active) return;
        var m = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        var specified = m.Bindings.Where(b => b.Specified).Select(b => b.TriggerPhrase).ToArray();
        specified.Should().Equal(CanonicalRoadmapTriggerManifest.ExpectedSpecifiedTriggers,
                                 Reason("specified-trigger-drift"));
        specified.Length.Should().Be(8, Reason("specified-count-drift"));
    }

    // ─── G-RTL-9: pending bindings use PENDING sentinel ─────────────
    [Fact]
    public void G_RTL_9_pending_bindings_use_sentinel()
    {
        if (!Active) return;
        var m = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        var pending = m.Bindings.Where(b => !b.Specified).ToArray();
        pending.Length.Should().Be(3, Reason("pending-count-drift"));
        pending.Should().OnlyContain(b => b.TriggerPhrase == RoadmapTriggerBinding.PendingSentinel,
                                     Reason("pending-binding-without-sentinel"));
        pending.Select(b => b.RoadmapCode).Should().BeEquivalentTo(new[] { "A.D", "A.E", "A.F" },
                                                                   Reason("pending-code-set-drift"));
    }

    // ─── G-RTL-10: tamper any trigger phrase -> manifest fails ─────
    [Fact]
    public void G_RTL_10_tamper_breaks_manifest()
    {
        if (!Active) return;
        var m = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        var bindings = m.Bindings.ToArray();
        var first = bindings[0];
        bindings[0] = first with { TriggerPhrase = first.TriggerPhrase + " (tampered)" };
        var tampered = m with { Bindings = bindings };
        RoadmapTriggerSigner.VerifyManifest(tampered, E, N).Should().BeFalse(
            Reason("tamper-not-detected"));
    }

    // ─── G-RTL-11: duplicate roadmap-code rejected at mint ─────────
    [Fact]
    public void G_RTL_11_duplicate_code_rejected()
    {
        if (!Active) return;
        var bindings = Enumerable.Range(1, 11).Select(i =>
            RoadmapTriggerSigner.MintBinding(
                roadmapCode: i == 11 ? "A" : $"R{i}",  // last collides with first
                phaseLabel:  $"p{i}",
                triggerPhrase: $"brother test trigger {i}",
                specified: true,
                D, E, N)).ToList();
        bindings[0] = RoadmapTriggerSigner.MintBinding(
            roadmapCode: "A",
            phaseLabel:  "p0",
            triggerPhrase: "brother test trigger 0",
            specified: true,
            D, E, N);
        var act = () => RoadmapTriggerSigner.MintManifest(bindings, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*duplicate-roadmap-code*",
                        Reason("duplicate-code-accepted"));
    }

    // ─── G-RTL-12: binding-count != 11 rejected ─────────────────────
    [Fact]
    public void G_RTL_12_binding_count_pinned()
    {
        if (!Active) return;
        var bindings = Enumerable.Range(1, 5).Select(i =>
            RoadmapTriggerSigner.MintBinding(
                roadmapCode: $"R{i}",
                phaseLabel:  $"p{i}",
                triggerPhrase: $"brother test trigger {i}",
                specified: true,
                D, E, N)).ToList();
        var act = () => RoadmapTriggerSigner.MintManifest(bindings, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*binding-count-must-be-11:5*",
                        Reason("count-5-accepted"));
    }

    // ─── G-RTL-13: determinism — same keys -> same hash + sig ──────
    [Fact]
    public void G_RTL_13_determinism()
    {
        if (!Active) return;
        var a = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        var b = CanonicalRoadmapTriggerManifest.Mint(D, E, N);
        a.ManifestHashBlake2b.Should().Be(b.ManifestHashBlake2b, Reason("hash-non-deterministic"));
        a.SignatureHex       .Should().Be(b.SignatureHex,        Reason("sig-non-deterministic"));
    }

    // ─── G-RTL-14: every specified trigger appears verbatim in 09_ROADMAP.md ──
    [Fact]
    public void G_RTL_14_roadmap_md_pin_alignment()
    {
        if (!Active) return;
        var path = Path.Combine(RepoRoot(), "BharatCinemaOSAIM", "09_ROADMAP.md");
        File.Exists(path).Should().BeTrue(Reason($"roadmap-md-missing:{path}"));
        var contents = File.ReadAllText(path);
        foreach (var trigger in CanonicalRoadmapTriggerManifest.ExpectedSpecifiedTriggers)
        {
            contents.Contains(trigger, StringComparison.Ordinal).Should().BeTrue(
                Reason($"trigger-not-found-in-roadmap-md:{trigger}"));
        }
    }
}
