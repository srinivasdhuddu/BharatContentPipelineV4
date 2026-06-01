using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Provenance;

/// <summary>
/// INNOVATION-LOCK Phase 6.2 — C2PA-flavoured provenance manifest.
///
/// We don't ship the full C2PA spec on the wire (out of scope for the
/// Innovation-Lock); we ship a faithful subset:
///   - claim envelope (jobId, version, time, producer, recipeHash,
///     videoHash, primitiveCallCounts)
///   - canonical JSON serialisation (deterministic byte order)
///   - Blake2b-256 digest over the canonical bytes
///   - textbook-RSA signature over the digest (same primitive used by
///     RecipeSigner so the existing verifier toolchain works)
///
/// Two runs of the same job produce byte-equal canonical bytes,
/// identical digests, and (for the same key triple) identical
/// signatures. An external verifier can recover m' = s^e mod n and
/// compare against the recomputed digest.
/// </summary>
public sealed record ProvenanceClaim(
    string JobId,
    string Producer,
    string ManifestVersion,
    string CreatedAtUtc,           // ISO-8601 with "Z"
    string RecipeHashBlake2b,      // hex
    string VideoContentHash,       // hex
    IReadOnlyDictionary<string, int> PrimitiveCallCounts,
    // LEVEL3 Phase 15 — first-class cognitive binding. Default "" preserves
    // backward compat with Level-1 fixtures (no cognitive layer); when set,
    // the canonical JSON includes "cognitiveBundleHash":"<hex>" so the RSA
    // signature structurally covers Level-2 outputs alongside Level-1.
    string CognitiveBundleHash = "",
    string ContentHashBlake2b = "",   // populated by SignClaim
    string SignatureHex = "");        // populated by SignClaim

public sealed record ProvenanceVerification(
    bool HashMatches,
    bool SignatureValid,
    string ExpectedHash,
    string ActualHash,
    string Reason);

public static class ProvenanceManifest
{
    private const string Ns = "VL.cog.provenance";

    /// <summary>
    /// Deterministic UTF-8 canonical JSON of the claim with
    /// hash+signature stripped.
    /// </summary>
    public static byte[] CanonicalJson(ProvenanceClaim claim)
    {
        if (claim is null) throw new ArgumentNullException(nameof(claim));
        var stripped = claim with { ContentHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static ProvenanceClaim SignClaim(ProvenanceClaim claim, BigInteger d, BigInteger n)
    {
        var bytes = CanonicalJson(claim);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);
        return claim with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static ProvenanceVerification Verify(ProvenanceClaim claim, BigInteger e, BigInteger n)
    {
        if (claim is null) throw new ArgumentNullException(nameof(claim));
        if (string.IsNullOrEmpty(claim.ContentHashBlake2b))
            return new ProvenanceVerification(false, false, "", "", $"{Ns} missing hash");
        if (string.IsNullOrEmpty(claim.SignatureHex))
            return new ProvenanceVerification(false, false, claim.ContentHashBlake2b, "", $"{Ns} missing signature");

        var bytes = CanonicalJson(claim);
        var hash = Blake2bHash.Hash(bytes, 32);
        string actualHex = Convert.ToHexString(hash.Digest);
        bool hashOk = string.Equals(actualHex, claim.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase);

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + claim.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, e, n);
        bool sigOk = recovered == expectedMsg;

        return new ProvenanceVerification(hashOk, sigOk,
            ExpectedHash: claim.ContentHashBlake2b, ActualHash: actualHex,
            Reason: $"{Ns} hash={hashOk} sig={sigOk}");
    }
}
