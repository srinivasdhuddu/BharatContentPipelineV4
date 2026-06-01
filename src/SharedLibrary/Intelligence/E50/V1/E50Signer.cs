// E50 — ACS + Disc + CPBR signers + trio attestation.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.E50.V1;

internal static class E50Json
{
    public static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };
}

public static class AcsResonanceScoreSigner
{
    public const string Ns = "cinema.acs.resonance";

    public static AcsResonanceScore Assemble(int beatIndex, int score, string moodTensorHash)
    {
        if (beatIndex < 0) throw new InvalidOperationException(Reason("beat-index-negative"));
        if (score < 0 || score > 1000) throw new InvalidOperationException(Reason("score-out-of-range"));
        if (string.IsNullOrEmpty(moodTensorHash)) throw new InvalidOperationException(Reason("mood-tensor-hash-empty"));
        return new AcsResonanceScore(AcsResonanceScore.SchemaTag, beatIndex, score, moodTensorHash, "", "");
    }

    private static byte[] CanonicalJson(AcsResonanceScore r)
    {
        var stripped = r with { AcsHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, E50Json.Opts());
        return ms.ToArray();
    }

    public static AcsResonanceScore Sign(AcsResonanceScore r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with { AcsHashBlake2b = Convert.ToHexString(hash.Digest), SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(AcsResonanceScore r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.AcsHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AcsHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string d) => $"{Ns}|{d}";
}

public static class DiscoveryNoveltySigner
{
    public const string Ns = "cinema.disc.novelty";

    public static DiscoveryNovelty Assemble(string noveltyTag, string grammarHash, int rarity)
    {
        if (string.IsNullOrWhiteSpace(noveltyTag)) throw new InvalidOperationException(Reason("novelty-tag-empty"));
        if (string.IsNullOrEmpty(grammarHash)) throw new InvalidOperationException(Reason("grammar-hash-empty"));
        if (rarity < 0 || rarity > 1000) throw new InvalidOperationException(Reason("rarity-out-of-range"));
        return new DiscoveryNovelty(DiscoveryNovelty.SchemaTag, noveltyTag, grammarHash, rarity, "", "");
    }

    private static byte[] CanonicalJson(DiscoveryNovelty r)
    {
        var stripped = r with { DiscoveryHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, E50Json.Opts());
        return ms.ToArray();
    }

    public static DiscoveryNovelty Sign(DiscoveryNovelty r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with { DiscoveryHashBlake2b = Convert.ToHexString(hash.Digest), SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(DiscoveryNovelty r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.DiscoveryHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.DiscoveryHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string d) => $"{Ns}|{d}";
}

public static class CpbrPhysicsBendSigner
{
    public const string Ns = "cinema.cpbr.physics";

    public static CpbrPhysicsBend Assemble(int beatIndex, CpbrEmotionAxis e, CpbrBendKind b, int magnitude)
    {
        if (beatIndex < 0) throw new InvalidOperationException(Reason("beat-index-negative"));
        if (magnitude < 0 || magnitude > 1000) throw new InvalidOperationException(Reason("magnitude-out-of-range"));
        // Canonical emotion→bend mapping enforced.
        var ok = (e, b) switch
        {
            (CpbrEmotionAxis.Sadness, CpbrBendKind.Gravity) => true,
            (CpbrEmotionAxis.Hope, CpbrBendKind.Wind) => true,
            (CpbrEmotionAxis.Fear, CpbrBendKind.Depth) => true,
            _ => false,
        };
        if (!ok) throw new InvalidOperationException(Reason("emotion-bend-mapping-non-canonical"));
        return new CpbrPhysicsBend(CpbrPhysicsBend.SchemaTag, beatIndex, e, b, magnitude, "", "");
    }

    private static byte[] CanonicalJson(CpbrPhysicsBend r)
    {
        var stripped = r with { PhysicsHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, E50Json.Opts());
        return ms.ToArray();
    }

    public static CpbrPhysicsBend Sign(CpbrPhysicsBend r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with { PhysicsHashBlake2b = Convert.ToHexString(hash.Digest), SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(CpbrPhysicsBend r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.PhysicsHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PhysicsHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string d) => $"{Ns}|{d}";
}

public static class E50TrioAttestationSigner
{
    public const string Ns = "cinema.e50.trio";

    public static E50TrioAttestation Assemble(
        int beatIndex, AcsResonanceScore acs, DiscoveryNovelty disc, CpbrPhysicsBend cpbr,
        BigInteger eExp, BigInteger n)
    {
        if (beatIndex < 0) throw new InvalidOperationException(Reason("beat-index-negative"));
        if (!AcsResonanceScoreSigner.Verify(acs, eExp, n)) throw new InvalidOperationException(Reason("acs-unsigned"));
        if (!DiscoveryNoveltySigner.Verify(disc, eExp, n)) throw new InvalidOperationException(Reason("disc-unsigned"));
        if (!CpbrPhysicsBendSigner.Verify(cpbr, eExp, n)) throw new InvalidOperationException(Reason("cpbr-unsigned"));
        if (acs.BeatIndex != beatIndex) throw new InvalidOperationException(Reason("acs-beat-index-mismatch"));
        if (cpbr.BeatIndex != beatIndex) throw new InvalidOperationException(Reason("cpbr-beat-index-mismatch"));

        var sb = new StringBuilder();
        sb.Append("cinema.e50.trio.merkle:")
          .Append(acs.AcsHashBlake2b).Append('|')
          .Append(disc.DiscoveryHashBlake2b).Append('|')
          .Append(cpbr.PhysicsHashBlake2b);
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new E50TrioAttestation(
            E50TrioAttestation.SchemaTag, beatIndex, acs, disc, cpbr,
            Convert.ToHexString(merkle.Digest), "", "");
    }

    private static byte[] CanonicalJson(E50TrioAttestation r)
    {
        var stripped = r with { AttestationHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, E50Json.Opts());
        return ms.ToArray();
    }

    public static E50TrioAttestation Sign(E50TrioAttestation r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with { AttestationHashBlake2b = Convert.ToHexString(hash.Digest), SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(E50TrioAttestation r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.AttestationHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AttestationHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string d) => $"{Ns}|{d}";
}
