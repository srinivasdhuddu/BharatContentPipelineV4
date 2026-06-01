// Bharat Cinema OS · N8 · Bharat Acoustic Lattice Lock Gate.
//
// Rung N8. Plan: src/MyBrotherMemory/N8_LOCKED_PLAN_2026_05_24.md.
// Source: AIM §15.BE-5 + TASK_BHARAT_ACOUSTIC_LATTICE.md.
// Env: RUN_N8_LOCK=1. Ns: "n8.bal.lattice.lock".
//
// Tiny 8×8×8 grid, 16 steps, 1 source, 1 listener — fast,
// reproducible, fits inside test budget.

namespace StackDiscipline.N8;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bal.V1.Lattice;
using Xunit;

public sealed class BalLatticeLockGate
{
    public const string Ns      = "n8.bal.lattice.lock";
    public const string EnvFlag = "RUN_N8_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const int    Nx          = 8;
    private const int    Ny          = 8;
    private const int    Nz          = 8;
    private const int    DxMicroM    = 100_000;   // 0.1 m
    private const int    DtMicroSec  = 100;       // 100 µs → C = 0.343
    private const int    CMilli      = 343_000;   // 343 m/s
    private const int    ReflBp      = 5000;      // 50% reflective walls
    private const int    StepCount   = 16;
    private const string ListenerCsv = "7:7:7";
    private const string OccupancyV0 = "0,3,3;1,3,3";    // small wall fragment
    private const string SourcesV0   = "3:3:3:8000";     // one source mid-grid
    private const string SceneNode   = "scene/bal/intro";
    private const long   SeedDefault = 4242L;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static BalGeometry SignedGeometry(string occupancyCsv = OccupancyV0) =>
        BalGeometrySigner.Sign(
            BalGeometrySigner.Assemble(Nx, Ny, Nz, occupancyCsv), D, E, N);

    private static BalSourceList SignedSources(string sourcesCsv = SourcesV0) =>
        BalSourceListSigner.Sign(
            BalSourceListSigner.Assemble(Nx, Ny, Nz, sourcesCsv), D, E, N);

    private static BalGridParams SignedGrid() =>
        BalGridParamsSigner.Sign(
            BalGridParamsSigner.Assemble(
                Nx, Ny, Nz, DxMicroM, DtMicroSec, CMilli,
                ReflBp, StepCount, ListenerCsv),
            D, E, N);

    private static BalFieldBundle SolveAndSign(
        BalGeometry g, BalSourceList s, BalGridParams gp, long seed = SeedDefault) =>
        BalFieldBundleSigner.Sign(BalSolver.Solve(g, s, gp, SceneNode, seed), D, E, N);

    // ─── G-N8-1 : pins ────────────────────────────────────────────────
    [Fact(DisplayName = "G-N8-1 namespaces + schema tags + family-audit pinned")]
    public void G_N8_1_pins()
    {
        EnvFlag.Should().Be("RUN_N8_LOCK");
        Ns.Should().Be("n8.bal.lattice.lock");

        BalGeometry.SchemaTag.Should().Be("cinema.bal.geometry.v1");
        BalSourceList.SchemaTag.Should().Be("cinema.bal.sources.v1");
        BalGridParams.SchemaTag.Should().Be("cinema.bal.grid.v1");
        BalFieldBundle.SchemaTag.Should().Be("cinema.bal.field.v1");

        BalGeometrySigner.Ns.Should().Be("cinema.bal.geometry");
        BalSourceListSigner.Ns.Should().Be("cinema.bal.sources");
        BalGridParamsSigner.Ns.Should().Be("cinema.bal.grid");
        BalFieldBundleSigner.Ns.Should().Be("cinema.bal.field");
        BalSolver.Ns.Should().Be("cinema.bal");
        BalLatticeGate.Ns.Should().Be("cinema.bal.lattice.gate");
        BalLatticeGate.FamilyNs.Should().Be("cinema.bal");
        BalLatticeGate.AuditDetail.Should().Be("lattice-violation");
    }

