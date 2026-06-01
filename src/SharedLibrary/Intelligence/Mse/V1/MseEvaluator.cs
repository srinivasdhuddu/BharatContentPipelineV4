// Bharat Cinema OS · Tier 3.3 (BE-13) · MseEvaluator + SymbolManifestSigner.
//
// Deterministic, NO LLM, NO randomness, ordinal-sorted application.
//   resolvedBias[target] =
//       clamp( Σ over active (op[symbolId].effect[target].NominalBias * intensity),
//              effect.LowerBound, effect.UpperBound )
//
// Multiple effects on the same target sum the (bias*intensity) contributions
// then clamp by the **most restrictive** [max(LowerBound), min(UpperBound)]
// across contributing effects (charter: bounds never widen on accumulation).
//
// Refuses unknown symbol, intensity out of [0,1], duplicate symbol activation
// at same frame, tampered manifest (signature/hash mismatch).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Mse.V1;

public static class MseEvaluator
{
    public const string Ns = "cinema.metaphysics.mse.evaluator";

    public static IReadOnlyDictionary<string, double> ResolveBias(
        SymbolContext       ctx,
        SymbolManifest      manifest)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(manifest);
        ValidateContext(ctx);
        ValidateManifestStructure(manifest);

        var byId = manifest.Operators.ToDictionary(o => o.Id);

        var contrib = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var bounds  = new SortedDictionary<string, (double lo, double hi)>(StringComparer.Ordinal);

        foreach (var act in ctx.Active.OrderBy(a => a.Ordinal))
        {
            if (!byId.TryGetValue(act.Id, out var op))
                throw new InvalidOperationException(Reason($"unknown-symbol|{act.Id}"));

            foreach (var ef in op.Effects)
            {
                ValidateEffect(ef);
                var add = ef.NominalBias * act.Intensity;
                contrib[ef.Target] = (contrib.TryGetValue(ef.Target, out var v) ? v : 0.0) + add;

                if (bounds.TryGetValue(ef.Target, out var b))
                    bounds[ef.Target] = (Math.Max(b.lo, ef.LowerBound), Math.Min(b.hi, ef.UpperBound));
                else
                    bounds[ef.Target] = (ef.LowerBound, ef.UpperBound);
            }
        }

