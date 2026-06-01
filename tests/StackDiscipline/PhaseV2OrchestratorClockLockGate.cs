// Bharat Cinema OS · Phase V.2-A · Orchestrator clock pilot lock gate.
//
// Pilots the determinism-substrate migration for the 174-file Phase V.2
// sweep. Scope is intentionally one bounded service so the pattern is
// proven end-to-end before fan-out:
//
//   src/OrchestratorService/Services/EfRenderSavingsTelemetry.cs
//
// Refactor properties pinned here:
//   1. Ctor accepts an optional IDeterministicClock; default = SystemClock
//      (backward-compatible with existing DI + `new ...(db)` test sites).
//   2. ComputedAtUtc is sourced from the injected clock, NOT from a
//      direct DateTimeOffset.UtcNow read.
//   3. Injecting a FixedClock yields ComputedAtUtc equal to the pinned
//      instant (replay-deterministic).
//   4. Residue scan: zero direct `DateTime.UtcNow` / `DateTimeOffset.UtcNow`
//      occurrences remain in EfRenderSavingsTelemetry.cs (the only place
//      that may read the real wall clock is SystemClock itself).
//
// Env flag = "RUN_PHASE_V2A_ORCHESTRATOR_CLOCK_LOCK".
// Reason-trace Ns = "phase-v2a.orchestrator.clock.lock".

namespace StackDiscipline.PhaseV;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using OrchestratorService.Services;
using SharedLibrary.Intelligence.Determinism.V1;
using Xunit;

public sealed class PhaseV2OrchestratorClockLockGate
{
    public const string Ns      = "phase-v2a.orchestrator.clock.lock";
    public const string EnvFlag = "RUN_PHASE_V2A_ORCHESTRATOR_CLOCK_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}|{detail}";

    // ─── G-PHV2A-1 : env flag + Ns pinned ──────────────────────────────
    [Fact]
    public void G_PHV2A_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_V2A_ORCHESTRATOR_CLOCK_LOCK");
        Ns.Should().Be("phase-v2a.orchestrator.clock.lock");
    }

    // ─── G-PHV2A-2 : ctor accepts optional IDeterministicClock ─────────
    // Backward-compat: parameter is optional so existing `new ...(db)`
    // sites in tests + DI continue to work without source edits.
    [Fact]
    public void G_PHV2A_2_ctor_accepts_optional_deterministic_clock()
    {
        if (!Active) return;

        var ctors = typeof(EfRenderSavingsTelemetry).GetConstructors(
            BindingFlags.Public | BindingFlags.Instance);

        ctors.Should().HaveCount(1, Reason("expected-single-public-ctor"));

        var parameters = ctors[0].GetParameters();
        parameters.Should().HaveCount(2, Reason("expected-ctor-arity=2"));

        parameters[0].ParameterType.FullName.Should().Be("OrchestratorService.Data.PipelineDbContext",
            Reason("first-param-must-stay-PipelineDbContext"));

        parameters[1].ParameterType.Should().Be(typeof(IDeterministicClock),
            Reason("second-param-must-be-IDeterministicClock"));

        parameters[1].HasDefaultValue.Should().BeTrue(
            Reason("clock-param-must-be-optional-for-backward-compat"));

        parameters[1].DefaultValue.Should().BeNull(
            Reason("clock-default-must-be-null-and-resolved-inside-ctor"));
    }

    // ─── G-PHV2A-3 : FixedClock injection is held by SUT (reflection) ──
    // We do not exercise EF here (avoids pulling the InMemory provider
    // into StackDiscipline). The integration suite
    // RenderSavingsTelemetryTests already covers ComputedAtUtc behaviour
    // against a real DbContext; this gate locks the WIRING contract.
    [Fact]
    public void G_PHV2A_3_injected_clock_is_held_by_sut()
    {
        if (!Active) return;

        var pinned = new DateTimeOffset(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);
        var clock  = new FixedClock(pinned);

        var sut = CreateSutWithUninitialisedDb(clock);

        var clockField = typeof(EfRenderSavingsTelemetry).GetField(
            "_clock", BindingFlags.Instance | BindingFlags.NonPublic);
        clockField.Should().NotBeNull(Reason("private-_clock-field-missing"));

        var held = clockField!.GetValue(sut);
        held.Should().BeSameAs(clock, Reason("injected-clock-not-held"));

        ((IDeterministicClock)held!).UtcNow.Should().Be(pinned,
            Reason("held-clock-does-not-report-pinned-instant"));
    }

    // ─── G-PHV2A-4 : null clock arg -> SystemClock fallback held ───────
    [Fact]
    public void G_PHV2A_4_null_clock_falls_back_to_system_clock()
    {
        if (!Active) return;

        var sut = CreateSutWithUninitialisedDb(clock: null);

        var clockField = typeof(EfRenderSavingsTelemetry).GetField(
            "_clock", BindingFlags.Instance | BindingFlags.NonPublic);

        var held = clockField!.GetValue(sut);
        held.Should().BeOfType<SystemClock>(
            Reason("null-arg-must-default-to-SystemClock"));
    }

    // ─── G-PHV2A-5 : residue scan — zero direct UtcNow reads remain ────
    [Fact]
    public void G_PHV2A_5_zero_direct_utcnow_reads_in_pilot_file()
    {
        if (!Active) return;

        var pilotFile = ResolveRepoFile(
            "src/OrchestratorService/Services/EfRenderSavingsTelemetry.cs");

        File.Exists(pilotFile).Should().BeTrue(Reason("pilot-file-missing"));

        var offending = File.ReadAllLines(pilotFile)
            .Select((line, i) => (LineNumber: i + 1, Text: line))
            // strip both `//` and `///` comment lines
            .Where(t => !t.Text.TrimStart().StartsWith("//", StringComparison.Ordinal))
            .Where(t => t.Text.Contains("DateTime.UtcNow", StringComparison.Ordinal)
                     || t.Text.Contains("DateTimeOffset.UtcNow", StringComparison.Ordinal))
            .ToArray();

        offending.Should().BeEmpty(Reason(
            $"residue|count={offending.Length}|first-line={(offending.Length > 0 ? offending[0].LineNumber : 0)}"));
    }

    // Builds an SUT instance without touching EF (we never call any
    // method on the DbContext here; the ctor only stores the reference).
    private static EfRenderSavingsTelemetry CreateSutWithUninitialisedDb(IDeterministicClock? clock)
    {
        var ctor = typeof(EfRenderSavingsTelemetry).GetConstructors().Single();
        // First param type is OrchestratorService.Data.PipelineDbContext;
        // pass an uninitialised instance via FormatterServices to avoid
        // any provider configuration noise.
        var dbType = ctor.GetParameters()[0].ParameterType;
        var db = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(dbType);
        return (EfRenderSavingsTelemetry)ctor.Invoke(new[] { db, (object?)clock! });
    }

    private static string ResolveRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return Path.Combine(dir.FullName, relative);
            dir = dir.Parent;
        }
        return relative;
    }
}
