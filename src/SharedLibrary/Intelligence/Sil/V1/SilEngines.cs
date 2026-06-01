// Bharat Cinema OS · Tier 4.4 · SIL engines + signers.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Sil.V1;

// ─────────────────────────────────────────────────────────────────────
// Engine 1 of 6: EmotionalTopology — pure-static, deterministic
// (no clock / network / RNG). Generates ranked ShotProposals from a
// signed RenderBeatDirective by mapping required rasas → dominant
// emotional axes and emitting one shot per required rasa, ranked by
// (required-rasa-count - rank).
// ─────────────────────────────────────────────────────────────────────
public static class EmotionalTopologyEngine
{
    public const string Ns = "cinema.sil.engine.topology";

    public static SilEngineProposal Compose(
        RenderBeatDirective directive,
        string locationToken,
        int timeOfDayOrdinal,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(directive);
        if (string.IsNullOrWhiteSpace(locationToken))
            throw new InvalidOperationException(Reason("location-blank"));
        if (timeOfDayOrdinal < 0 || timeOfDayOrdinal > 23)
            throw new InvalidOperationException(Reason($"tod-ordinal-oor|{timeOfDayOrdinal}"));
        if (directive.RequiredRasas.Count == 0)
            throw new InvalidOperationException(Reason("no-required-rasa"));

        var sorted = directive.RequiredRasas.OrderBy(r => (int)r).ToArray();
        var shots  = new List<ShotProposal>(sorted.Length);
        for (int i = 0; i < sorted.Length; i++)
        {
            var rasa = sorted[i];
            var score = (double)(sorted.Length - i) / sorted.Length; // monotone decreasing
            var rt = new[]
            {
                $"{Ns}/select-rasa|{(int)rasa}",
                $"{Ns}/rank|{i}|of|{sorted.Length}",
                $"{Ns}/score-derive|monotone-rank|{score.ToString("R", CultureInfo.InvariantCulture)}",
            };
            shots.Add(new ShotProposal(
                Schema:           ShotProposal.SchemaTag,
                ShotIndex:        i,
                LocationToken:    locationToken,
                TimeOfDayOrdinal: timeOfDayOrdinal,
                DominantRasa:     rasa,
                Score:            score,
                ReasonTrace:      rt));
        }

        // Counterfactual: the LOWEST-scored shot with rasa swapped to
        // the FIRST prohibited rasa (if any) — illustrating the
        // alternative the engine rejected. Pure-static, deterministic.
        ShotProposal? counter = null;
        if (directive.ProhibitedRasas.Count > 0)
        {
            var altRasa = directive.ProhibitedRasas.OrderBy(r => (int)r).First();
            counter = new ShotProposal(
                Schema:           ShotProposal.SchemaTag,
                ShotIndex:        -1,
                LocationToken:    locationToken,
                TimeOfDayOrdinal: timeOfDayOrdinal,
                DominantRasa:     altRasa,
                Score:            0.0,
                ReasonTrace:      new[]
                {
                    $"{Ns}/counterfactual|prohibited-rasa|{(int)altRasa}",
                    $"{Ns}/counterfactual|score|0",
                    $"{Ns}/counterfactual|reject-reason|directive-prohibited",
                });
        }

        var engineReason = new[]
        {
            $"{Ns}/directive-cid|{directive.ContentIdBlake2b}",
            $"{Ns}/required-count|{sorted.Length}",
            $"{Ns}/location|{locationToken}|tod|{timeOfDayOrdinal}",
        };

        return SilEngineProposalSigner.Mint(
            engine:           SilEngineId.EmotionalTopology,
            ns:               Ns,
            ranked:           shots,
            counterfactual:   counter,
            reasonTrace:      engineReason,
            d: d, eExp: eExp, n: n);
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

// ─────────────────────────────────────────────────────────────────────
// Signers — engine proposal + bundle.
// ─────────────────────────────────────────────────────────────────────
public static class SilEngineProposalSigner
{
    public const string Ns = "cinema.sil.engine.proposal";

    public static SilEngineProposal Mint(
        SilEngineId               engine,
        string                    ns,
        IReadOnlyList<ShotProposal> ranked,
        ShotProposal?             counterfactual,
        IReadOnlyList<string>     reasonTrace,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ValidateInputs(engine, ns, ranked, counterfactual, reasonTrace);

        var draft0 = new SilEngineProposal(
            Schema:              SilEngineProposal.SchemaTag,
            Engine:              engine,
            EngineOrdinal:       (int)engine,
            Ns:                  ns,
            RankedProposals:     ranked,
            Counterfactual:      counterfactual,
            ReasonTrace:         reasonTrace,
            ContentIdBlake2b:    "",
            ProposalHashBlake2b: "",
            SignatureHex:        "");

        var cid   = ComputeContentId(engine, ranked, counterfactual);
        var draft = draft0 with { ContentIdBlake2b = cid };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ProposalHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SilEngineProposal p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != SilEngineProposal.SchemaTag) return false;
        if ((int)p.Engine != p.EngineOrdinal) return false;
        try { ValidateInputs(p.Engine, p.Ns, p.RankedProposals, p.Counterfactual, p.ReasonTrace); }
        catch { return false; }
        var expectedCid = ComputeContentId(p.Engine, p.RankedProposals, p.Counterfactual);
        if (!string.Equals(expectedCid, p.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = p with { ProposalHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.ProposalHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static void ValidateInputs(
        SilEngineId engine, string ns,
        IReadOnlyList<ShotProposal> ranked,
        ShotProposal? counter,
        IReadOnlyList<string> reasonTrace)
    {
        if (!Enum.IsDefined(typeof(SilEngineId), engine))
            throw new InvalidOperationException(Reason($"engine-undef|{engine}"));
        if (string.IsNullOrWhiteSpace(ns) || !ns.StartsWith("cinema.sil.engine."))
            throw new InvalidOperationException(Reason($"ns-malformed|{ns}"));
        if (ranked is null || ranked.Count < SilEngineProposal.MinRankedCount)
            throw new InvalidOperationException(Reason("ranked-too-few"));
        if (reasonTrace is null || reasonTrace.Count < SilEngineProposal.MinReasonTraceCount)
            throw new InvalidOperationException(Reason("reason-trace-too-few"));
        foreach (var s in reasonTrace)
            if (string.IsNullOrWhiteSpace(s))
                throw new InvalidOperationException(Reason("reason-entry-blank"));

        // ranked: shotindex strictly ascending from 0, score in [0,1] non-increasing
        for (int i = 0; i < ranked.Count; i++)
        {
            var sp = ranked[i];
            if (sp.Schema != ShotProposal.SchemaTag)
                throw new InvalidOperationException(Reason("shot-schema-bad"));
            if (sp.ShotIndex != i)
                throw new InvalidOperationException(Reason($"shot-index-not-monotone|{sp.ShotIndex}|{i}"));
            if (sp.Score < ShotProposal.ScoreMin || sp.Score > ShotProposal.ScoreMax)
                throw new InvalidOperationException(Reason($"shot-score-oor|{sp.Score}"));
            if (sp.ReasonTrace is null || sp.ReasonTrace.Count < ShotProposal.MinReasonTraceCount)
                throw new InvalidOperationException(Reason("shot-reason-trace-too-few"));
            if (i > 0 && ranked[i].Score > ranked[i - 1].Score)
                throw new InvalidOperationException(Reason("shot-score-not-monotone-desc"));
            if (!Enum.IsDefined(typeof(EmotionFieldId), sp.DominantRasa))
                throw new InvalidOperationException(Reason($"shot-rasa-undef|{sp.DominantRasa}"));
        }

        if (counter is not null)
        {
            if (counter.Schema != ShotProposal.SchemaTag)
                throw new InvalidOperationException(Reason("counter-schema-bad"));
            if (counter.ReasonTrace is null || counter.ReasonTrace.Count < ShotProposal.MinReasonTraceCount)
                throw new InvalidOperationException(Reason("counter-reason-trace-too-few"));
            if (counter.Score < ShotProposal.ScoreMin || counter.Score > ShotProposal.ScoreMax)
                throw new InvalidOperationException(Reason($"counter-score-oor|{counter.Score}"));
        }
    }

    private static string ComputeContentId(
        SilEngineId engine,
        IReadOnlyList<ShotProposal> ranked,
        ShotProposal? counter)
    {
        var sb = new StringBuilder();
        sb.Append((int)engine).Append('|');
        foreach (var s in ranked)
            sb.Append(s.ShotIndex).Append(':').Append((int)s.DominantRasa).Append(':')
              .Append(s.Score.ToString("R", CultureInfo.InvariantCulture)).Append(':')
              .Append(s.LocationToken).Append(':').Append(s.TimeOfDayOrdinal).Append(';');
        sb.Append('|');
        if (counter is not null)
            sb.Append((int)counter.DominantRasa).Append(':')
              .Append(counter.Score.ToString("R", CultureInfo.InvariantCulture));
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    private static byte[] CanonicalJson(SilEngineProposal p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",         p.Schema);
            w.WriteString("ns",             p.Ns);
            w.WriteNumber("engine",         p.EngineOrdinal);
            w.WriteString("content_id",     p.ContentIdBlake2b);
            w.WriteStartArray("shots");
            foreach (var s in p.RankedProposals)
            {
                w.WriteStartObject();
                w.WriteNumber("idx",     s.ShotIndex);
                w.WriteString("loc",     s.LocationToken);
                w.WriteNumber("tod",     s.TimeOfDayOrdinal);
                w.WriteNumber("rasa",    (int)s.DominantRasa);
                w.WriteNumber("score",   s.Score);
                w.WriteStartArray("rt");
                foreach (var r in s.ReasonTrace) w.WriteStringValue(r);
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            if (p.Counterfactual is not null)
            {
                var c = p.Counterfactual;
                w.WriteStartObject("counter");
                w.WriteNumber("rasa", (int)c.DominantRasa);
                w.WriteNumber("score", c.Score);
                w.WriteStartArray("rt");
                foreach (var r in c.ReasonTrace) w.WriteStringValue(r);
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteStartArray("trace");
            foreach (var r in p.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class SilBundleSigner
{
    public const string Ns = "cinema.sil.bundle";

    public static SilBundle Mint(
        string sceneId,
        RenderBeatDirective directive,
        IReadOnlyList<SilEngineProposal> engineProposals,
        BigInteger d, BigInteger eExp, BigInteger n,
        BigInteger eExpForVerify)
    {
        ArgumentNullException.ThrowIfNull(directive);
        if (string.IsNullOrWhiteSpace(sceneId))
            throw new InvalidOperationException(Reason("scene-id-blank"));
        if (engineProposals is null || engineProposals.Count < SilBundle.MinEngineCount)
            throw new InvalidOperationException(Reason("engines-too-few"));
        if (engineProposals.Count > SilBundle.MaxEngineCount)
            throw new InvalidOperationException(Reason("engines-too-many"));

        // Strictly-ascending engine ordinals — refuse duplicate engine
        // and out-of-order layering (append-only contract).
        for (int i = 0; i < engineProposals.Count; i++)
        {
            var ep = engineProposals[i];
            if (ep is null) throw new InvalidOperationException(Reason("engine-proposal-null"));
            if (!SilEngineProposalSigner.Verify(ep, eExpForVerify, n))
                throw new InvalidOperationException(Reason($"engine-proposal-bad-sig|{ep.EngineOrdinal}"));
            if (i > 0 && engineProposals[i].EngineOrdinal <= engineProposals[i - 1].EngineOrdinal)
                throw new InvalidOperationException(Reason("engine-ordinals-not-ascending"));
        }

        var draft0 = new SilBundle(
            Schema:             SilBundle.SchemaTag,
            SceneId:            sceneId,
            BeatIndex:          directive.BeatIndex,
            DirectiveContentId: directive.ContentIdBlake2b,
            EngineProposals:    engineProposals,
            BundleHashBlake2b:  "",
            SignatureHex:       "");

        var bytes = CanonicalJson(draft0);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft0 with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SilBundle b, BigInteger eExp, BigInteger n)
    {
        if (b is null) return false;
        if (b.Schema != SilBundle.SchemaTag) return false;
        if (string.IsNullOrEmpty(b.SceneId)) return false;
        if (string.IsNullOrEmpty(b.DirectiveContentId)) return false;
        if (b.EngineProposals is null || b.EngineProposals.Count < SilBundle.MinEngineCount) return false;
        if (b.EngineProposals.Count > SilBundle.MaxEngineCount) return false;
        for (int i = 0; i < b.EngineProposals.Count; i++)
        {
            if (!SilEngineProposalSigner.Verify(b.EngineProposals[i], eExp, n)) return false;
            if (i > 0 && b.EngineProposals[i].EngineOrdinal <= b.EngineProposals[i - 1].EngineOrdinal) return false;
        }

        var draft = b with { BundleHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BundleHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(SilBundle b)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",        b.Schema);
            w.WriteString("scene",         b.SceneId);
            w.WriteNumber("beat",          b.BeatIndex);
            w.WriteString("directive_cid", b.DirectiveContentId);
            w.WriteStartArray("engines");
            foreach (var ep in b.EngineProposals)
            {
                w.WriteStartObject();
                w.WriteNumber("ordinal", ep.EngineOrdinal);
                w.WriteString("cid",     ep.ContentIdBlake2b);
                w.WriteString("hash",    ep.ProposalHashBlake2b);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
