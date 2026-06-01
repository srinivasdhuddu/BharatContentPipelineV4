// Bharat Cinema OS - Phase UAT - OneVideoUatRecorder.
//
// Pure-static. Records the human acceptor's signed verdict over
// a OneVideoWitnessReceipt. Two surfaces:
//
//   1) Record(witness, acceptorId, decision, notes, d, e, n)
//      - pure kernel. Verifies the witness signature, pins the
//        locked launch cell, validates acceptorId + decision
//        against allow-lists, mirrors the witness honesty axis
//        (WitnessMode) onto the UAT receipt, and signs it. No
//        I/O. Vow 8: this kernel signs the caller-supplied
//        acceptor + decision verbatim - never forged.
//
//   2) RequireProductionAcceptance(uat) - production gate.
//      Grand UX / Deploy MUST call this. Requires:
//        * WitnessMode mirror == "real-engine"
//        * AcceptorId         == "brother"
//        * Decision           == "accepted"
//      Throws OneVideoUatFailedException otherwise.
//      Charter never calls this gate.
//
// Reason-trace Ns = "cinema.uat.onevideo".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Intelligence.Witness.V1;

namespace SharedLibrary.Intelligence.Uat.V1;

public sealed class OneVideoUatFailedException : Exception
{
    public string Stage { get; }
    public OneVideoUatFailedException(string stage, string reason)
        : base(reason)
    {
        Stage = stage;
    }
}

public static class OneVideoUatRecorder
{
    public const string Ns = "cinema.uat.onevideo";

    private static readonly HashSet<string> AllowedAcceptors = new(StringComparer.Ordinal)
    {
        OneVideoUatReceipt.AcceptorBrother,
    };

    private static readonly HashSet<string> AllowedDecisions = new(StringComparer.Ordinal)
    {
        OneVideoUatReceipt.DecisionAccepted,
        OneVideoUatReceipt.DecisionRejected,
    };

    /// <summary>
    /// Pure kernel. Verifies the witness signature + locked cell,
    /// validates the acceptor + decision, mirrors the witness
    /// honesty axis, signs the UAT receipt. The acceptor and
    /// decision are caller-supplied and signed verbatim - never
    /// forged.
    /// </summary>
    public static OneVideoUatReceipt Record(
        OneVideoWitnessReceipt witness,
        string acceptorId,
        string decision,
        string notes,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(witness);
        ArgumentNullException.ThrowIfNull(acceptorId);
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(notes);

        // (1) Witness signature.
        if (string.IsNullOrEmpty(witness.WitnessHashBlake2b) || string.IsNullOrEmpty(witness.SignatureHex))
            throw new OneVideoUatFailedException(
                OneVideoUatReceipt.StageWitnessSignature,
                Reason("witness-unsigned"));
        if (!OneVideoWitness.Verify(witness, eExp, n))
            throw new OneVideoUatFailedException(
                OneVideoUatReceipt.StageWitnessSignature,
                Reason("witness-signature-invalid"));

        // (2) Locked launch cell pin (mirrored from witness).
        AssertAxis(
            OneVideoUatReceipt.StageStoryAxis,
            "witness-story",
            witness.StoryAxisTag,
            OneVideoUatReceipt.UatStoryAxisTag);
        AssertAxis(
            OneVideoUatReceipt.StageNativityAxis,
            "witness-nativity",
            witness.NativityAxisTag,
            OneVideoUatReceipt.UatNativityAxisTag);
        AssertAxis(
            OneVideoUatReceipt.StageFormatAxis,
            "witness-format",
            witness.FormatAxisTag,
            OneVideoUatReceipt.UatFormatAxisTag);

        // (3) Acceptor allow-list.
        if (!AllowedAcceptors.Contains(acceptorId))
            throw new OneVideoUatFailedException(
                OneVideoUatReceipt.StageAcceptor,
                Reason($"acceptor-not-allowed|acceptor={acceptorId}"));

        // (4) Decision allow-list.
        if (!AllowedDecisions.Contains(decision))
            throw new OneVideoUatFailedException(
                OneVideoUatReceipt.StageDecision,
                Reason($"decision-not-allowed|decision={decision}"));

        var draft = new OneVideoUatReceipt(
            Schema: OneVideoUatReceipt.SchemaTag,
            StoryAxisTag: OneVideoUatReceipt.UatStoryAxisTag,
            NativityAxisTag: OneVideoUatReceipt.UatNativityAxisTag,
            FormatAxisTag: OneVideoUatReceipt.UatFormatAxisTag,
            AcceptorId: acceptorId,
            Decision: decision,
            Notes: notes,
            WitnessMode: witness.WitnessMode,
            LaunchHashBlake2b: witness.LaunchHashBlake2b,
            WitnessHashBlake2b: witness.WitnessHashBlake2b,
            Mp4HashBlake2b: witness.Mp4HashBlake2b,
            WavHashBlake2b: witness.WavHashBlake2b,
            BindingHashBlake2b: witness.BindingHashBlake2b,
            Reason: Reason($"recorded|acceptor={acceptorId}|decision={decision}|witnessMode={witness.WitnessMode}"),
            UatHashBlake2b: "",
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    /// <summary>
    /// Production gate. Grand UX / Deploy MUST call this on every
    /// OneVideoUatReceipt before treating it as a production-
    /// acceptance verdict. Requires WitnessMode == "real-engine",
    /// AcceptorId == "brother", Decision == "accepted". Charter
    /// never calls it.
    /// </summary>
    public static void RequireProductionAcceptance(OneVideoUatReceipt uat)
    {
        ArgumentNullException.ThrowIfNull(uat);

        if (!string.Equals(uat.WitnessMode, OneVideoWitnessReceipt.WitnessModeRealEngine, StringComparison.Ordinal))
            throw new OneVideoUatFailedException(
                OneVideoUatReceipt.StageWitnessMode,
                Reason($"witness-mode-not-real-engine|mode={uat.WitnessMode}"));

        if (!string.Equals(uat.AcceptorId, OneVideoUatReceipt.AcceptorBrother, StringComparison.Ordinal))
            throw new OneVideoUatFailedException(
                OneVideoUatReceipt.StageAcceptor,
                Reason($"acceptor-not-brother|acceptor={uat.AcceptorId}"));

        if (!string.Equals(uat.Decision, OneVideoUatReceipt.DecisionAccepted, StringComparison.Ordinal))
            throw new OneVideoUatFailedException(
                OneVideoUatReceipt.StageAcceptance,
                Reason($"decision-not-accepted|decision={uat.Decision}"));
    }

    private static void AssertAxis(string stage, string source, string observed, string expected)
    {
        if (!string.Equals(observed, expected, StringComparison.Ordinal))
            throw new OneVideoUatFailedException(
                stage,
                Reason($"{source}-{stage}-mismatch|expected={expected}|observed={observed}"));
    }

    private static byte[] CanonicalJson(OneVideoUatReceipt r)
    {
        var stripped = r with { UatHashBlake2b = "", SignatureHex = "" };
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

    public static OneVideoUatReceipt Sign(
        OneVideoUatReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            UatHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OneVideoUatReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.UatHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.UatHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