        var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var kv in contrib)
        {
            var (lo, hi) = bounds[kv.Key];
            if (lo > hi)
                throw new InvalidOperationException(Reason($"degenerate-bounds|{kv.Key}|lo={lo}|hi={hi}"));
            result[kv.Key] = Clamp(kv.Value, lo, hi);
        }
        return result;
    }

    public static void ValidateContext(SymbolContext ctx)
    {
        if (string.IsNullOrEmpty(ctx.FrameRef))
            throw new InvalidOperationException(Reason("context-frame-ref-empty"));
        if (ctx.Active is null)
            throw new InvalidOperationException(Reason("context-active-null"));

        var seen = new HashSet<SymbolId>();
        foreach (var a in ctx.Active)
        {
            if (a is null) throw new InvalidOperationException(Reason("activation-null"));
            if ((int)a.Id != a.Ordinal)
                throw new InvalidOperationException(Reason($"activation-ordinal-mismatch|{a.Id}|{a.Ordinal}"));
            if (double.IsNaN(a.Intensity) || double.IsInfinity(a.Intensity))
                throw new InvalidOperationException(Reason($"activation-intensity-non-finite|{a.Intensity}"));
            if (a.Intensity < SymbolActivation.IntensityMin || a.Intensity > SymbolActivation.IntensityMax)
                throw new InvalidOperationException(Reason($"activation-intensity-out-of-range|{a.Intensity}"));
            if (!seen.Add(a.Id))
                throw new InvalidOperationException(Reason($"activation-duplicate|{a.Id}"));
        }
    }

    public static void ValidateManifestStructure(SymbolManifest m)
    {
        if (m.Schema != SymbolManifest.SchemaTag)
            throw new InvalidOperationException(Reason($"manifest-schema-drift|{m.Schema}"));
        if (m.Operators is null || m.Operators.Count == 0)
            throw new InvalidOperationException(Reason("manifest-empty"));
        var seen = new HashSet<SymbolId>();
        var prev = 0;
        foreach (var op in m.Operators)
        {
            if (op is null) throw new InvalidOperationException(Reason("operator-null"));
            if ((int)op.Id != op.Ordinal)
                throw new InvalidOperationException(Reason($"operator-ordinal-mismatch|{op.Id}|{op.Ordinal}"));
            if (op.Ordinal <= prev)
                throw new InvalidOperationException(Reason($"operator-not-strictly-ascending|{op.Ordinal}|prev={prev}"));
            if (!seen.Add(op.Id))
                throw new InvalidOperationException(Reason($"operator-duplicate|{op.Id}"));
            prev = op.Ordinal;
            if (op.Effects is null || op.Effects.Count == 0)
                throw new InvalidOperationException(Reason($"operator-no-effects|{op.Id}"));
        }
    }

    public static void ValidateEffect(SymbolEffect ef)
    {
        if (string.IsNullOrEmpty(ef.Target))
            throw new InvalidOperationException(Reason("effect-target-empty"));
        if (double.IsNaN(ef.NominalBias) || double.IsInfinity(ef.NominalBias))
            throw new InvalidOperationException(Reason($"effect-bias-non-finite|{ef.NominalBias}"));
        if (ef.LowerBound > ef.UpperBound)
            throw new InvalidOperationException(Reason($"effect-bounds-inverted|{ef.LowerBound}>{ef.UpperBound}"));
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : v > hi ? hi : v;

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class SymbolManifestSigner
{
    public const string Ns = "cinema.metaphysics.mse.manifest";

    public static string ComputeContentId(IReadOnlyList<SymbolOperator> operators)
    {
        var sb = new StringBuilder();
        foreach (var op in operators.OrderBy(o => o.Ordinal))
        {
            sb.Append(op.Ordinal).Append(':');
            foreach (var ef in op.Effects.OrderBy(e => e.Target, StringComparer.Ordinal))
            {
                sb.Append(ef.Target).Append('=')
                  .Append(ef.NominalBias.ToString("G17", CultureInfo.InvariantCulture)).Append('@')
                  .Append(ef.LowerBound .ToString("G17", CultureInfo.InvariantCulture)).Append('/')
                  .Append(ef.UpperBound .ToString("G17", CultureInfo.InvariantCulture)).Append(';');
            }
            sb.Append('|');
        }
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    public static SymbolManifest Mint(
        IReadOnlyList<SymbolOperator> operators,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(operators);
        var draft = new SymbolManifest(
            Schema:               SymbolManifest.SchemaTag,
            Operators:            operators,
            ContentIdBlake2b:     ComputeContentId(operators),
            ManifestHashBlake2b:  "",
            SignatureHex:         "");
        MseEvaluator.ValidateManifestStructure(draft);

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

    public static bool Verify(SymbolManifest m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (m.Schema != SymbolManifest.SchemaTag) return false;
        if (string.IsNullOrEmpty(m.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex)) return false;

        try { MseEvaluator.ValidateManifestStructure(m); } catch { return false; }

        var expectedCid = ComputeContentId(m.Operators);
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

    private static byte[] CanonicalJson(SymbolManifest m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     m.Schema);
            w.WriteString("content_id", m.ContentIdBlake2b);
            w.WriteStartArray("operators");
            foreach (var op in m.Operators.OrderBy(o => o.Ordinal))
            {
                w.WriteStartObject();
                w.WriteNumber("ordinal", op.Ordinal);
                w.WriteStartArray("effects");
                foreach (var ef in op.Effects.OrderBy(e => e.Target, StringComparer.Ordinal))
                {
                    w.WriteStartObject();
                    w.WriteString("target", ef.Target);
                    w.WriteNumber("bias",   ef.NominalBias);
                    w.WriteNumber("lo",     ef.LowerBound);
                    w.WriteNumber("hi",     ef.UpperBound);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class MseBiasReceiptSigner
{
    public const string Ns = "cinema.metaphysics.mse.bias-receipt";

    public static MseBiasReceipt Mint(
        SymbolContext   ctx,
        SymbolManifest  manifest,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var resolved = MseEvaluator.ResolveBias(ctx, manifest);
        var sb = new StringBuilder();
        sb.Append(ctx.FrameRef).Append('|').Append(manifest.ContentIdBlake2b).Append('|');
        foreach (var a in ctx.Active.OrderBy(x => x.Ordinal))
            sb.Append(a.Ordinal).Append(':').Append(a.Intensity.ToString("G17", CultureInfo.InvariantCulture)).Append(';');
        var cid = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);

        var draft = new MseBiasReceipt(
            Schema:              MseBiasReceipt.SchemaTag,
            FrameRef:            ctx.FrameRef,
            Active:              ctx.Active,
            ResolvedBias:        resolved,
            ManifestContentId:   manifest.ContentIdBlake2b,
            ContentIdBlake2b:    cid,
            ReceiptHashBlake2b:  "",
            SignatureHex:        "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MseBiasReceipt r, SymbolManifest manifest, BigInteger eExp, BigInteger n)
    {
        if (r is null || manifest is null) return false;
        if (r.Schema != MseBiasReceipt.SchemaTag) return false;
        if (!string.Equals(r.ManifestContentId, manifest.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        IReadOnlyDictionary<string, double> expected;
        try { expected = MseEvaluator.ResolveBias(new SymbolContext(r.FrameRef, r.Active), manifest); }
        catch { return false; }
        if (expected.Count != r.ResolvedBias.Count) return false;
        foreach (var kv in expected)
        {
            if (!r.ResolvedBias.TryGetValue(kv.Key, out var actual)) return false;
            if (Math.Abs(actual - kv.Value) > 1e-12) return false;
        }

        var draft = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(MseBiasReceipt r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",       r.Schema);
            w.WriteString("frame_ref",    r.FrameRef);
            w.WriteString("manifest_cid", r.ManifestContentId);
            w.WriteString("content_id",   r.ContentIdBlake2b);
            w.WriteStartArray("active");
            foreach (var a in r.Active.OrderBy(x => x.Ordinal))
            {
                w.WriteStartObject();
                w.WriteNumber("ordinal",   a.Ordinal);
                w.WriteNumber("intensity", a.Intensity);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartObject("bias");
            foreach (var kv in r.ResolvedBias.OrderBy(k => k.Key, StringComparer.Ordinal))
                w.WriteNumber(kv.Key, kv.Value);
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }
}
