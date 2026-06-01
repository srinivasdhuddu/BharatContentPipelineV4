// Bharat Cinema OS · Tier 6.26 — CrossFilmRunbookSigner.
//
// BEYOND-AIM novelty: a SINGLE signed master receipt that binds the
// entire multi-film operating plan:
//
//   Tier 6.18 FilmDefinitionRegistry      (catalogue)
//   Tier 6.21 CrossFilmResonanceGraph     (pairwise similarity)
//   Tier 6.22 ReleaseOrderPlan            (anti-resonance schedule)
//   Tier 6.24 BudgetEnvelope              (cumulative cost)
//   Tier 6.25 AudienceFatigueProjection   (per-slot priority)
//
// All five sub-receipts must internally verify AND their cross-
// references must align (registry hash present in graph+plan+budget+
// fatigue, plan hash present in budget+fatigue). Any tampering of any
// sub-receipt — silently swapping one budget for another, forging a
// fatigue projection against the wrong release plan, regenerating the
// release plan from a different graph — breaks Verify.
//
// Master hash = Blake2b(canonical JSON of all 5 sub-hashes + film
// count). RSA-signed with charter triple.
//
// IP-defense semantics: a single "Runbook valid? yes/no" signature
// covers every artefact Cinema OS emits for a multi-film slate.
//
// Pure-static, deterministic, Law-15 additive — does not touch any
// of the five composed signers.
//
// Reason-trace Ns "cinema.film.runbook.master".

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
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.Runbook;

public sealed record CrossFilmRunbookReceipt(
    string Schema,
    int    FilmCount,
    string RegistryHashBlake2b,
    string GraphHashBlake2b,
    string ReleasePlanHashBlake2b,
    string BudgetEnvelopeHashBlake2b,
    string FatigueProjectionHashBlake2b,
    long   TotalBudgetInr,
    long   MaxSingleSlotInr,
    int    MaxFatiguePriorityOrdinal,
    int    RegenTriggerCount,
    string RunbookHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.film.runbook.master.v1";
}

public static class CrossFilmRunbookSigner
{
    public const string Ns = "cinema.film.runbook.master";

