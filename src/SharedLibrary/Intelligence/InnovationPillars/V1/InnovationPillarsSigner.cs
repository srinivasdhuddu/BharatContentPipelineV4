// E12 — Innovation Pillars signers.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.InnovationPillars.V1;

public static class InnovationPillarProofSigner
{
    public const string Ns = "cinema.innovation.pillar";

    public static InnovationPillarProof Assemble(
        InnovationPillarKind pillar, int samples, int passes, string evidenceHash)
    {
        if (samples <= 0) throw new InvalidOperationException(Reason("samples-evaluated-non-positive"));
        if (passes < 0) throw new InvalidOperationException(Reason("samples-passed-negative"));
        if (passes > samples) throw new InvalidOperationException(Reason("samples-passed-exceeds-evaluated"));
        if (string.IsNullOrEmpty(evidenceHash)) throw new InvalidOperationException(Reason("evidence-hash-empty"));
        return new InnovationPillarProof(
            InnovationPillarProof.SchemaTag, pillar, samples, passes, evidenceHash, "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(InnovationPillarProof r)
    {
        var stripped = r with { PillarProofHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static InnovationPillarProof Sign(InnovationPillarProof r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PillarProofHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(InnovationPillarProof r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.PillarProofHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PillarProofHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class InnovationPillarsAttestationSigner
{
    public const string Ns = "cinema.innovation.pillars";

    private static readonly InnovationPillarKind[] Canonical =
    {
        InnovationPillarKind.RouterFiveOfFive,
        InnovationPillarKind.HashKeyedReuse,
        InnovationPillarKind.ShortCircuitPlanner,
        InnovationPillarKind.CohortLearner,
        InnovationPillarKind.OpZero,
    };

    public static InnovationPillarsAttestation Assemble(
        int totalSamples, ImmutableArray<InnovationPillarProof> pillars,
        BigInteger eExp, BigInteger n)
    {
        if (totalSamples <= 0) throw new InvalidOperationException(Reason("total-samples-non-positive"));
        if (pillars.IsDefault) throw new InvalidOperationException(Reason("pillars-default"));
        if (pillars.Length != 5) throw new InvalidOperationException(Reason("pillars-not-five"));

        var seen = new System.Collections.Generic.HashSet<InnovationPillarKind>();
        foreach (var p in pillars)
        {
            if (!InnovationPillarProofSigner.Verify(p, eExp, n))
                throw new InvalidOperationException(Reason("pillar-unsigned"));
            if (!seen.Add(p.Pillar)) throw new InvalidOperationException(Reason("pillar-duplicate"));
            if (p.SamplesEvaluated != totalSamples)
                throw new InvalidOperationException(Reason("pillar-sample-count-mismatch"));
        }
        for (int i = 0; i < Canonical.Length; i++)
            if (pillars[i].Pillar != Canonical[i])
                throw new InvalidOperationException(Reason("pillar-order-non-canonical"));

        var sb = new StringBuilder();
        sb.Append("cinema.innovation.pillars.merkle:").Append(pillars.Length);
        foreach (var p in pillars) sb.Append('|').Append(p.PillarProofHashBlake2b);
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new InnovationPillarsAttestation(
            InnovationPillarsAttestation.SchemaTag,
            totalSamples, pillars,
            Convert.ToHexString(merkle.Digest), "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(InnovationPillarsAttestation r)
    {
        var stripped = r with { AttestationHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static InnovationPillarsAttestation Sign(InnovationPillarsAttestation r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AttestationHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(InnovationPillarsAttestation r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.AttestationHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AttestationHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
