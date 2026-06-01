// Bharat Cinema OS · N15 sub-step N15.7 · DwLockGate.
//
// 12 facts G-N15-1..G-N15-12. Env RUN_N15_LOCK=1.
// RSA D=2753, E=17, N=3233. Family audit
// cinema.dw|determinism-drift.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Dw.V1.Log;
using Xunit;

namespace StackDiscipline.N15;

public sealed class DwLockGate
{
    private const string EnvFlag = "RUN_N15_LOCK";
    private const string Ns      = "n15.dw.log.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ---- helpers --------------------------------------------------------

    private static DwMerkleEntry SignedEntry(
        string kernelName,
        string inputCanonical,
        string outputCanonical,
        long   seed,
        long   logicalTimestamp,
        string prevEntryHashBlake2b)
    {
        var raw = DwKernelInterceptor.BuildEntry(
            kernelName:           kernelName,
            kernelVersion:        "v1",
            inputCanonical:       inputCanonical,
            outputCanonical:      outputCanonical,
            seed:                 seed,
            logicalTimestamp:     logicalTimestamp,
            prevEntryHashBlake2b: prevEntryHashBlake2b);
        return DwMerkleEntrySigner.Sign(raw, D, E, N);
    }

    private static DwAppendOnlyLog ThreeEntryLog()
    {
        var log = new DwAppendOnlyLog();
        var e0  = SignedEntry("ras", "in-0", "out-0", 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
        log.Append(e0);
        var e1  = SignedEntry("bpf", "in-1", "out-1", 2L, 2L, e0.EntryHashBlake2b);
        log.Append(e1);
        var e2  = SignedEntry("cas", "in-2", "out-2", 3L, 3L, e1.EntryHashBlake2b);
        log.Append(e2);
        return log;
    }

    // Deterministic kernel oracle: echoes the canonical output for the
    // exact (kernelName, kernelVersion, inputHash) triple a 3-entry log
    // was built from.
    private static Func<string, string, string, string> KernelOfDeterministic()
    {
        var inHash0 = DwKernelInterceptor.CanonicalHashHex("in-0");
        var inHash1 = DwKernelInterceptor.CanonicalHashHex("in-1");
        var inHash2 = DwKernelInterceptor.CanonicalHashHex("in-2");
        return (name, version, inputHash) =>
        {
            if (string.Equals(inputHash, inHash0, StringComparison.OrdinalIgnoreCase)) return "out-0";
            if (string.Equals(inputHash, inHash1, StringComparison.OrdinalIgnoreCase)) return "out-1";
            if (string.Equals(inputHash, inHash2, StringComparison.OrdinalIgnoreCase)) return "out-2";
            return "unknown";
        };
    }

    // Drift on the 3rd entry: returns "drift" instead of "out-2".
    private static Func<string, string, string, string> KernelOfDriftAt2()
    {
        var inHash0 = DwKernelInterceptor.CanonicalHashHex("in-0");
        var inHash1 = DwKernelInterceptor.CanonicalHashHex("in-1");
        return (name, version, inputHash) =>
        {
            if (string.Equals(inputHash, inHash0, StringComparison.OrdinalIgnoreCase)) return "out-0";
            if (string.Equals(inputHash, inHash1, StringComparison.OrdinalIgnoreCase)) return "out-1";
            return "drift";
        };
    }

    // ---- G-N15-1 (ungated) pins ----------------------------------------

    [Fact]
    public void G_N15_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N15_LOCK");
        Ns.Should().Be("n15.dw.log.lock");
        DwMerkleEntry.SchemaTag.Should().Be("cinema.dw.entry.v1");
        DwDriftRefusal.SchemaTag.Should().Be("cinema.dw.drift.v1");
        DwMerkleEntrySigner.Ns.Should().Be("cinema.dw.entry");
        DwDriftRefusalSigner.Ns.Should().Be("cinema.dw.drift");
        DwAppendOnlyLog.Ns.Should().Be("cinema.dw.log");
        DwKernelInterceptor.Ns.Should().Be("cinema.dw.interceptor");
        DwDriftDetector.Ns.Should().Be("cinema.dw.detector");
        DwGate.Ns.Should().Be("cinema.dw.gate");
        DwGate.FamilyNs.Should().Be("cinema.dw");
        DwGate.AuditDetail.Should().Be("determinism-drift");
        DwAppendOnlyLog.GenesisPrevHash.Should().Be(new string('0', 64));
    }

