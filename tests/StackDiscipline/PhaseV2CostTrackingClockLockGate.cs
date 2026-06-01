// Bharat Cinema OS · Phase V.2-B · Orchestrator cost-tracking clock lock gate.
//
// Second migration commit in the Phase V.2 determinism sweep.
// Pilot established the pattern (commit 6c4ffba); this gate locks the
// same pattern applied to:
//
//   src/OrchestratorService/Services/CostTrackingService.cs
//
// Refactor properties pinned here:
//   1. Ctor accepts an optional IDeterministicClock; default = SystemClock
//      (backward-compatible: PipelineDbContext + ILogger params kept in
//      original positions; clock added as third optional param).
//   2. The clock field is held privately and is the SystemClock fallback
//      when null is passed.
//   3. Residue scan: zero direct `DateTime.UtcNow` / `DateTimeOffset.UtcNow`
//      occurrences remain in CostTrackingService.cs.
//
// Env flag = "RUN_PHASE_V2B_COST_TRACKING_CLOCK_LOCK".
// Reason-trace Ns = "phase-v2b.cost-tracking.clock.lock".

namespace StackDiscipline.PhaseV;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Services;
using SharedLibrary.Intelligence.Determinism.V1;
using Xunit;

public sealed class PhaseV2CostTrackingClockLockGate
{
    public const string Ns      = "phase-v2b.cost-tracking.clock.lock";
    public const string EnvFlag = "RUN_PHASE_V2B_COST_TRACKING_CLOCK_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}|{detail}";

    // ─── G-PHV2B-1 : env flag + Ns pinned ──────────────────────────────
    [Fact]
    public void G_PHV2B_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_V2B_COST_TRACKING_CLOCK_LOCK");
        Ns.Should().Be("phase-v2b.cost-tracking.clock.lock");
    }

    // ─── G-PHV2B-2 : ctor accepts optional IDeterministicClock ─────────
    [Fact]
    public void G_PHV2B_2_ctor_accepts_optional_deterministic_clock()
    {
        if (!Active) return;

        var ctors = typeof(CostTrackingService).GetConstructors(
            BindingFlags.Public | BindingFlags.Instance);

        ctors.Should().HaveCount(1, Reason("expected-single-public-ctor"));

        var parameters = ctors[0].GetParameters();
        parameters.Should().HaveCount(3, Reason("expected-ctor-arity=3"));

        parameters[0].ParameterType.FullName.Should().Be(
            "OrchestratorService.Data.PipelineDbContext",
            Reason("first-param-must-stay-PipelineDbContext"));

        parameters[1].ParameterType.Name.Should().Be("ILogger`1",
            Reason("second-param-must-stay-ILogger"));

        parameters[2].ParameterType.Should().Be(typeof(IDeterministicClock),
            Reason("third-param-must-be-IDeterministicClock"));

        parameters[2].HasDefaultValue.Should().BeTrue(
            Reason("clock-param-must-be-optional-for-backward-compat"));

        parameters[2].DefaultValue.Should().BeNull(
            Reason("clock-default-must-be-null-and-resolved-inside-ctor"));
    }

    // ─── G-PHV2B-3 : injected clock held by SUT ────────────────────────
    [Fact]
    public void G_PHV2B_3_injected_clock_is_held_by_sut()
    {
        if (!Active) return;

        var pinned = new DateTimeOffset(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);
        var clock  = new FixedClock(pinned);

        var sut = CreateSut(clock);

        var held = GetClockField().GetValue(sut);
        held.Should().BeSameAs(clock, Reason("injected-clock-not-held"));

        ((IDeterministicClock)held!).UtcNow.Should().Be(pinned,
            Reason("held-clock-does-not-report-pinned-instant"));
    }

    // ─── G-PHV2B-4 : null clock arg -> SystemClock fallback ────────────
    [Fact]
    public void G_PHV2B_4_null_clock_falls_back_to_system_clock()
    {
        if (!Active) return;

        var sut = CreateSut(clock: null);
        var held = GetClockField().GetValue(sut);

        held.Should().BeOfType<SystemClock>(
            Reason("null-arg-must-default-to-SystemClock"));
    }

    // ─── G-PHV2B-5 : residue scan — zero direct UtcNow reads remain ────
    [Fact]
    public void G_PHV2B_5_zero_direct_utcnow_reads_in_pilot_file()
    {
        if (!Active) return;

        var pilotFile = ResolveRepoFile(
            "src/OrchestratorService/Services/CostTrackingService.cs");

        File.Exists(pilotFile).Should().BeTrue(Reason("pilot-file-missing"));

        var offending = File.ReadAllLines(pilotFile)
            .Select((line, i) => (LineNumber: i + 1, Text: line))
            .Where(t => !t.Text.TrimStart().StartsWith("//", StringComparison.Ordinal))
            .Where(t => !t.Text.TrimStart().StartsWith("///", StringComparison.Ordinal))
            .Where(t => t.Text.Contains("DateTime.UtcNow", StringComparison.Ordinal)
                     || t.Text.Contains("DateTimeOffset.UtcNow", StringComparison.Ordinal))
            .ToArray();

        offending.Should().BeEmpty(Reason(
            $"residue|count={offending.Length}|first-line={(offending.Length > 0 ? offending[0].LineNumber : 0)}"));
    }

    // ─── helpers ───────────────────────────────────────────────────────

    private static FieldInfo GetClockField()
    {
        var f = typeof(CostTrackingService).GetField(
            "_clock", BindingFlags.Instance | BindingFlags.NonPublic);
        f.Should().NotBeNull(Reason("private-_clock-field-missing"));
        return f!;
    }

    private static CostTrackingService CreateSut(IDeterministicClock? clock)
    {
        var ctor = typeof(CostTrackingService).GetConstructors().Single();
        var dbType = ctor.GetParameters()[0].ParameterType; // PipelineDbContext

        // Avoid pulling EF InMemory plumbing into StackDiscipline: we
        // never invoke any method on db in this gate (we only inspect
        // the private _clock field).
        var db     = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(dbType);
        var logger = NullLogger<CostTrackingService>.Instance;

        return (CostTrackingService)ctor.Invoke(new[] { db, (object)logger, (object?)clock! });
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
