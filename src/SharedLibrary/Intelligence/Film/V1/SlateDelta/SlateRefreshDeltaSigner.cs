// Bharat Cinema OS · Tier 6.28 — SlateRefreshDelta.
//
// BEYOND-AIM novelty: signed delta between two CrossFilmRunbooks.
// Given an OLD runbook and a NEW runbook (both end-to-end verified),
// emit a signed receipt classifying every FilmId across the union
// of both catalogues into exactly one of three buckets:
//
//   * AddedFilmIds     — present in NEW, absent from OLD
//   * RemovedFilmIds   — present in OLD, absent from NEW
//   * RetainedFilmIds  — present in both
//
// Bucket lists are emitted Ordinal-asc. The delta is signed with the
// charter triple and bound to BOTH RunbookHashes so the receipt
// cannot be re-paired with a different (old, new) tuple.
//
// Pure-static, deterministic, Law-15 additive.
//
// Reason-trace Ns "cinema.film.slate.refresh.delta".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Film.V1.Budget;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Fatigue;
using SharedLibrary.Intelligence.Film.V1.Release;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using SharedLibrary.Intelligence.Film.V1.Runbook;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.SlateDelta;

public sealed record SlateRefreshDelta(
    string                   Schema,
    string                   OldRunbookHashBlake2b,
    string                   NewRunbookHashBlake2b,
    int                      OldFilmCount,
    int                      NewFilmCount,
    ImmutableArray<string>   AddedFilmIds,
    ImmutableArray<string>   RemovedFilmIds,
    ImmutableArray<string>   RetainedFilmIds,
    int                      NetGrowth,                // NewFilmCount - OldFilmCount
    string                   DeltaHashBlake2b,
    string                   SignatureHex)
{
    public const string SchemaTag = "cinema.film.slate.refresh.delta.v1";
}

/// <summary>
/// Caller-side bundle pairing a CrossFilmRunbookReceipt with the five
/// sub-receipts that produced it. This keeps SlateRefreshDeltaSigner
/// stateless without forcing every caller to repeat six positional
/// args twice.
/// </summary>
public sealed record SlateBundle(
    FilmDefinitionRegistry    Registry,
    FilmResonanceGraph        Graph,
    ReleaseOrderPlan          ReleasePlan,
    BudgetEnvelope            Budget,
    AudienceFatigueProjection Fatigue,
    CrossFilmRunbookReceipt   Runbook);

public static class SlateRefreshDeltaSigner
{
    public const string Ns = "cinema.film.slate.refresh.delta";

