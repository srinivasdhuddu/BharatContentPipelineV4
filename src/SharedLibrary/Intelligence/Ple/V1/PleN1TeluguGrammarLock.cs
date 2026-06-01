// Bharat Cinema OS - Epic L5.
// PLE N1 Telugu grammar LOCK. Locks the per-axis canonical values
// for nativity lane N1 (Telugu) grounded in
// docs/visual-identity-reference-board.md (6/8 working refs Telugu;
// slow narrator-led pacing; wide pauses; devotional/mythology
// anchor; T2/T7 critical-path). Ships:
//   - canonical N1 grammar packet builder
//   - signed audit verdict (any packet claiming N1 must match the
//     locked values per axis; audit emits explicit FailedAxis)
// D11 partial retire scoped to N1. Other 16 lanes parked
// (post-launch per launch plan).

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ple.V1;

public static class PleN1TeluguGrammarLock
{
    public const string Ns = "cinema.ple.grammar.n1";

    /// <summary>Canonical N1 (Telugu) nativity axis tag.</summary>
    public const string NativityAxisTag = "N1-telugu";

    // Locked N1 Telugu values. Sources, per axis:
    //  - GestureRhythm 0.40: slow contemplative narration, gestures
    //    sparse (reference-board: "Slow contemplative narration;
    //    long pauses; voice-driven progression").
    //  - EyeContactNorm 0.55: narrator-led mid-frequency direct
    //    gaze (no stare contest, no avoidance).
    //  - SilenceBehaviour 0.70: wide pauses are honoured between
    //    moral beats (reference-board: "wide pauses").
    //  - DevotionalIntensity 0.85: T2-Devotional + T7-Mythology
    //    are the anchor critical-path categories (board §3).
    //  - CinematicTiming 0.30: pace <=0.9 of base, ~9-17 sec/shot
    //    (board §3; aligns with VoicePreset.History pace 0.88).
    public const double LockedGestureRhythm = 0.40;
    public const double LockedEyeContactNorm = 0.55;
    public const double LockedSilenceBehaviour = 0.70;
    public const double LockedDevotionalIntensity = 0.85;
    public const double LockedCinematicTiming = 0.30;

    /// <summary>
    /// Tolerance for double equality between expected and observed
    /// per-axis values. Values are stored in canonical JSON; we
    /// want exact bit-identical replay, so tolerance is 0.
    /// </summary>
    public const double Tolerance = 0.0;

    /// <summary>
    /// Build the canonical (unsigned) N1 Telugu grammar packet.
    /// Caller signs via <see cref="PleGrammarSigner.Sign"/>.
    /// </summary>
    public static PleGrammarPacket BuildLocked() =>
        PleGrammarSigner.Assemble(
            nativityAxisTag: NativityAxisTag,
            gestureRhythm: LockedGestureRhythm,
            eyeContactNorm: LockedEyeContactNorm,
            silenceBehaviour: LockedSilenceBehaviour,
            devotionalIntensity: LockedDevotionalIntensity,
            cinematicTiming: LockedCinematicTiming);

    /// <summary>
    /// True when every axis of <paramref name="packet"/> matches the
    /// locked N1 values AND the nativity tag is N1-telugu. Pure
    /// scalar check; does NOT verify the signature.
    /// </summary>
    public static bool MatchesLocked(PleGrammarPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        return string.Equals(packet.NativityAxisTag, NativityAxisTag, StringComparison.Ordinal)
            && Eq(packet.GestureRhythm, LockedGestureRhythm)
            && Eq(packet.EyeContactNorm, LockedEyeContactNorm)
            && Eq(packet.SilenceBehaviour, LockedSilenceBehaviour)
            && Eq(packet.DevotionalIntensity, LockedDevotionalIntensity)
            && Eq(packet.CinematicTiming, LockedCinematicTiming);
    }

    private static bool Eq(double a, double b) => Math.Abs(a - b) <= Tolerance;