    public static CrossFilmRunbookReceipt Mint(
        FilmDefinitionRegistry      registry,
        FilmResonanceGraph          graph,
        ReleaseOrderPlan            releasePlan,
        BudgetEnvelope              budget,
        AudienceFatigueProjection   fatigue,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(releasePlan);
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(fatigue);

        // 1. Each sub-receipt internally verifies.
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n))
            throw new InvalidOperationException(Reason("registry-unverified"));
        if (!CrossFilmResonanceGraphSigner.Verify(graph, registry, eExp, n))
            throw new InvalidOperationException(Reason("graph-unverified"));
        if (!ReleaseOrderPlanner.Verify(releasePlan, registry, graph, eExp, n))
            throw new InvalidOperationException(Reason("release-plan-unverified"));
        if (!BudgetEnvelopePlanner.Verify(budget, registry, graph, releasePlan, eExp, n))
            throw new InvalidOperationException(Reason("budget-unverified"));
        if (!AudienceFatigueProjector.Verify(fatigue, registry, graph, releasePlan, eExp, n))
            throw new InvalidOperationException(Reason("fatigue-unverified"));

        // 2. Cross-reference bindings align.
        if (!HashEq(graph.RegistryHashBoundBlake2b,    registry.RegistryHashBlake2b))    throw new InvalidOperationException(Reason("graph-not-bound-to-registry"));
        if (!HashEq(releasePlan.RegistryHashBoundBlake2b, registry.RegistryHashBlake2b)) throw new InvalidOperationException(Reason("plan-not-bound-to-registry"));
        if (!HashEq(releasePlan.GraphHashBoundBlake2b, graph.GraphHashBlake2b))          throw new InvalidOperationException(Reason("plan-not-bound-to-graph"));
        if (!HashEq(budget.RegistryHashBoundBlake2b,    registry.RegistryHashBlake2b))   throw new InvalidOperationException(Reason("budget-not-bound-to-registry"));
        if (!HashEq(budget.ReleasePlanHashBoundBlake2b, releasePlan.PlanHashBlake2b))    throw new InvalidOperationException(Reason("budget-not-bound-to-plan"));
        if (!HashEq(fatigue.RegistryHashBoundBlake2b,    registry.RegistryHashBlake2b))  throw new InvalidOperationException(Reason("fatigue-not-bound-to-registry"));
        if (!HashEq(fatigue.ReleasePlanHashBoundBlake2b, releasePlan.PlanHashBlake2b))   throw new InvalidOperationException(Reason("fatigue-not-bound-to-plan"));

        var draft = new CrossFilmRunbookReceipt(
            Schema:                        CrossFilmRunbookReceipt.SchemaTag,
            FilmCount:                     registry.EntryCount,
            RegistryHashBlake2b:           registry.RegistryHashBlake2b,
            GraphHashBlake2b:              graph.GraphHashBlake2b,
            ReleasePlanHashBlake2b:        releasePlan.PlanHashBlake2b,
            BudgetEnvelopeHashBlake2b:     budget.EnvelopeHashBlake2b,
            FatigueProjectionHashBlake2b:  fatigue.ProjectionHashBlake2b,
            TotalBudgetInr:                budget.TotalBudgetInr,
            MaxSingleSlotInr:              budget.MaxSingleSlotInr,
            MaxFatiguePriorityOrdinal:     fatigue.MaxPriorityOrdinal,
            RegenTriggerCount:             fatigue.RegenTriggerCount,
            RunbookHashBlake2b:            "",
            SignatureHex:                  "");

        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            RunbookHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        CrossFilmRunbookReceipt     receipt,
        FilmDefinitionRegistry      registry,
        FilmResonanceGraph          graph,
        ReleaseOrderPlan            releasePlan,
        BudgetEnvelope              budget,
        AudienceFatigueProjection   fatigue,
        BigInteger eExp, BigInteger n)
    {
        if (receipt is null || registry is null || graph is null || releasePlan is null || budget is null || fatigue is null) return false;
        if (receipt.Schema != CrossFilmRunbookReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(receipt.RunbookHashBlake2b) || string.IsNullOrEmpty(receipt.SignatureHex)) return false;

        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n)) return false;
        if (!CrossFilmResonanceGraphSigner.Verify(graph, registry, eExp, n)) return false;
        if (!ReleaseOrderPlanner.Verify(releasePlan, registry, graph, eExp, n)) return false;
        if (!BudgetEnvelopePlanner.Verify(budget, registry, graph, releasePlan, eExp, n)) return false;
        if (!AudienceFatigueProjector.Verify(fatigue, registry, graph, releasePlan, eExp, n)) return false;

        if (receipt.FilmCount                    != registry.EntryCount)                  return false;
        if (!HashEq(receipt.RegistryHashBlake2b,          registry.RegistryHashBlake2b))   return false;
        if (!HashEq(receipt.GraphHashBlake2b,             graph.GraphHashBlake2b))         return false;
        if (!HashEq(receipt.ReleasePlanHashBlake2b,       releasePlan.PlanHashBlake2b))    return false;
        if (!HashEq(receipt.BudgetEnvelopeHashBlake2b,    budget.EnvelopeHashBlake2b))     return false;
        if (!HashEq(receipt.FatigueProjectionHashBlake2b, fatigue.ProjectionHashBlake2b))  return false;
        if (receipt.TotalBudgetInr            != budget.TotalBudgetInr)                    return false;
        if (receipt.MaxSingleSlotInr          != budget.MaxSingleSlotInr)                  return false;
        if (receipt.MaxFatiguePriorityOrdinal != fatigue.MaxPriorityOrdinal)               return false;
        if (receipt.RegenTriggerCount         != fatigue.RegenTriggerCount)                return false;

        // Cross-reference re-checks (mirror Mint guards).
        if (!HashEq(graph.RegistryHashBoundBlake2b,       registry.RegistryHashBlake2b))   return false;
        if (!HashEq(releasePlan.RegistryHashBoundBlake2b, registry.RegistryHashBlake2b))   return false;
        if (!HashEq(releasePlan.GraphHashBoundBlake2b,    graph.GraphHashBlake2b))         return false;
        if (!HashEq(budget.RegistryHashBoundBlake2b,      registry.RegistryHashBlake2b))   return false;
        if (!HashEq(budget.ReleasePlanHashBoundBlake2b,   releasePlan.PlanHashBlake2b))    return false;
        if (!HashEq(fatigue.RegistryHashBoundBlake2b,     registry.RegistryHashBlake2b))   return false;
        if (!HashEq(fatigue.ReleasePlanHashBoundBlake2b,  releasePlan.PlanHashBlake2b))    return false;

        var draft = receipt with { RunbookHashBlake2b = "", SignatureHex = "" };
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!HashEq(Convert.ToHexString(hash.Digest), receipt.RunbookHashBlake2b)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    private static bool HashEq(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static byte[] Canonical(CrossFilmRunbookReceipt r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                          r.Schema);
            w.WriteNumber("film_count",                      r.FilmCount);
            w.WriteString("registry_hash",                   r.RegistryHashBlake2b);
            w.WriteString("graph_hash",                      r.GraphHashBlake2b);
            w.WriteString("release_plan_hash",               r.ReleasePlanHashBlake2b);
            w.WriteString("budget_envelope_hash",            r.BudgetEnvelopeHashBlake2b);
            w.WriteString("fatigue_projection_hash",         r.FatigueProjectionHashBlake2b);
            w.WriteNumber("total_budget_inr",                r.TotalBudgetInr);
            w.WriteNumber("max_single_slot_inr",             r.MaxSingleSlotInr);
            w.WriteNumber("max_fatigue_priority_ordinal",    r.MaxFatiguePriorityOrdinal);
            w.WriteNumber("regen_trigger_count",             r.RegenTriggerCount);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
