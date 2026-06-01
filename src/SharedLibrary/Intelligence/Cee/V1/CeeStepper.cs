// Bharat Cinema OS · Tier 3.5 · CEE Stepper + Manifest signer + Proposal signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cee.V1;

public static class CeeStepper
{
    public const string Ns = "cinema.metaphysics.cee.stepper";

    public static TensionState Step(TensionState prev, TensionDelta delta, long newLogicalTimestamp)
    {
        ArgumentNullException.ThrowIfNull(prev);
        ArgumentNullException.ThrowIfNull(delta);
        ValidateState(prev);
        ValidateDelta(delta);

        if (newLogicalTimestamp < prev.LogicalTimestamp)
            throw new InvalidOperationException(Reason($"timestamp-non-monotonic|prev={prev.LogicalTimestamp}|new={newLogicalTimestamp}"));

        return new TensionState(
            RegionId:                prev.RegionId,
            LogicalTimestamp:        newLogicalTimestamp,
            SuppressedTruth:         Clamp01(prev.SuppressedTruth         + delta.DeltaSuppressedTruth),
            UnresolvedContradiction: Clamp01(prev.UnresolvedContradiction + delta.DeltaUnresolvedContradiction),
            EmotionalDebt:           Clamp01(prev.EmotionalDebt           + delta.DeltaEmotionalDebt));
    }

    public static InevitableBeatProposal? Probe(
        TensionState                    state,
        InevitabilityThresholdManifest  manifest,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(manifest);
        ValidateState(state);
        InevitabilityManifestSigner.ValidateStructure(manifest);

        var total = state.Total();
        // Trigger lowest-ordinal archetype whose cutoff is exceeded (deterministic).
        foreach (var t in manifest.Thresholds.OrderBy(x => x.ArchetypeOrdinal))
        {
            if (total >= t.TensionCutoff)
                return InevitableBeatProposalSigner.Mint(state, t, manifest.ContentIdBlake2b, d, eExp, n);
        }
        return null;
    }

    public static void ValidateState(TensionState s)
    {
        if (string.IsNullOrEmpty(s.RegionId))
            throw new InvalidOperationException(Reason("region-id-empty"));
        if (s.LogicalTimestamp < 0)
            throw new InvalidOperationException(Reason($"timestamp-negative|{s.LogicalTimestamp}"));
        Check("suppressed-truth",          s.SuppressedTruth,         TensionState.ScalarMin, TensionState.ScalarMax);
        Check("unresolved-contradiction",  s.UnresolvedContradiction, TensionState.ScalarMin, TensionState.ScalarMax);
        Check("emotional-debt",            s.EmotionalDebt,           TensionState.ScalarMin, TensionState.ScalarMax);
    }

    public static void ValidateDelta(TensionDelta d)
    {
        CheckAbs("delta-suppressed",     d.DeltaSuppressedTruth,         TensionDelta.DeltaAbsCeiling);
        CheckAbs("delta-contradiction",  d.DeltaUnresolvedContradiction, TensionDelta.DeltaAbsCeiling);
        CheckAbs("delta-debt",           d.DeltaEmotionalDebt,           TensionDelta.DeltaAbsCeiling);
    }

    private static void Check(string name, double v, double lo, double hi)
    {
        if (double.IsNaN(v) || double.IsInfinity(v))
            throw new InvalidOperationException(Reason($"{name}-non-finite|{v}"));
        if (v < lo || v > hi)
            throw new InvalidOperationException(Reason($"{name}-out-of-range|{v}"));
    }

    private static void CheckAbs(string name, double v, double absMax)
    {
        if (double.IsNaN(v) || double.IsInfinity(v))
            throw new InvalidOperationException(Reason($"{name}-non-finite|{v}"));
        if (Math.Abs(v) > absMax)
            throw new InvalidOperationException(Reason($"{name}-over-ceiling|{v}"));
    }

