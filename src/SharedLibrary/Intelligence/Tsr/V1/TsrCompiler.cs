// Bharat Cinema OS · Tier 3.6 · TsrCompiler + curve signer + hints signer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Observer.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tsr.V1;

public static class TsrCompiler
{
    public const string Ns = "cinema.metaphysics.tsr.compiler";

    public static (double SubjectiveTime, double Slope) Evaluate(SubjectiveTimeCurve curve, double objectiveTime)
    {
        ArgumentNullException.ThrowIfNull(curve);
        ValidateCurveStructure(curve);

        var knots = curve.Knots;
        if (double.IsNaN(objectiveTime) || double.IsInfinity(objectiveTime))
            throw new InvalidOperationException(Reason($"objective-time-non-finite|{objectiveTime}"));
        if (objectiveTime < knots[0].ObjectiveTime || objectiveTime > knots[^1].ObjectiveTime)
            throw new InvalidOperationException(Reason($"objective-time-out-of-curve|{objectiveTime}"));

        for (var i = 0; i < knots.Count - 1; i++)
        {
            var lo = knots[i];
            var hi = knots[i + 1];
            if (objectiveTime > hi.ObjectiveTime) continue;
            var dObj  = hi.ObjectiveTime  - lo.ObjectiveTime;
            var dSubj = hi.SubjectiveTime - lo.SubjectiveTime;
            var slope = dSubj / dObj;
            var t     = (objectiveTime - lo.ObjectiveTime) / dObj;
            var sub   = lo.SubjectiveTime + t * dSubj;
            return (sub, slope);
        }
        // Exact match at last knot.
        var last  = knots[^1];
        var prev  = knots[^2];
        var lastSlope = (last.SubjectiveTime - prev.SubjectiveTime) / (last.ObjectiveTime - prev.ObjectiveTime);
        return (last.SubjectiveTime, lastSlope);
    }

    public static TsrRenderHints EmitHints(
        SubjectiveTimeCurve curve,
        double              objectiveTime,
        LivedState          observer,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var (subj, slope) = Evaluate(curve, objectiveTime);
        if (observer.ExistentialTension < LivedState.ChannelMin || observer.ExistentialTension > LivedState.ChannelMax
            || double.IsNaN(observer.ExistentialTension) || double.IsInfinity(observer.ExistentialTension))
            throw new InvalidOperationException(Reason($"tension-out-of-range|{observer.ExistentialTension}"));

        var modulated = slope * (1.0 + TsrRenderHints.TensionGainCoefficient * observer.ExistentialTension);
        var blur      = Clamp(modulated,         TsrRenderHints.FactorMin, TsrRenderHints.FactorMax);
        var stretch   = Clamp(modulated,         TsrRenderHints.FactorMin, TsrRenderHints.FactorMax);
        var tempo     = Clamp(1.0 / modulated,   TsrRenderHints.FactorMin, TsrRenderHints.FactorMax);

        return TsrHintsSigner.Mint(curve, objectiveTime, subj, slope, modulated, blur, stretch, tempo, d, eExp, n);
    }