    public static SlateRefreshDelta Mint(
        SlateBundle oldSlate, SlateBundle newSlate,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(oldSlate);
        ArgumentNullException.ThrowIfNull(newSlate);
        if (!CrossFilmRunbookSigner.Verify(oldSlate.Runbook, oldSlate.Registry, oldSlate.Graph, oldSlate.ReleasePlan, oldSlate.Budget, oldSlate.Fatigue, eExp, n))
            throw new InvalidOperationException(Reason("old-runbook-unverified"));
        if (!CrossFilmRunbookSigner.Verify(newSlate.Runbook, newSlate.Registry, newSlate.Graph, newSlate.ReleasePlan, newSlate.Budget, newSlate.Fatigue, eExp, n))
            throw new InvalidOperationException(Reason("new-runbook-unverified"));
        if (string.Equals(oldSlate.Runbook.RunbookHashBlake2b, newSlate.Runbook.RunbookHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("runbooks-identical"));

        var (added, removed, retained) = ClassifyFilmIds(oldSlate.Registry, newSlate.Registry);

        var draft = new SlateRefreshDelta(
            Schema:                 SlateRefreshDelta.SchemaTag,
            OldRunbookHashBlake2b:  oldSlate.Runbook.RunbookHashBlake2b,
            NewRunbookHashBlake2b:  newSlate.Runbook.RunbookHashBlake2b,
            OldFilmCount:           oldSlate.Registry.EntryCount,
            NewFilmCount:           newSlate.Registry.EntryCount,
            AddedFilmIds:           added,
            RemovedFilmIds:         removed,
            RetainedFilmIds:        retained,
            NetGrowth:              newSlate.Registry.EntryCount - oldSlate.Registry.EntryCount,
            DeltaHashBlake2b:       "",
            SignatureHex:           "");

        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            DeltaHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        SlateRefreshDelta delta,
        SlateBundle oldSlate, SlateBundle newSlate,
        BigInteger eExp, BigInteger n)
    {
        if (delta is null || oldSlate is null || newSlate is null) return false;
        if (delta.Schema != SlateRefreshDelta.SchemaTag) return false;
        if (string.IsNullOrEmpty(delta.DeltaHashBlake2b) || string.IsNullOrEmpty(delta.SignatureHex)) return false;
        if (delta.AddedFilmIds.IsDefault || delta.RemovedFilmIds.IsDefault || delta.RetainedFilmIds.IsDefault) return false;

        if (!CrossFilmRunbookSigner.Verify(oldSlate.Runbook, oldSlate.Registry, oldSlate.Graph, oldSlate.ReleasePlan, oldSlate.Budget, oldSlate.Fatigue, eExp, n)) return false;
        if (!CrossFilmRunbookSigner.Verify(newSlate.Runbook, newSlate.Registry, newSlate.Graph, newSlate.ReleasePlan, newSlate.Budget, newSlate.Fatigue, eExp, n)) return false;

        if (!HashEq(delta.OldRunbookHashBlake2b, oldSlate.Runbook.RunbookHashBlake2b)) return false;
        if (!HashEq(delta.NewRunbookHashBlake2b, newSlate.Runbook.RunbookHashBlake2b)) return false;
        if (delta.OldFilmCount != oldSlate.Registry.EntryCount) return false;
        if (delta.NewFilmCount != newSlate.Registry.EntryCount) return false;
        if (delta.NetGrowth    != newSlate.Registry.EntryCount - oldSlate.Registry.EntryCount) return false;

        var (added, removed, retained) = ClassifyFilmIds(oldSlate.Registry, newSlate.Registry);
        if (!SeqEq(added,    delta.AddedFilmIds))    return false;
        if (!SeqEq(removed,  delta.RemovedFilmIds))  return false;
        if (!SeqEq(retained, delta.RetainedFilmIds)) return false;

        var draft = delta with { DeltaHashBlake2b = "", SignatureHex = "" };
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!HashEq(Convert.ToHexString(hash.Digest), delta.DeltaHashBlake2b)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + delta.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    private static (ImmutableArray<string> added, ImmutableArray<string> removed, ImmutableArray<string> retained)
        ClassifyFilmIds(FilmDefinitionRegistry oldReg, FilmDefinitionRegistry newReg)
    {
        var oldSet = new HashSet<string>(oldReg.Entries.Select(e => e.FilmId), StringComparer.Ordinal);
        var newSet = new HashSet<string>(newReg.Entries.Select(e => e.FilmId), StringComparer.Ordinal);
        var added    = newSet.Except(oldSet, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToImmutableArray();
        var removed  = oldSet.Except(newSet, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToImmutableArray();
        var retained = oldSet.Intersect(newSet, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToImmutableArray();
        return (added, removed, retained);
    }

    private static bool SeqEq(ImmutableArray<string> a, ImmutableArray<string> b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
        return true;
    }

    private static bool HashEq(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static byte[] Canonical(SlateRefreshDelta d)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",            d.Schema);
            w.WriteString("old_runbook_hash",  d.OldRunbookHashBlake2b);
            w.WriteString("new_runbook_hash",  d.NewRunbookHashBlake2b);
            w.WriteNumber("old_film_count",    d.OldFilmCount);
            w.WriteNumber("new_film_count",    d.NewFilmCount);
            w.WriteNumber("net_growth",        d.NetGrowth);
            WriteArr(w, "added",    d.AddedFilmIds);
            WriteArr(w, "removed",  d.RemovedFilmIds);
            WriteArr(w, "retained", d.RetainedFilmIds);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static void WriteArr(Utf8JsonWriter w, string name, ImmutableArray<string> arr)
    {
        w.WriteStartArray(name);
        foreach (var s in arr) w.WriteStringValue(s);
        w.WriteEndArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