    // ---- G-N15-2 entry roundtrip ---------------------------------------

    [Fact]
    public void G_N15_2_merkle_entry_roundtrip()
    {
        if (!Active) return;
        var e = SignedEntry("ras", "in-0", "out-0", 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
        DwMerkleEntrySigner.Verify(e, E, N).Should().BeTrue();
        e.EntryHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N15-3 drift refusal roundtrip --------------------------------

    [Fact]
    public void G_N15_3_drift_refusal_roundtrip()
    {
        if (!Active) return;
        var raw = DwDriftRefusalSigner.Assemble(
            kernelName:                         "ras",
            expectedOutputCanonicalHashBlake2b: new string('A', 64),
            observedOutputCanonicalHashBlake2b: new string('B', 64),
            logicalTimestamp:                   3L);
        var signed = DwDriftRefusalSigner.Sign(raw, D, E, N);
        DwDriftRefusalSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N15-4 append-only log: 3 chained entries --------------------

    [Fact]
    public void G_N15_4_append_only_log_three_chained_entries()
    {
        if (!Active) return;
        var log = ThreeEntryLog();
        log.Count.Should().Be(3);
        log.VerifyChain(E, N).Should().BeTrue();
    }

    // ---- G-N15-5 G-DW1 append-only invariant ---------------------------

    [Fact]
    public void G_N15_5_dw1_append_only_invariant()
    {
        if (!Active) return;
        var log     = ThreeEntryLog();
        var entries = log.Entries;
        // Tamper entry[1].KernelName WITHOUT re-signing.
        var mutated = entries[1] with { KernelName = "tampered" };
        var bad     = new List<DwMerkleEntry> { entries[0], mutated, entries[2] };

        DwAppendOnlyLog.VerifyEntriesChain(bad, E, N).Should().BeFalse();
    }

    // ---- G-N15-6 Append refuses non-monotonic timestamp ----------------

    [Fact]
    public void G_N15_6_append_refuses_non_monotonic_timestamp()
    {
        if (!Active) return;
        var log = new DwAppendOnlyLog();
        var e0  = SignedEntry("ras", "in-0", "out-0", 1L, 5L, DwAppendOnlyLog.GenesisPrevHash);
        log.Append(e0);

        var e1Bad = SignedEntry("bpf", "in-1", "out-1", 2L, 5L, e0.EntryHashBlake2b);
        Action act = () => log.Append(e1Bad);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.dw.log|logical-timestamp-non-monotonic");
    }

    // ---- G-N15-7 Append refuses prev-hash mismatch ---------------------

    [Fact]
    public void G_N15_7_append_refuses_prev_hash_mismatch()
    {
        if (!Active) return;
        var log = new DwAppendOnlyLog();
        var e0  = SignedEntry("ras", "in-0", "out-0", 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
        log.Append(e0);

        var bogus = new string('F', 64);
        var e1Bad = SignedEntry("bpf", "in-1", "out-1", 2L, 2L, bogus);
        Action act = () => log.Append(e1Bad);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.dw.log|prev-entry-hash-mismatch");
    }

    // ---- G-N15-8 G-DW2 drift detector ----------------------------------

    [Fact]
    public void G_N15_8_dw2_drift_detector()
    {
        if (!Active) return;
        var log = ThreeEntryLog();

        var (noDrift, noRefusal) = DwDriftDetector.Replay(log.Entries, KernelOfDeterministic());
        noDrift.Should().BeFalse();
        noRefusal.Should().BeNull();

        var (isDrift, unsigned) = DwDriftDetector.Replay(log.Entries, KernelOfDriftAt2());
        isDrift.Should().BeTrue();
        unsigned.Should().NotBeNull();
        unsigned!.KernelName.Should().Be("cas");
        unsigned !.LogicalTimestamp.Should().Be(3L);
        unsigned !.ExpectedOutputCanonicalHashBlake2b
            .Should().Be(log.Entries[2].OutputCanonicalHashBlake2b);
        unsigned !.ObservedOutputCanonicalHashBlake2b
            .Should().NotBe(unsigned !.ExpectedOutputCanonicalHashBlake2b);

        var signed = DwDriftRefusalSigner.Sign(unsigned !, D, E, N);
        DwDriftRefusalSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N15-9 G-DW3 coverage witness --------------------------------

    [Fact]
    public void G_N15_9_dw3_coverage_witness_four_kernels()
    {
        if (!Active) return;
        var log = new DwAppendOnlyLog();
        var e0  = SignedEntry("bpf", "in-bpf", "out-bpf", 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
        log.Append(e0);
        var e1  = SignedEntry("ras", "in-ras", "out-ras", 2L, 2L, e0.EntryHashBlake2b);
        log.Append(e1);
        var e2  = SignedEntry("cas", "in-cas", "out-cas", 3L, 3L, e1.EntryHashBlake2b);
        log.Append(e2);
        var e3  = SignedEntry("trg", "in-trg", "out-trg", 4L, 4L, e2.EntryHashBlake2b);
        log.Append(e3);

        log.VerifyChain(E, N).Should().BeTrue();

        var distinctKernels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in log.Entries) distinctKernels.Add(entry.KernelName);
        distinctKernels.Count.Should().Be(4);
        distinctKernels.Should().Contain(new[] { "bpf", "ras", "cas", "trg" });
    }

    // ---- G-N15-10 entry refusals ---------------------------------------

    [Fact]
    public void G_N15_10_entry_refusals()
    {
        if (!Active) return;
        var hex = new string('A', 64);
        Action a1 = () => DwMerkleEntrySigner.Assemble("",  "v1", hex, hex, 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
        Action a2 = () => DwMerkleEntrySigner.Assemble("k", "",   hex, hex, 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
        Action a3 = () => DwMerkleEntrySigner.Assemble("k", "v1", "",  hex, 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
        Action a4 = () => DwMerkleEntrySigner.Assemble("k", "v1", hex, "",  1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
        Action a5 = () => DwMerkleEntrySigner.Assemble("k", "v1", hex, hex, 1L, -1L, DwAppendOnlyLog.GenesisPrevHash);
        a1.Should().Throw<InvalidOperationException>().WithMessage("cinema.dw.entry|kernel-name-empty");
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.dw.entry|kernel-version-empty");
        a3.Should().Throw<InvalidOperationException>().WithMessage("cinema.dw.entry|input-canonical-hash-empty");
        a4.Should().Throw<InvalidOperationException>().WithMessage("cinema.dw.entry|output-canonical-hash-empty");
        a5.Should().Throw<InvalidOperationException>().WithMessage("cinema.dw.entry|logical-timestamp-negative");
    }

    // ---- G-N15-11 gate refuses tampered log ----------------------------

    [Fact]
    public void G_N15_11_gate_refuses_tampered_log()
    {
        if (!Active) return;
        var log     = ThreeEntryLog();
        var entries = log.Entries;
        // Tamper entry[1].KernelName WITHOUT re-signing → sig fails AND
        // EntryHash binding breaks ⇒ Gate refuses.
        var mutated = entries[1] with { KernelName = "tampered" };
        var bad     = new List<DwMerkleEntry> { entries[0], mutated, entries[2] };

        Action act = () => DwGate.ValidateEntries(bad, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.dw|determinism-drift");
    }

    // ---- G-N15-12 (ungated) Charter Rule 13 ----------------------------

    [Fact]
    public void G_N15_12_charter_rule_13_no_forbidden_substrings()
    {
        var types = new[] { typeof(DwMerkleEntry), typeof(DwDriftRefusal) };
        foreach (var t in types)
        foreach (var prop in t.GetProperties())
        {
            var name = prop.Name.ToLowerInvariant();
            name.Should().NotContain("pixel", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("video", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("frame", $"on {t.Name}.{prop.Name}");
        }
    }

    // ---- G-N15-13 disk-backed JSONL persistence (Tier 1.2 lift) --------

    [Fact]
    public void G_N15_13_disk_backed_log_round_trips()
    {
        if (!Active) return;
        var path = Path.Combine(
            Path.GetTempPath(),
            $"dw-log-{Guid.NewGuid():N}.jsonl");
        try
        {
            using (var log = new DwAppendOnlyLog(path))
            {
                var e0 = SignedEntry("ras", "in-0", "out-0", 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
                log.Append(e0);
                var e1 = SignedEntry("bpf", "in-1", "out-1", 2L, 2L, e0.EntryHashBlake2b);
                log.Append(e1);
            }
            File.Exists(path).Should().BeTrue();
            File.ReadAllLines(path).Length.Should().Be(2);
            using var replay = DwAppendOnlyLog.LoadFromFile(path, E, N);
            replay.Count.Should().Be(2);
            replay.VerifyChain(E, N).Should().BeTrue();
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    // ---- G-N15-14 disk-backed log appends survive across instances -----

    [Fact]
    public void G_N15_14_disk_backed_log_resumes_chain_after_reopen()
    {
        if (!Active) return;
        var path = Path.Combine(
            Path.GetTempPath(),
            $"dw-log-{Guid.NewGuid():N}.jsonl");
        try
        {
            DwMerkleEntry e1;
            using (var log = new DwAppendOnlyLog(path))
            {
                var e0 = SignedEntry("ras", "in-0", "out-0", 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
                log.Append(e0);
                e1 = SignedEntry("bpf", "in-1", "out-1", 2L, 2L, e0.EntryHashBlake2b);
                log.Append(e1);
            }
            using (var resumed = DwAppendOnlyLog.LoadFromFile(path, E, N))
            {
                resumed.Count.Should().Be(2);
                var e2 = SignedEntry("cas", "in-2", "out-2", 3L, 3L, e1.EntryHashBlake2b);
                resumed.Append(e2);
                resumed.Count.Should().Be(3);
                resumed.VerifyChain(E, N).Should().BeTrue();
            }
            File.ReadAllLines(path).Length.Should().Be(3);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    // ---- G-N15-15 disk-backed log rejects tampered tail on replay ------

    [Fact]
    public void G_N15_15_disk_replay_rejects_tampered_entry()
    {
        if (!Active) return;
        var path = Path.Combine(
            Path.GetTempPath(),
            $"dw-log-{Guid.NewGuid():N}.jsonl");
        try
        {
            using (var log = new DwAppendOnlyLog(path))
            {
                var e0 = SignedEntry("ras", "in-0", "out-0", 1L, 1L, DwAppendOnlyLog.GenesisPrevHash);
                log.Append(e0);
            }
            // Tamper: flip a hex character in the signature so RSA verify fails.
            var line = File.ReadAllText(path);
            var tampered = System.Text.RegularExpressions.Regex.Replace(
                line,
                "\"SignatureHex\":\"([0-9a-fA-F])",
                m => "\"SignatureHex\":\"" + (m.Groups[1].Value == "0" ? "1" : "0"));
            File.WriteAllText(path, tampered);

            Action act = () => DwAppendOnlyLog.LoadFromFile(path, E, N);
            act.Should().Throw<InvalidOperationException>()
               .WithMessage("*replay-verify-failed*");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