    public static void ValidateCurveStructure(SubjectiveTimeCurve c)
    {
        if (c.Schema != SubjectiveTimeCurve.SchemaTag)
            throw new InvalidOperationException(Reason($"curve-schema-drift|{c.Schema}"));
        if (string.IsNullOrEmpty(c.CharacterId))
            throw new InvalidOperationException(Reason("character-id-empty"));
        if (c.Knots is null || c.Knots.Count < SubjectiveTimeCurve.MinKnots)
            throw new InvalidOperationException(Reason($"knots-insufficient|{c.Knots?.Count ?? 0}"));
        for (var i = 0; i < c.Knots.Count; i++)
        {
            var k = c.Knots[i];
            if (k is null) throw new InvalidOperationException(Reason($"knot-null|{i}"));
            if (double.IsNaN(k.ObjectiveTime) || double.IsInfinity(k.ObjectiveTime))
                throw new InvalidOperationException(Reason($"knot-obj-non-finite|{i}"));
            if (double.IsNaN(k.SubjectiveTime) || double.IsInfinity(k.SubjectiveTime))
                throw new InvalidOperationException(Reason($"knot-subj-non-finite|{i}"));
            if (i > 0)
            {
                var p = c.Knots[i - 1];
                if (k.ObjectiveTime  <= p.ObjectiveTime)
                    throw new InvalidOperationException(Reason($"knot-obj-not-strictly-ascending|{i}|prev={p.ObjectiveTime}|cur={k.ObjectiveTime}"));
                if (k.SubjectiveTime <  p.SubjectiveTime)
                    throw new InvalidOperationException(Reason($"knot-subj-not-non-decreasing|{i}|prev={p.SubjectiveTime}|cur={k.SubjectiveTime}"));
            }
        }
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : v > hi ? hi : v;

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class TsrCurveSigner
{
    public const string Ns = "cinema.metaphysics.tsr.curve";

    public static string ComputeContentId(string characterId, IReadOnlyList<SubjectiveTimeKnot> knots)
    {
        var sb = new StringBuilder();
        sb.Append(characterId).Append('|');
        foreach (var k in knots)
            sb.Append(k.ObjectiveTime .ToString("G17", CultureInfo.InvariantCulture)).Append(':')
              .Append(k.SubjectiveTime.ToString("G17", CultureInfo.InvariantCulture)).Append(';');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    public static SubjectiveTimeCurve Mint(
        string characterId,
        IReadOnlyList<SubjectiveTimeKnot> knots,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var draft = new SubjectiveTimeCurve(
            Schema:           SubjectiveTimeCurve.SchemaTag,
            CharacterId:      characterId,
            Knots:            knots,
            ContentIdBlake2b: ComputeContentId(characterId, knots),
            CurveHashBlake2b: "",
            SignatureHex:     "");
        TsrCompiler.ValidateCurveStructure(draft);

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CurveHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SubjectiveTimeCurve c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (c.Schema != SubjectiveTimeCurve.SchemaTag) return false;
        try { TsrCompiler.ValidateCurveStructure(c); } catch { return false; }
        if (!string.Equals(ComputeContentId(c.CharacterId, c.Knots), c.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = c with { CurveHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CurveHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(SubjectiveTimeCurve c)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",       c.Schema);
            w.WriteString("character_id", c.CharacterId);
            w.WriteString("content_id",   c.ContentIdBlake2b);
            w.WriteStartArray("knots");
            foreach (var k in c.Knots)
            {
                w.WriteStartObject();
                w.WriteNumber("t_obj",  k.ObjectiveTime);
                w.WriteNumber("t_subj", k.SubjectiveTime);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }
}

public static class TsrHintsSigner
{
    public const string Ns = "cinema.metaphysics.tsr.hints";

    public static TsrRenderHints Mint(
        SubjectiveTimeCurve curve,
        double objectiveTime,
        double subjectiveTime,
        double rawSlope,
        double modulatedSlope,
        double motionBlurFactor,
        double soundStretchFactor,
        double cutTempoMultiplier,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var key = string.Join("|", new[]
        {
            curve.CharacterId,
            curve.ContentIdBlake2b,
            objectiveTime     .ToString("G17", CultureInfo.InvariantCulture),
            subjectiveTime    .ToString("G17", CultureInfo.InvariantCulture),
            rawSlope          .ToString("G17", CultureInfo.InvariantCulture),
            modulatedSlope    .ToString("G17", CultureInfo.InvariantCulture),
            motionBlurFactor  .ToString("G17", CultureInfo.InvariantCulture),
            soundStretchFactor.ToString("G17", CultureInfo.InvariantCulture),
            cutTempoMultiplier.ToString("G17", CultureInfo.InvariantCulture),
        });
        var cid = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);

        var draft = new TsrRenderHints(
            Schema:              TsrRenderHints.SchemaTag,
            CharacterId:         curve.CharacterId,
            ObjectiveTime:       objectiveTime,
            SubjectiveTime:      subjectiveTime,
            RawSlope:            rawSlope,
            ModulatedSlope:      modulatedSlope,
            MotionBlurFactor:    motionBlurFactor,
            SoundStretchFactor:  soundStretchFactor,
            CutTempoMultiplier:  cutTempoMultiplier,
            CurveContentId:      curve.ContentIdBlake2b,
            ContentIdBlake2b:    cid,
            HintsHashBlake2b:    "",
            SignatureHex:        "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            HintsHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TsrRenderHints r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != TsrRenderHints.SchemaTag) return false;
        if (r.MotionBlurFactor   < TsrRenderHints.FactorMin || r.MotionBlurFactor   > TsrRenderHints.FactorMax) return false;
        if (r.SoundStretchFactor < TsrRenderHints.FactorMin || r.SoundStretchFactor > TsrRenderHints.FactorMax) return false;
        if (r.CutTempoMultiplier < TsrRenderHints.FactorMin || r.CutTempoMultiplier > TsrRenderHints.FactorMax) return false;

        var draft = r with { HintsHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.HintsHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(TsrRenderHints r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",         r.Schema);
            w.WriteString("character_id",   r.CharacterId);
            w.WriteString("curve_cid",      r.CurveContentId);
            w.WriteString("content_id",     r.ContentIdBlake2b);
            w.WriteNumber("t_obj",          r.ObjectiveTime);
            w.WriteNumber("t_subj",         r.SubjectiveTime);
            w.WriteNumber("raw_slope",      r.RawSlope);
            w.WriteNumber("mod_slope",      r.ModulatedSlope);
            w.WriteNumber("motion_blur",    r.MotionBlurFactor);
            w.WriteNumber("sound_stretch",  r.SoundStretchFactor);
            w.WriteNumber("cut_tempo",      r.CutTempoMultiplier);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }
}
