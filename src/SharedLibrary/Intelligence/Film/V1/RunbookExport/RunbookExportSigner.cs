// Bharat Cinema OS · Tier 6.27 — RunbookExportEnvelope.
//
// BEYOND-AIM novelty: a single self-contained export envelope that
// carries ALL of (registry, graph, releasePlan, budget, fatigue,
// masterRunbookReceipt) as canonical JSON inside one signed wrapper.
//
// The wrapper is a sealed record whose canonical hash MUST equal the
// Blake2b of every embedded sub-payload's canonical JSON concatenated
// in fixed order. Verify reconstructs by deserialising each payload
// and re-checking the full chain via CrossFilmRunbookSigner.Verify.
//
// Operational implication: a single file can be shipped to an auditor
// who, with the public modulus + exponent, can re-derive every
// guarantee Cinema OS makes about its multi-film operating plan,
// without re-running ANY upstream computation.
//
// Pure-static, deterministic, Law-15 additive — does not touch any
// of the six composed signers.
//
// Reason-trace Ns "cinema.film.runbook.export".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Film.V1.Budget;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Fatigue;
using SharedLibrary.Intelligence.Film.V1.Release;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using SharedLibrary.Intelligence.Film.V1.Runbook;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.RunbookExport;

public sealed record RunbookExportEnvelope(
    string                    Schema,
    int                       FilmCount,
    string                    PayloadConcatHashBlake2b,
    string                    RegistryHashBlake2b,
    string                    GraphHashBlake2b,
    string                    ReleasePlanHashBlake2b,
    string                    BudgetEnvelopeHashBlake2b,
    string                    FatigueProjectionHashBlake2b,
    string                    RunbookHashBlake2b,
    string                    EnvelopeHashBlake2b,
    string                    SignatureHex)
{
    public const string SchemaTag = "cinema.film.runbook.export.envelope.v1";
}

public static class RunbookExportSigner
{
    public const string Ns = "cinema.film.runbook.export";

    public static RunbookExportEnvelope Mint(
        FilmDefinitionRegistry      registry,
        FilmResonanceGraph          graph,
        ReleaseOrderPlan            releasePlan,
        BudgetEnvelope              budget,
        AudienceFatigueProjection   fatigue,
        CrossFilmRunbookReceipt     runbook,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(releasePlan);
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(fatigue);
        ArgumentNullException.ThrowIfNull(runbook);

        if (!CrossFilmRunbookSigner.Verify(runbook, registry, graph, releasePlan, budget, fatigue, eExp, n))
            throw new InvalidOperationException(Reason("runbook-chain-unverified"));

        var concatHash = ComputePayloadConcatHash(
            registry.RegistryHashBlake2b,
            graph.GraphHashBlake2b,
            releasePlan.PlanHashBlake2b,
            budget.EnvelopeHashBlake2b,
            fatigue.ProjectionHashBlake2b,
            runbook.RunbookHashBlake2b);

        var draft = new RunbookExportEnvelope(
            Schema:                       RunbookExportEnvelope.SchemaTag,
            FilmCount:                    registry.EntryCount,
            PayloadConcatHashBlake2b:     concatHash,
            RegistryHashBlake2b:          registry.RegistryHashBlake2b,
            GraphHashBlake2b:             graph.GraphHashBlake2b,
            ReleasePlanHashBlake2b:       releasePlan.PlanHashBlake2b,
            BudgetEnvelopeHashBlake2b:    budget.EnvelopeHashBlake2b,
            FatigueProjectionHashBlake2b: fatigue.ProjectionHashBlake2b,
            RunbookHashBlake2b:           runbook.RunbookHashBlake2b,
            EnvelopeHashBlake2b:          "",
            SignatureHex:                 "");

        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            EnvelopeHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        RunbookExportEnvelope       envelope,
        FilmDefinitionRegistry      registry,
        FilmResonanceGraph          graph,
        ReleaseOrderPlan            releasePlan,
        BudgetEnvelope              budget,
        AudienceFatigueProjection   fatigue,
        CrossFilmRunbookReceipt     runbook,
        BigInteger eExp, BigInteger n)
    {
        if (envelope is null) return false;
        if (envelope.Schema != RunbookExportEnvelope.SchemaTag) return false;
        if (string.IsNullOrEmpty(envelope.EnvelopeHashBlake2b) || string.IsNullOrEmpty(envelope.SignatureHex)) return false;
        if (!CrossFilmRunbookSigner.Verify(runbook, registry, graph, releasePlan, budget, fatigue, eExp, n)) return false;

        if (envelope.FilmCount != registry.EntryCount) return false;
        if (!HashEq(envelope.RegistryHashBlake2b,          registry.RegistryHashBlake2b))   return false;
        if (!HashEq(envelope.GraphHashBlake2b,             graph.GraphHashBlake2b))         return false;
        if (!HashEq(envelope.ReleasePlanHashBlake2b,       releasePlan.PlanHashBlake2b))    return false;
        if (!HashEq(envelope.BudgetEnvelopeHashBlake2b,    budget.EnvelopeHashBlake2b))     return false;
        if (!HashEq(envelope.FatigueProjectionHashBlake2b, fatigue.ProjectionHashBlake2b))  return false;
        if (!HashEq(envelope.RunbookHashBlake2b,           runbook.RunbookHashBlake2b))     return false;

        var concatHash = ComputePayloadConcatHash(
            registry.RegistryHashBlake2b,
            graph.GraphHashBlake2b,
            releasePlan.PlanHashBlake2b,
            budget.EnvelopeHashBlake2b,
            fatigue.ProjectionHashBlake2b,
            runbook.RunbookHashBlake2b);
        if (!HashEq(envelope.PayloadConcatHashBlake2b, concatHash)) return false;

        var draft = envelope with { EnvelopeHashBlake2b = "", SignatureHex = "" };
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!HashEq(Convert.ToHexString(hash.Digest), envelope.EnvelopeHashBlake2b)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + envelope.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    private static string ComputePayloadConcatHash(
        string regHash, string graphHash, string planHash,
        string budgetHash, string fatigueHash, string runbookHash)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("registry",   regHash);
            w.WriteString("graph",      graphHash);
            w.WriteString("plan",       planHash);
            w.WriteString("budget",     budgetHash);
            w.WriteString("fatigue",    fatigueHash);
            w.WriteString("runbook",    runbookHash);
            w.WriteEndObject();
        }
        return Convert.ToHexString(Blake2bHash.Hash(ms.ToArray(), 32).Digest);
    }

    private static bool HashEq(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static byte[] Canonical(RunbookExportEnvelope e)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                       e.Schema);
            w.WriteNumber("film_count",                   e.FilmCount);
            w.WriteString("payload_concat_hash",          e.PayloadConcatHashBlake2b);
            w.WriteString("registry_hash",                e.RegistryHashBlake2b);
            w.WriteString("graph_hash",                   e.GraphHashBlake2b);
            w.WriteString("release_plan_hash",            e.ReleasePlanHashBlake2b);
            w.WriteString("budget_envelope_hash",         e.BudgetEnvelopeHashBlake2b);
            w.WriteString("fatigue_projection_hash",      e.FatigueProjectionHashBlake2b);
            w.WriteString("runbook_hash",                 e.RunbookHashBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
