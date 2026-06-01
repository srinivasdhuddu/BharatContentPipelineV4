// Bharat Cinema OS - Epic CTVE-6 - CtveDemoGate.
// I4 binding for the CTVE layer. The I4 EEVEE-Next runner is
// REQUIRED to call Authorise(...) BEFORE invoking ffmpeg mp4
// assembly. The gate:
//   1. Verifies all five CTVE signatures (the 4 guard receipts
//      and the CinematicIntegrityScoreReceipt) against the
//      caller-supplied public key (eExp, n).
//   2. Cross-checks that the score receipt's six embedded
//      upstream hashes match the four guard receipts' actual
//      GuardHashBlake2b values (no spliced bundles).
//   3. Asserts every guard's Pass flag is true and the score
//      bundle Pass flag is true.
//   4. Asserts every receipt's BeatId == caller-supplied
//      beatId.
// Any failure throws CtveGuardFailedException carrying the
// failing guard's name and reason. Success emits a SIGNED
// CtveDemoAuthorisationReceipt that I4 records alongside the
// final mp4.
//
// Ns cinema.ctve.gate. Pure-static, deterministic, no I/O.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ctve.V1;

public static class CtveDemoGate
{
    public const string Ns = "cinema.ctve.gate";

    public static CtveDemoAuthorisationReceipt Authorise(
        string beatId,
        PHashGuardReceipt phash,
        MotionLivenessReceipt motion,
        LipsyncTruthReceipt lipsync,
        EnvironmentReactivityReceipt environment,
        CinematicIntegrityScoreReceipt score,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(beatId))
            throw new CtveGuardFailedException("input", Reason("beat-id-empty"));
        ArgumentNullException.ThrowIfNull(phash);
        ArgumentNullException.ThrowIfNull(motion);
        ArgumentNullException.ThrowIfNull(lipsync);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(score);

        // (1) Beat binding on every receipt.
        AssertBeat("phash", phash.BeatId, beatId);
        AssertBeat("motion", motion.BeatId, beatId);
        AssertBeat("lipsync", lipsync.BeatId, beatId);
        AssertBeat("environment", environment.BeatId, beatId);
        AssertBeat("score", score.BeatId, beatId);

        // (2) Signature verification on every receipt.
        if (!PlaceholderPHashGuard.Verify(phash, eExp, n))
            throw new CtveGuardFailedException("phash", Reason("signature-invalid|phash"));
        if (!MotionLivenessGuard.Verify(motion, eExp, n))
            throw new CtveGuardFailedException("motion", Reason("signature-invalid|motion"));
        if (!LipsyncTruthGuard.Verify(lipsync, eExp, n))
            throw new CtveGuardFailedException("lipsync", Reason("signature-invalid|lipsync"));
        if (!EnvironmentReactivityGuard.Verify(environment, eExp, n))
            throw new CtveGuardFailedException("environment", Reason("signature-invalid|environment"));
        if (!CinematicIntegrityScorer.Verify(score, eExp, n))
            throw new CtveGuardFailedException("score", Reason("signature-invalid|score"));

        // (3) Hash cross-binding: the score's recorded upstream hashes
        //     must equal the actual guard hashes (no spliced bundles).
        if (!string.Equals(score.PHashGuardHashBlake2b, phash.GuardHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new CtveGuardFailedException("score", Reason($"score-hash-mismatch|guard=phash|score={score.PHashGuardHashBlake2b}|actual={phash.GuardHashBlake2b}"));
        if (!string.Equals(score.MotionGuardHashBlake2b, motion.GuardHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new CtveGuardFailedException("score", Reason($"score-hash-mismatch|guard=motion|score={score.MotionGuardHashBlake2b}|actual={motion.GuardHashBlake2b}"));
        if (!string.Equals(score.LipsyncGuardHashBlake2b, lipsync.GuardHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new CtveGuardFailedException("score", Reason($"score-hash-mismatch|guard=lipsync|score={score.LipsyncGuardHashBlake2b}|actual={lipsync.GuardHashBlake2b}"));
        if (!string.Equals(score.EnvironmentGuardHashBlake2b, environment.GuardHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new CtveGuardFailedException("score", Reason($"score-hash-mismatch|guard=environment|score={score.EnvironmentGuardHashBlake2b}|actual={environment.GuardHashBlake2b}"));

        // (4) Pass flags. Each guard MUST Pass; bundle MUST Pass.
        if (!phash.Pass)       throw new CtveGuardFailedException("phash",       phash.Reason);
        if (!motion.Pass)      throw new CtveGuardFailedException("motion",      motion.Reason);
        if (!lipsync.Pass)     throw new CtveGuardFailedException("lipsync",     lipsync.Reason);
        if (!environment.Pass) throw new CtveGuardFailedException("environment", environment.Reason);
        if (!score.Pass)       throw new CtveGuardFailedException("score",       score.Reason);

        var draft = new CtveDemoAuthorisationReceipt(
            Schema: CtveDemoAuthorisationReceipt.SchemaTag,
            BeatId: beatId,
            PHashGuardHashBlake2b: phash.GuardHashBlake2b,
            MotionGuardHashBlake2b: motion.GuardHashBlake2b,
            LipsyncGuardHashBlake2b: lipsync.GuardHashBlake2b,
            EnvironmentGuardHashBlake2b: environment.GuardHashBlake2b,
            ScoreHashBlake2b: score.ScoreHashBlake2b,
            Aggregate: score.Aggregate,
            IntegrityFloor: score.IntegrityFloor,
            Reason: Reason($"authorised|aggregate={score.Aggregate.ToString("F6", CultureInfo.InvariantCulture)}|floor={score.IntegrityFloor.ToString("F6", CultureInfo.InvariantCulture)}"),
            AuthorisationHashBlake2b: "",
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    public static CtveDemoAuthorisationReceipt Sign(CtveDemoAuthorisationReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AuthorisationHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CtveDemoAuthorisationReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.AuthorisationHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AuthorisationHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] CanonicalJson(CtveDemoAuthorisationReceipt r)
    {
        var stripped = r with { AuthorisationHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    private static void AssertBeat(string label, string actual, string expected)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
            throw new CtveGuardFailedException(label,
                Reason($"beat-mismatch|input={label}|expected={expected}|got={actual}"));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
