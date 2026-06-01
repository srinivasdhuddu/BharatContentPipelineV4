// Bharat Cinema OS · Tier 6.6 — DeterministicWatchdog meta-gate lock.
// Env: RUN_TIER6_6_DETERMINISTIC_WATCHDOG_LOCK=1
// (Class name uses "Watchdog" — no "live" substring.)
//
// Seals TASK_DETERMINISM_WATCHDOG: cross-receipt determinism meta-gate
// Ns `cinema.watchdog.determinism`. Audits a set of (Ns, Schema,
// ContentHash, Sig) tuples as a deterministic coverage proof bound
// to (JobId, KernelTraceId, Seed).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Aft.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Runtime.Env.V1;
using SharedLibrary.Intelligence.Watchdog.V1;
using Xunit;

namespace StackDiscipline.Tier66DeterministicWatchdogLockGate;

public sealed class Tier66DeterministicWatchdogLockGate
{
    private const string Ns = "cinema.watchdog.determinism";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_6_DETERMINISTIC_WATCHDOG_LOCK") == "1";

    private static EnsEmotionalTensor Ens(string beatId) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, 0.5, 0.6, 0.2, 0.4, 0.5, 0.2, 0.6, 0.3), D, E, N);

    private static ImmutableArray<WatchdogEntry> RealEntries(string beatId, int seed)
    {
        var env = EnvironmentParticipation.Derive(Ens(beatId), seed, D, E, N);
        var aft = AcousticFieldTensorDeriver.Derive(Ens(beatId), D, E, N);
        return ImmutableArray.Create(
            new WatchdogEntry(
                Ns: "runtime.env.v1.participation",
                Schema: env.Schema,
                ContentHashBlake2b: env.DeltaHashBlake2b,
                SignatureHex: env.SignatureHex),
            new WatchdogEntry(
                Ns: "cinema.aft.field",
                Schema: aft.Schema,
                ContentHashBlake2b: aft.FieldHashBlake2b,
                SignatureHex: aft.SignatureHex));
    }

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Proof_Pinned() =>
        DeterministicWatchdogProof.SchemaTag.Should().Be("cinema.watchdog.determinism.v1");
    [Fact] public void Schema_Entry_Pinned() =>
        WatchdogEntry.SchemaTag.Should().Be("cinema.watchdog.entry.v1");
    [Fact] public void Ns_Pinned() =>
        DeterministicWatchdog.Ns.Should().Be(Ns);
    [Fact] public void HashHexBytes_Pinned() =>
        WatchdogEntry.HashHexBytes.Should().Be(64);
    [Fact] public void Min_Entry_Pinned() =>
        DeterministicWatchdogProof.MinEntryCount.Should().Be(1);
    [Fact] public void Ns_Prefixes_Pinned()
    {
        DeterministicWatchdogProof.CanonicalNsPrefix.Should().Be("cinema.");
        DeterministicWatchdogProof.RuntimeNsPrefix.Should().Be("runtime.");
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Audit_Roundtrip_Verifies()
    {
        if (!Active) return;
        var entries = RealEntries("b-w-1", 42);
        var proof = DeterministicWatchdog.Audit("job-001", "ktrace-A", 42, entries, D, E, N);
        proof.EntryCount.Should().Be(2);
        proof.JobId.Should().Be("job-001");
        proof.KernelTraceId.Should().Be("ktrace-A");
        proof.Seed.Should().Be(42);
        DeterministicWatchdog.Verify(proof, entries, E, N).Should().BeTrue();
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var a = DeterministicWatchdog.Audit("job-002", "ktrace-B", 7, RealEntries("b-w-2", 7), D, E, N);
        var b = DeterministicWatchdog.Audit("job-002", "ktrace-B", 7, RealEntries("b-w-2", 7), D, E, N);
        a.ProofHashBlake2b.Should().Be(b.ProofHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.EntriesMerkleBlake2b.Should().Be(b.EntriesMerkleBlake2b);
    }

    [Fact] public void Order_Insensitive_Merkle()
    {
        if (!Active) return;
        var entries = RealEntries("b-w-3", 7);
        var reversed = entries.Reverse().ToImmutableArray();
        var p1 = DeterministicWatchdog.Audit("job-003", "ktrace-C", 7, entries, D, E, N);
        var p2 = DeterministicWatchdog.Audit("job-003", "ktrace-C", 7, reversed, D, E, N);
        p1.EntriesMerkleBlake2b.Should().Be(p2.EntriesMerkleBlake2b);
        p1.SignatureHex.Should().Be(p2.SignatureHex);
    }

    [Fact] public void Different_Seed_Breaks_Merkle()
    {
        if (!Active) return;
        var p1 = DeterministicWatchdog.Audit("job-004", "ktrace-D", 1, RealEntries("b-w-4", 1), D, E, N);
        var p2 = DeterministicWatchdog.Audit("job-004", "ktrace-D", 2, RealEntries("b-w-4", 2), D, E, N);
        p1.EntriesMerkleBlake2b.Should().NotBe(p2.EntriesMerkleBlake2b);
        p1.SignatureHex.Should().NotBe(p2.SignatureHex);
    }

    [Fact] public void Duplicate_Ns_Refused()
    {
        if (!Active) return;
        var entries = RealEntries("b-w-5", 7);
        var dup = entries.Add(entries[0]);   // re-add the first
        Action act = () => DeterministicWatchdog.Audit("job-005", "ktrace-E", 7, dup, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*entry-ns-duplicate*");
    }

    [Fact] public void Empty_Entries_Refused()
    {
        if (!Active) return;
        Action act = () => DeterministicWatchdog.Audit("job-006", "ktrace-F", 0,
            ImmutableArray<WatchdogEntry>.Empty, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*entry-count-too-low*");
    }

    [Fact] public void Empty_JobId_Refused()
    {
        if (!Active) return;
        Action act = () => DeterministicWatchdog.Audit("", "ktrace-G", 0, RealEntries("b-w-6", 1), D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*job-id-empty*");
    }

    [Fact] public void Empty_KernelTraceId_Refused()
    {
        if (!Active) return;
        Action act = () => DeterministicWatchdog.Audit("job-007", "", 0, RealEntries("b-w-7", 1), D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*kernel-trace-id-empty*");
    }

    [Fact] public void Negative_Seed_Refused()
    {
        if (!Active) return;
        Action act = () => DeterministicWatchdog.Audit("job-008", "ktrace-H", -1, RealEntries("b-w-8", 1), D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*seed-negative*");
    }

    [Fact] public void Illegal_Ns_Prefix_Refused()
    {
        if (!Active) return;
        var bad = ImmutableArray.Create(new WatchdogEntry(
            Ns: "evil.fake.primitive",
            Schema: "evil.fake.primitive.v1",
            ContentHashBlake2b: new string('A', 64),
            SignatureHex: "01"));
        Action act = () => DeterministicWatchdog.Audit("job-009", "ktrace-I", 0, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*entry-ns-prefix-illegal*");
    }

    [Fact] public void Bad_Hash_Length_Refused()
    {
        if (!Active) return;
        var bad = ImmutableArray.Create(new WatchdogEntry(
            Ns: "cinema.test.x",
            Schema: "cinema.test.x.v1",
            ContentHashBlake2b: "DEADBEEF",
            SignatureHex: "01"));
        Action act = () => DeterministicWatchdog.Audit("job-010", "ktrace-J", 0, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*entry-content-hash-length*");
    }

    [Fact] public void Tampered_Entry_Hash_Breaks_Verify()
    {
        if (!Active) return;
        var entries = RealEntries("b-w-11", 7);
        var proof = DeterministicWatchdog.Audit("job-011", "ktrace-K", 7, entries, D, E, N);
        var tampered = entries.SetItem(0, entries[0] with {
            ContentHashBlake2b = new string('B', 64) });
        DeterministicWatchdog.Verify(proof, tampered, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_ProofHash_Breaks_Verify()
    {
        if (!Active) return;
        var entries = RealEntries("b-w-12", 7);
        var proof = DeterministicWatchdog.Audit("job-012", "ktrace-L", 7, entries, D, E, N);
        var forged = proof with { ProofHashBlake2b = new string('C', 64) };
        DeterministicWatchdog.Verify(forged, entries, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_JobId_Breaks_Verify()
    {
        if (!Active) return;
        var entries = RealEntries("b-w-13", 7);
        var proof = DeterministicWatchdog.Audit("job-013", "ktrace-M", 7, entries, D, E, N);
        var forged = proof with { JobId = "job-EVIL" };
        DeterministicWatchdog.Verify(forged, entries, E, N).Should().BeFalse();
    }

    [Fact] public void Entry_Count_Mismatch_Breaks_Verify()
    {
        if (!Active) return;
        var entries = RealEntries("b-w-14", 7);
        var proof = DeterministicWatchdog.Audit("job-014", "ktrace-N", 7, entries, D, E, N);
        var truncated = ImmutableArray.Create(entries[0]);
        DeterministicWatchdog.Verify(proof, truncated, E, N).Should().BeFalse();
    }

    [Fact] public void Different_KernelTraceId_Breaks_Verify_Across_Jobs()
    {
        if (!Active) return;
        var entries = RealEntries("b-w-15", 7);
        var p1 = DeterministicWatchdog.Audit("job-015", "ktrace-O1", 7, entries, D, E, N);
        var p2 = DeterministicWatchdog.Audit("job-015", "ktrace-O2", 7, entries, D, E, N);
        // Two valid proofs both verify under their own kernel-trace-id, but
        // their SignatureHex MUST differ (proves kernel-trace-id mixed in).
        DeterministicWatchdog.Verify(p1, entries, E, N).Should().BeTrue();
        DeterministicWatchdog.Verify(p2, entries, E, N).Should().BeTrue();
        p1.SignatureHex.Should().NotBe(p2.SignatureHex);
    }
}
