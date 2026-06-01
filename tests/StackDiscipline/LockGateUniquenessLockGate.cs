// Bharat Cinema OS · Lock-gate EnvFlag / Ns uniqueness lock.
//
// Closes a real hole: when a new StackDiscipline lock-gate class is
// authored by copying an existing one (the established pattern in
// this codebase), a forgotten rename of the `EnvFlag` const or the
// `Ns` const silently couples two unrelated gates onto a single env
// switch / reason-trace namespace. Symptoms:
//   - Toggling one EnvFlag accidentally activates a sibling gate.
//   - Reason-traces from two gates collide in log search.
//   - A single gate failure is misattributed because the
//     reason-trace Ns says "the other family".
// All three are silent inflation modes that vow #4 (brutal honesty)
// exists to prevent.
//
// This gate harvests every `public const string EnvFlag` and
// `public const string Ns` value declared on a class ending in
// "LockGate" within the test assembly, and asserts both sets are
// duplicate-free.
//
// Tolerated set: classes that do NOT declare these constants are
// SKIPPED (not failed) — matching the precedent established by
// AimGatePresenceLockGate when G-AGP-6 was dropped rather than
// inflated. We only police gates that opted into the convention;
// we do not RETROACTIVELY force the convention onto legacy gates.
//
// 4 facts. 1 ungated structural pin + 3 reflection facts gated on
// RUN_LOCKGATE_UNIQUENESS_LOCK=1.
//
// Reason-trace Ns = "lockgate.uniqueness.lock".

namespace StackDiscipline.Meta;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using Xunit;

public sealed class LockGateUniquenessLockGate
{
    public const string Ns      = "lockgate.uniqueness.lock";
    public const string EnvFlag = "RUN_LOCKGATE_UNIQUENESS_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static IEnumerable<Type> LockGateClasses()
    {
        return Assembly.GetExecutingAssembly()
            .GetTypes()
            .Where(t => t.IsClass && t.IsPublic && t.Name.EndsWith("LockGate", StringComparison.Ordinal));
    }

    /// <summary>
    /// Harvests a public const string field by name from a type.
    /// Returns null if the field is missing or non-string.
    /// </summary>
    private static string? HarvestConstString(Type t, string fieldName)
    {
        var f = t.GetField(fieldName, BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
        if (f is null) return null;
        if (!f.IsLiteral || f.FieldType != typeof(string)) return null;
        return (string?)f.GetRawConstantValue();
    }

    // ─── G-LGU-1 (ungated): structural pins ─────────────────────────
    [Fact]
    public void G_LGU_1_pins()
    {
        EnvFlag.Should().Be("RUN_LOCKGATE_UNIQUENESS_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("lockgate.uniqueness.lock",         Reason("ns-renamed"));
    }

    // ─── G-LGU-2: at least N lock-gate classes are discoverable ─────
    //
    // Smoke check: if reflection collapses (e.g. assembly fails to
    // load types), this fact catches the silent breakage rather
    // than letting G-LGU-3/4 vacuously pass with zero observations.
    [Fact]
    public void G_LGU_2_discovery_is_non_empty()
    {
        if (!Active) return;
        var classes = LockGateClasses().ToList();
        classes.Count.Should().BeGreaterThanOrEqualTo(100,
            Reason($"lockgate-discovery-collapsed:count={classes.Count}"));
    }

    // ─── G-LGU-3: EnvFlag values are duplicate-free ─────────────────
    [Fact]
    public void G_LGU_3_env_flag_values_are_unique()
    {
        if (!Active) return;
        var owners = LockGateClasses()
            .Select(t => (Type: t, EnvFlag: HarvestConstString(t, "EnvFlag")))
            .Where(p => p.EnvFlag is not null)
            .ToList();

        var duplicates = owners
            .GroupBy(p => p.EnvFlag!, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key} -> [{string.Join(", ", g.Select(p => p.Type.Name))}]")
            .ToList();

        duplicates.Should().BeEmpty(
            Reason($"env-flag-collision:{string.Join("; ", duplicates)}"));
    }

    // ─── G-LGU-4: Ns values are duplicate-free ──────────────────────
    [Fact]
    public void G_LGU_4_ns_values_are_unique()
    {
        if (!Active) return;
        var owners = LockGateClasses()
            .Select(t => (Type: t, Ns: HarvestConstString(t, "Ns")))
            .Where(p => p.Ns is not null)
            .ToList();

        var duplicates = owners
            .GroupBy(p => p.Ns!, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key} -> [{string.Join(", ", g.Select(p => p.Type.Name))}]")
            .ToList();

        duplicates.Should().BeEmpty(
            Reason($"ns-collision:{string.Join("; ", duplicates)}"));
    }
}
