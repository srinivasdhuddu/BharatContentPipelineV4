// Bharat Cinema OS · Tier 4.3 · Directive + Receipt signers + Enforcer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.NarrativeKernel.V1;

public static class RenderBeatDirectiveSigner
{
    public const string Ns = "cinema.narrative.kernel.directive";

    public static string ComputeContentId(
        long beatIndex,
        StoryArchetype archetype,
        IReadOnlyList<EmotionFieldId> required,
        IReadOnlyList<EmotionFieldId> prohibited,
        IReadOnlyList<string> constraints)
    {
        var sb = new StringBuilder();
        sb.Append(beatIndex).Append('|').Append((int)archetype).Append('|');
        foreach (var r in required.Select(x => (int)x).OrderBy(x => x))   sb.Append('R').Append(r).Append(',');
        sb.Append('|');
        foreach (var p in prohibited.Select(x => (int)x).OrderBy(x => x)) sb.Append('P').Append(p).Append(',');
        sb.Append('|');
        foreach (var c in constraints.OrderBy(s => s, StringComparer.Ordinal)) sb.Append(c).Append(';');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    public static RenderBeatDirective Mint(
        long beatIndex,
        StoryArchetype archetype,
        IReadOnlyList<EmotionFieldId> requiredRasas,
        IReadOnlyList<EmotionFieldId> prohibitedRasas,
        IReadOnlyList<string> constraintTokens,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ValidateInputs(beatIndex, archetype, requiredRasas, prohibitedRasas, constraintTokens);

        var draftNoIds = new RenderBeatDirective(
            Schema:               RenderBeatDirective.SchemaTag,
            BeatIndex:            beatIndex,
            Archetype:            archetype,
            ArchetypeOrdinal:     (int)archetype,
            RequiredRasas:        requiredRasas,
            ProhibitedRasas:      prohibitedRasas,
            ConstraintTokens:     constraintTokens,
            ContentIdBlake2b:     "",
            DirectiveHashBlake2b: "",
            SignatureHex:         "");

        var cid   = ComputeContentId(beatIndex, archetype, requiredRasas, prohibitedRasas, constraintTokens);
        var draft = draftNoIds with { ContentIdBlake2b = cid };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            DirectiveHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RenderBeatDirective dr, BigInteger eExp, BigInteger n)
    {
        if (dr is null) return false;
        if (dr.Schema != RenderBeatDirective.SchemaTag) return false;
        if ((int)dr.Archetype != dr.ArchetypeOrdinal) return false;
        try { ValidateInputs(dr.BeatIndex, dr.Archetype, dr.RequiredRasas, dr.ProhibitedRasas, dr.ConstraintTokens); }
        catch { return false; }
        var expectedCid = ComputeContentId(dr.BeatIndex, dr.Archetype, dr.RequiredRasas, dr.ProhibitedRasas, dr.ConstraintTokens);
        if (!string.Equals(expectedCid, dr.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = dr with { DirectiveHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), dr.DirectiveHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(dr.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    public static void ValidateInputs(
        long beatIndex,
        StoryArchetype archetype,
        IReadOnlyList<EmotionFieldId> required,
        IReadOnlyList<EmotionFieldId> prohibited,
        IReadOnlyList<string> constraints)
    {
        if (beatIndex < 0)
            throw new InvalidOperationException(Reason($"beat-index-negative|{beatIndex}"));
        if (!Enum.IsDefined(typeof(StoryArchetype), archetype))
            throw new InvalidOperationException(Reason($"archetype-undefined|{archetype}"));
        if (required is null || prohibited is null || constraints is null)
            throw new InvalidOperationException(Reason("null-collection"));

        foreach (var r in required)
        {
            if (!Enum.IsDefined(typeof(EmotionFieldId), r))
                throw new InvalidOperationException(Reason($"required-rasa-undef|{r}"));
        }
        foreach (var p in prohibited)
        {
            if (!Enum.IsDefined(typeof(EmotionFieldId), p))
                throw new InvalidOperationException(Reason($"prohibited-rasa-undef|{p}"));
        }

        var reqSet = new HashSet<EmotionFieldId>(required);
        if (reqSet.Count != required.Count)
            throw new InvalidOperationException(Reason("required-rasas-duplicate"));
        var prohSet = new HashSet<EmotionFieldId>(prohibited);
        if (prohSet.Count != prohibited.Count)
            throw new InvalidOperationException(Reason("prohibited-rasas-duplicate"));

        if (reqSet.Overlaps(prohSet))
            throw new InvalidOperationException(Reason("required-prohibited-overlap"));

        foreach (var c in constraints)
        {
            if (string.IsNullOrWhiteSpace(c))
                throw new InvalidOperationException(Reason("constraint-blank"));
        }
    }

    private static byte[] CanonicalJson(RenderBeatDirective dr)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",      dr.Schema);
            w.WriteNumber("beat",        dr.BeatIndex);
            w.WriteNumber("archetype",   dr.ArchetypeOrdinal);
            w.WriteString("content_id",  dr.ContentIdBlake2b);
            w.WriteStartArray("required");
            foreach (var r in dr.RequiredRasas.Select(x => (int)x).OrderBy(x => x)) w.WriteNumberValue(r);
            w.WriteEndArray();
            w.WriteStartArray("prohibited");
            foreach (var p in dr.ProhibitedRasas.Select(x => (int)x).OrderBy(x => x)) w.WriteNumberValue(p);
            w.WriteEndArray();
            w.WriteStartArray("constraints");
            foreach (var c in dr.ConstraintTokens.OrderBy(s => s, StringComparer.Ordinal)) w.WriteStringValue(c);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class NarrationReceiptSigner
{
    public const string Ns = "cinema.narrative.kernel.receipt";

    public static NarrationReceipt Mint(
        RenderBeatDirective directive,
        string renderedTextSha256,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(directive);
        if (string.IsNullOrEmpty(directive.ContentIdBlake2b))
            throw new InvalidOperationException(Reason("directive-cid-empty"));
        if (string.IsNullOrEmpty(renderedTextSha256))
            throw new InvalidOperationException(Reason("text-sha256-empty"));

        var key = string.Join("|",
            directive.BeatIndex.ToString(CultureInfo.InvariantCulture),
            directive.ContentIdBlake2b,
            renderedTextSha256);
        var cid = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);

        var draft = new NarrationReceipt(
            Schema:             NarrationReceipt.SchemaTag,
            BeatIndex:          directive.BeatIndex,
            DirectiveContentId: directive.ContentIdBlake2b,
            RenderedTextSha256: renderedTextSha256,
            ContentIdBlake2b:   cid,
            ReceiptHashBlake2b: "",
            SignatureHex:       "");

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

    public static bool Verify(NarrationReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != NarrationReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.DirectiveContentId)) return false;
        if (string.IsNullOrEmpty(r.RenderedTextSha256)) return false;

        var draft = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(NarrationReceipt r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",        r.Schema);
            w.WriteNumber("beat",          r.BeatIndex);
            w.WriteString("directive_cid", r.DirectiveContentId);
            w.WriteString("text_sha256",   r.RenderedTextSha256);
            w.WriteString("content_id",    r.ContentIdBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class NarrativeKernelEnforcer
{
    public const string Ns = "cinema.narrative.kernel.enforcer";

    /// <summary>
    /// Validates that the narration receipt was minted in response to the
    /// supplied directive: directive content-id must match receipt's
    /// claimed DirectiveContentId, and both must individually verify.
    /// </summary>
    public static bool EnforceProvenance(
        RenderBeatDirective directive,
        NarrationReceipt    receipt,
        BigInteger eExp, BigInteger n)
    {
        if (directive is null || receipt is null) return false;
        if (!RenderBeatDirectiveSigner.Verify(directive, eExp, n)) return false;
        if (!NarrationReceiptSigner   .Verify(receipt,   eExp, n)) return false;
        if (!string.Equals(directive.ContentIdBlake2b, receipt.DirectiveContentId, StringComparison.Ordinal)) return false;
        if (directive.BeatIndex != receipt.BeatIndex) return false;
        return true;
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