    // ─── G-N8-2 : Geometry roundtrip ──────────────────────────────────
    [Fact(DisplayName = "G-N8-2 BalGeometrySigner sign+verify roundtrip green")]
    public void G_N8_2_geometry_roundtrip()
    {
        if (!Active) return;
        var g = SignedGeometry();
        g.GeometryHashBlake2b.Should().NotBeNullOrEmpty();
        BalGeometrySigner.Verify(g, E, N).Should().BeTrue($"{Ns}|geometry-verify-failed");
    }

    // ─── G-N8-3 : Sources roundtrip ───────────────────────────────────
    [Fact(DisplayName = "G-N8-3 BalSourceListSigner sign+verify roundtrip green")]
    public void G_N8_3_sources_roundtrip()
    {
        if (!Active) return;
        var s = SignedSources();
        s.SourcesHashBlake2b.Should().NotBeNullOrEmpty();
        BalSourceListSigner.Verify(s, E, N).Should().BeTrue($"{Ns}|sources-verify-failed");
    }

    // ─── G-N8-4 : Grid roundtrip + Courant stability refusal ──────────
    [Fact(DisplayName = "G-N8-4 BalGridParamsSigner roundtrip + courant refusal fires")]
    public void G_N8_4_grid_roundtrip_and_courant()
    {
        if (!Active) return;
        var g = SignedGrid();
        BalGridParamsSigner.Verify(g, E, N).Should().BeTrue($"{Ns}|grid-verify-failed");

        // Pick dx so small that (c·dt/dx)² > 1/3 → must refuse.
        // c=343, dt=100µs, dx=10µm → C = 3430 → unstable.
        FluentActions.Invoking(() =>
            BalGridParamsSigner.Assemble(
                Nx, Ny, Nz, dxMicroMetre: 10000, DtMicroSec, CMilli,
                ReflBp, StepCount, ListenerCsv))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bal.grid|courant-unstable");
    }

    // ─── G-N8-5 : Field bundle roundtrip (hand-built) ─────────────────
    [Fact(DisplayName = "G-N8-5 BalFieldBundleSigner roundtrip on a hand-built bundle")]
    public void G_N8_5_bundle_roundtrip()
    {
        if (!Active) return;
        var b = BalFieldBundleSigner.Sign(
            BalFieldBundleSigner.Assemble(
                sceneNodeId:               SceneNode,
                geometryHashBlake2b:       "AA",
                sourcesHashBlake2b:        "BB",
                gridHashBlake2b:           "CC",
                seed:                      1L,
                stepCount:                 16,
                sampleCount:               16,
                listenerOutputHashBlake2b: "DD"),
            D, E, N);
        BalFieldBundleSigner.Verify(b, E, N).Should().BeTrue($"{Ns}|bundle-verify-failed");
    }

    // ─── G-N8-6 : Solve binds inputs ──────────────────────────────────
    [Fact(DisplayName = "G-N8-6 Solve produces verifiable bundle byte-bound to inputs")]
    public void G_N8_6_solve_binds()
    {
        if (!Active) return;
        var g = SignedGeometry();
        var s = SignedSources();
        var p = SignedGrid();
        var b = SolveAndSign(g, s, p);

        b.GeometryHashBlake2b.Should().Be(g.GeometryHashBlake2b);
        b.SourcesHashBlake2b.Should().Be(s.SourcesHashBlake2b);
        b.GridHashBlake2b.Should().Be(p.GridHashBlake2b);
        b.StepCount.Should().Be(p.StepCount);
        b.SampleCount.Should().Be(p.StepCount * 1);  // 1 listener
        b.SceneNodeId.Should().Be(SceneNode);
        b.Seed.Should().Be(SeedDefault);
        BalFieldBundleSigner.Verify(b, E, N).Should().BeTrue($"{Ns}|bundle-sig-failed");
    }