    /// <summary>
    /// Verify <paramref name="packet"/> is signed, then audit it
    /// axis-by-axis against the locked N1 values, then return a
    /// SIGNED audit receipt. Throws on unsigned packet / invalid
    /// signature - never silent fallback.
    /// </summary>
    public static PleN1TeluguGrammarAuditReceipt Audit(
        PleGrammarPacket packet,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(packet);

        if (string.IsNullOrEmpty(packet.SignatureHex)
            || string.IsNullOrEmpty(packet.PacketHashBlake2b))
            throw new InvalidOperationException(Reason("packet-unsigned"));

        if (!PleGrammarSigner.Verify(packet, eExp, n))
            throw new InvalidOperationException(Reason("packet-signature-invalid"));

        var sourceHashHex = packet.PacketHashBlake2b;

        // Axis walk (deterministic order).
        string failedAxis = PleN1TeluguGrammarAuditReceipt.AxisNone;
        string reason = $"{Ns}|matches-locked";

        if (!string.Equals(packet.NativityAxisTag, NativityAxisTag, StringComparison.Ordinal))
        {
            failedAxis = PleN1TeluguGrammarAuditReceipt.AxisNativityTag;
            reason = Reason($"nativity-tag-mismatch:expected={NativityAxisTag}:observed={packet.NativityAxisTag}");
        }
        else if (!Eq(packet.GestureRhythm, LockedGestureRhythm))
        {
            failedAxis = PleN1TeluguGrammarAuditReceipt.AxisGestureRhythm;
            reason = Reason($"gesture-rhythm-mismatch:expected={LockedGestureRhythm.ToString("R", CultureInfo.InvariantCulture)}:observed={packet.GestureRhythm.ToString("R", CultureInfo.InvariantCulture)}");
        }
        else if (!Eq(packet.EyeContactNorm, LockedEyeContactNorm))
        {
            failedAxis = PleN1TeluguGrammarAuditReceipt.AxisEyeContactNorm;
            reason = Reason($"eye-contact-norm-mismatch:expected={LockedEyeContactNorm.ToString("R", CultureInfo.InvariantCulture)}:observed={packet.EyeContactNorm.ToString("R", CultureInfo.InvariantCulture)}");
        }
        else if (!Eq(packet.SilenceBehaviour, LockedSilenceBehaviour))
        {
            failedAxis = PleN1TeluguGrammarAuditReceipt.AxisSilenceBehaviour;
            reason = Reason($"silence-behaviour-mismatch:expected={LockedSilenceBehaviour.ToString("R", CultureInfo.InvariantCulture)}:observed={packet.SilenceBehaviour.ToString("R", CultureInfo.InvariantCulture)}");
        }
        else if (!Eq(packet.DevotionalIntensity, LockedDevotionalIntensity))
        {
            failedAxis = PleN1TeluguGrammarAuditReceipt.AxisDevotionalIntensity;
            reason = Reason($"devotional-intensity-mismatch:expected={LockedDevotionalIntensity.ToString("R", CultureInfo.InvariantCulture)}:observed={packet.DevotionalIntensity.ToString("R", CultureInfo.InvariantCulture)}");
        }
        else if (!Eq(packet.CinematicTiming, LockedCinematicTiming))
        {
            failedAxis = PleN1TeluguGrammarAuditReceipt.AxisCinematicTiming;
            reason = Reason($"cinematic-timing-mismatch:expected={LockedCinematicTiming.ToString("R", CultureInfo.InvariantCulture)}:observed={packet.CinematicTiming.ToString("R", CultureInfo.InvariantCulture)}");
        }

        var pass = failedAxis == PleN1TeluguGrammarAuditReceipt.AxisNone;

        var unsigned = new PleN1TeluguGrammarAuditReceipt(
            Schema: PleN1TeluguGrammarAuditReceipt.SchemaTag,
            NativityAxisTag: packet.NativityAxisTag,
            Pass: pass,
            FailedAxis: failedAxis,
            Reason: reason,
            ExpectedGestureRhythm: LockedGestureRhythm,
            ExpectedEyeContactNorm: LockedEyeContactNorm,
            ExpectedSilenceBehaviour: LockedSilenceBehaviour,
            ExpectedDevotionalIntensity: LockedDevotionalIntensity,
            ExpectedCinematicTiming: LockedCinematicTiming,
            ObservedGestureRhythm: packet.GestureRhythm,
            ObservedEyeContactNorm: packet.EyeContactNorm,
            ObservedSilenceBehaviour: packet.SilenceBehaviour,
            ObservedDevotionalIntensity: packet.DevotionalIntensity,
            ObservedCinematicTiming: packet.CinematicTiming,
            SourcePacketHashBlake2b: sourceHashHex,
            AuditHashBlake2b: "",
            SignatureHex: "");

        return Sign(unsigned, d, eExp, n);
    }

    private static byte[] CanonicalJson(PleN1TeluguGrammarAuditReceipt r)
    {
        var stripped = r with { AuditHashBlake2b = "", SignatureHex = "" };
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

    public static PleN1TeluguGrammarAuditReceipt Sign(
        PleN1TeluguGrammarAuditReceipt r,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AuditHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PleN1TeluguGrammarAuditReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.AuditHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AuditHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