    private static double Clamp01(double v) =>
        v < TensionState.ScalarMin ? TensionState.ScalarMin :
        v > TensionState.ScalarMax ? TensionState.ScalarMax : v;

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class InevitabilityManifestSigner
{
    public const string Ns = "cinema.metaphysics.cee.manifest";

    public static string ComputeContentId(IReadOnlyList<InevitabilityThreshold> thresholds)
    {
        var sb = new StringBuilder();
        foreach (var t in thresholds.OrderBy(x => x.ArchetypeOrdinal))
            sb.Append(t.ArchetypeOrdinal).Append('=')
              .Append(t.TensionCutoff.ToString("G17", CultureInfo.InvariantCulture)).Append('|');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    public static InevitabilityThresholdManifest Mint(
        IReadOnlyList<InevitabilityThreshold> thresholds,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        var draft = new InevitabilityThresholdManifest(
            Schema:               InevitabilityThresholdManifest.SchemaTag,
            Thresholds:           thresholds,
            ContentIdBlake2b:     ComputeContentId(thresholds),
            ManifestHashBlake2b:  "",
            SignatureHex:         "");
        ValidateStructure(draft);

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(InevitabilityThresholdManifest m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (m.Schema != InevitabilityThresholdManifest.SchemaTag) return false;
        try { ValidateStructure(m); } catch { return false; }

        var expectedCid = ComputeContentId(m.Thresholds);
        if (!string.Equals(expectedCid, m.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = m with { ManifestHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    public static void ValidateStructure(InevitabilityThresholdManifest m)
    {
        if (m.Thresholds is null || m.Thresholds.Count == 0)
            throw new InvalidOperationException(Reason("manifest-empty"));
        var seen = new HashSet<CeeArchetypeId>();
        var prev = 0;
        foreach (var t in m.Thresholds)
        {
            if (t is null) throw new InvalidOperationException(Reason("threshold-null"));
            if ((int)t.Archetype != t.ArchetypeOrdinal)
                throw new InvalidOperationException(Reason($"threshold-ordinal-mismatch|{t.Archetype}|{t.ArchetypeOrdinal}"));
            if (t.ArchetypeOrdinal <= prev)
                throw new InvalidOperationException(Reason($"threshold-not-ascending|{t.ArchetypeOrdinal}|prev={prev}"));
            if (!seen.Add(t.Archetype))
                throw new InvalidOperationException(Reason($"threshold-duplicate|{t.Archetype}"));
            if (double.IsNaN(t.TensionCutoff) || double.IsInfinity(t.TensionCutoff))
                throw new InvalidOperationException(Reason($"threshold-cutoff-non-finite|{t.TensionCutoff}"));
            if (t.TensionCutoff < InevitabilityThreshold.CutoffMin || t.TensionCutoff > InevitabilityThreshold.CutoffMax)
                throw new InvalidOperationException(Reason($"threshold-cutoff-out-of-range|{t.TensionCutoff}"));
            prev = t.ArchetypeOrdinal;
        }
    }

    private static byte[] CanonicalJson(InevitabilityThresholdManifest m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     m.Schema);
            w.WriteString("content_id", m.ContentIdBlake2b);
            w.WriteStartArray("thresholds");
            foreach (var t in m.Thresholds.OrderBy(x => x.ArchetypeOrdinal))
            {
                w.WriteStartObject();
                w.WriteNumber("ordinal", t.ArchetypeOrdinal);
                w.WriteNumber("cutoff",  t.TensionCutoff);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class InevitableBeatProposalSigner
{
    public const string Ns = "cinema.metaphysics.cee.proposal";

    public static InevitableBeatProposal Mint(
        TensionState           state,
        InevitabilityThreshold threshold,
        string                 manifestContentId,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if ((int)threshold.Archetype != threshold.ArchetypeOrdinal)
            throw new InvalidOperationException(Reason($"threshold-ordinal-mismatch|{threshold.Archetype}|{threshold.ArchetypeOrdinal}"));
        if (string.IsNullOrEmpty(manifestContentId))
            throw new InvalidOperationException(Reason("manifest-cid-empty"));

        var total = state.Total();
        if (total < threshold.TensionCutoff)
            throw new InvalidOperationException(Reason($"sub-threshold|{total}<{threshold.TensionCutoff}"));

        var key = string.Join("|", new[]
        {
            state.RegionId,
            state.LogicalTimestamp.ToString(CultureInfo.InvariantCulture),
            threshold.ArchetypeOrdinal.ToString(CultureInfo.InvariantCulture),
            total.ToString("G17", CultureInfo.InvariantCulture),
            threshold.TensionCutoff.ToString("G17", CultureInfo.InvariantCulture),
            manifestContentId,
        });
        var cid = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);

        var draft = new InevitableBeatProposal(
            Schema:                InevitableBeatProposal.SchemaTag,
            RegionId:              state.RegionId,
            LogicalTimestamp:      state.LogicalTimestamp,
            Archetype:             threshold.Archetype,
            ArchetypeOrdinal:      threshold.ArchetypeOrdinal,
            TensionAtTrigger:      total,
            CutoffAtTrigger:       threshold.TensionCutoff,
            ManifestContentId:     manifestContentId,
            ContentIdBlake2b:      cid,
            ProposalHashBlake2b:   "",
            SignatureHex:          "");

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

    public static bool Verify(InevitableBeatProposal p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != InevitableBeatProposal.SchemaTag) return false;
        if ((int)p.Archetype != p.ArchetypeOrdinal) return false;
        if (p.TensionAtTrigger < p.CutoffAtTrigger) return false;

        var draft = p with { ProposalHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.ProposalHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(InevitableBeatProposal p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",       p.Schema);
            w.WriteString("region_id",    p.RegionId);
            w.WriteNumber("ts",           p.LogicalTimestamp);
            w.WriteNumber("ordinal",      p.ArchetypeOrdinal);
            w.WriteNumber("tension",      p.TensionAtTrigger);
            w.WriteNumber("cutoff",       p.CutoffAtTrigger);
            w.WriteString("manifest_cid", p.ManifestContentId);
            w.WriteString("content_id",   p.ContentIdBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}