    // ─── G-N8-7 : Determinism (G-BAL1) ────────────────────────────────
    [Fact(DisplayName = "G-N8-7 Determinism: identical hashes across two solves")]
    public void G_N8_7_determinism()
    {
        if (!Active) return;
        var g = SignedGeometry();
        var s = SignedSources();
        var p = SignedGrid();
        var a = SolveAndSign(g, s, p);
        var b = SolveAndSign(g, s, p);
        a.ListenerOutputHashBlake2b.Should().Be(b.ListenerOutputHashBlake2b, $"{Ns}|listener-output-non-deterministic");
        a.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    // ─── G-N8-8 : Seed counterfactual ─────────────────────────────────
    [Fact(DisplayName = "G-N8-8 Counterfactual: flipping seed changes ListenerOutputHash")]
    public void G_N8_8_seed_counterfactual()
    {
        if (!Active) return;
        var g = SignedGeometry();
        var s = SignedSources();
        var p = SignedGrid();
        var a = SolveAndSign(g, s, p, seed: 100);
        var b = SolveAndSign(g, s, p, seed: 200);
        a.ListenerOutputHashBlake2b.Should().NotBe(b.ListenerOutputHashBlake2b, $"{Ns}|seed-not-affecting-output");
    }

    // ─── G-N8-9 : Geometry counterfactual (G-BAL2) ────────────────────
    [Fact(DisplayName = "G-N8-9 Counterfactual: adding obstacle cell changes ListenerOutputHash")]
    public void G_N8_9_geometry_counterfactual()
    {
        if (!Active) return;
        var s = SignedSources();
        var p = SignedGrid();
        var g1 = SignedGeometry("0,3,3;1,3,3");
        var g2 = SignedGeometry("0,3,3;1,3,3;2,3,3");
        var a = SolveAndSign(g1, s, p);
        var b = SolveAndSign(g2, s, p);
        a.ListenerOutputHashBlake2b.Should().NotBe(b.ListenerOutputHashBlake2b, $"{Ns}|geometry-not-affecting-output");
    }

    // ─── G-N8-10 : Gate refuses tampered sources ──────────────────────
    [Fact(DisplayName = "G-N8-10 Gate REFUSES tampered sources ('lattice-violation')")]
    public void G_N8_10_gate_refuses_tampered_sources()
    {
        if (!Active) return;
        var g = SignedGeometry();
        var p = SignedGrid();
        var sOrig = SignedSources("3:3:3:8000");
        var b = SolveAndSign(g, sOrig, p);
        var sTampered = SignedSources("4:3:3:8000");
        FluentActions.Invoking(() => BalLatticeGate.Validate(g, sTampered, p, b, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bal|lattice-violation");
    }

    // ─── G-N8-11 : Gate refuses non-reproducing listener hash ─────────
    [Fact(DisplayName = "G-N8-11 Gate REFUSES bundle whose ListenerOutputHash does not reproduce")]
    public void G_N8_11_gate_refuses_non_reproducing_output()
    {
        if (!Active) return;
        var g = SignedGeometry();
        var s = SignedSources();
        var p = SignedGrid();
        var b = SolveAndSign(g, s, p);
        var fake = new string('A', 64);
        var mutated = BalFieldBundleSigner.Sign(b with { ListenerOutputHashBlake2b = fake }, D, E, N);
        BalFieldBundleSigner.Verify(mutated, E, N).Should().BeTrue($"{Ns}|fixture-resign-failed");
        FluentActions.Invoking(() => BalLatticeGate.Validate(g, s, p, mutated, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bal|lattice-violation");
    }

    // ─── G-N8-12 : Charter Rule 13 surveillance ───────────────────────
    [Fact(DisplayName = "G-N8-12 Public surfaces contain no pixel/video/frame substrings")]
    public void G_N8_12_charter_rule_13()
    {
        var surfaces = new[]
        {
            typeof(BalGeometry),
            typeof(BalSourceList),
            typeof(BalGridParams),
            typeof(BalFieldBundle),
        };
        foreach (var ty in surfaces)
        {
            foreach (var p in ty.GetProperties())
            {
                var name = p.Name.ToLowerInvariant();
                name.Should().NotContain("pixel", $"{Ns}|forbidden-pixel-on-{ty.Name}.{p.Name}");
                name.Should().NotContain("video", $"{Ns}|forbidden-video-on-{ty.Name}.{p.Name}");
                name.Should().NotContain("frame", $"{Ns}|forbidden-frame-on-{ty.Name}.{p.Name}");
            }
        }
    }
}
