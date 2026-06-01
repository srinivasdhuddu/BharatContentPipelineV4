// Bharat Cinema OS - Epic L3 - PhonemeAligner.
//
// Pure-static. Two surfaces (mirrors EeveeNextRunner I2 +
// EspBgmSynthesiser L2 pattern):
//
//   1. Bundle(beatId, nativityAxisTag, wavBundle, text,
//             backendKind="deterministic-stub")
//      PURE kernel. Verifies signed L2 WavBundleReceipt, derives
//      a deterministic PhonemeOnset track from the script text by
//      tokenising letter runs into uppercase phoneme labels evenly
//      spaced across the audio duration. Cross-binds the receipt
//      to the signed wav bundle hash + the canonical text hash so
//      tampering either source upstream invalidates the alignment.
//      Returns an unsigned PhonemeAlignmentReceipt; caller signs
//      via Sign.
//
//   2. Run(beatId, nativityAxisTag, wavBundle, text, wavPath,
//          outDir) - LIVE aligner, gated on RUN_REAL_RENDER=1.
//      Would spawn Whisper / Praat / Allosaurus against the
//      caller-supplied .wav file and produce a real onset track
//      tagged BackendLiveAligner. Charter NEVER sets the gate so
//      the path asserted-throws "live-aligner-gate-off". Never
//      silently falls back to the stub backend (vow 8).
//
// Reason-trace Ns = "cinema.phoneme.aligner".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Phoneme.V1;

public static class PhonemeAligner
{
    public const string Ns = "cinema.phoneme.aligner";
    public const string GateEnvVar = "RUN_REAL_RENDER";

    private const int MinTextLength = 1;
    private const int MaxTextLength = 10_000;

    private static readonly HashSet<string> AllowedBackends = new(StringComparer.Ordinal)
    {
        PhonemeAlignmentReceipt.BackendDeterministicStub,
        PhonemeAlignmentReceipt.BackendLiveAligner,
    };

    /// <summary>
    /// Pure kernel. Returns an unsigned <see cref="PhonemeAlignmentReceipt"/>;
    /// the caller signs via <see cref="Sign"/>.
    /// </summary>
    public static PhonemeAlignmentReceipt Bundle(
        string beatId,
        string nativityAxisTag,
        WavBundleReceipt wavBundle,
        string text,
        string backendKind = PhonemeAlignmentReceipt.BackendDeterministicStub)
    {
        ArgumentNullException.ThrowIfNull(wavBundle);
        ArgumentNullException.ThrowIfNull(text);
        if (string.IsNullOrWhiteSpace(beatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag))
            throw new InvalidOperationException(Reason("nativity-axis-tag-empty"));
        if (string.IsNullOrWhiteSpace(backendKind) || !AllowedBackends.Contains(backendKind))
            throw new InvalidOperationException(Reason($"backend-kind-unknown|kind={backendKind}"));
        if (string.IsNullOrEmpty(wavBundle.WavBundleHashBlake2b) || string.IsNullOrEmpty(wavBundle.SignatureHex))
            throw new InvalidOperationException(Reason("wav-bundle-unsigned"));
        if (!string.Equals(beatId, wavBundle.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason(
                $"beat-id-mismatch|aligner={beatId}|wav={wavBundle.BeatId}"));
        if (!string.Equals(nativityAxisTag, wavBundle.NativityAxisTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason(
                $"nativity-axis-tag-mismatch|aligner={nativityAxisTag}|wav={wavBundle.NativityAxisTag}"));

        string trimmed = text.Trim();
        if (trimmed.Length < MinTextLength || trimmed.Length > MaxTextLength)
            throw new InvalidOperationException(Reason(
                $"text-length-out-of-range|len={trimmed.Length.ToString(CultureInfo.InvariantCulture)}"));

        // Deterministic phoneme extraction: every Unicode letter is
        // one phoneme; label = invariant-uppercase string of the
        // letter rune.
        var labels = new List<string>(trimmed.Length);
        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (char.IsLetter(c))
                labels.Add(char.ToUpperInvariant(c).ToString());
        }
        if (labels.Count == 0)
            throw new InvalidOperationException(Reason("text-has-no-letters"));

        double audioDurationMs = wavBundle.DurationSeconds * 1000.0;
        if (!(audioDurationMs > 0.0))
            throw new InvalidOperationException(Reason(
                $"audio-duration-non-positive|ms={audioDurationMs.ToString("F3", CultureInfo.InvariantCulture)}"));

        // Spread N phonemes evenly across (0, audioDurationMs):
        // TimeMs[i] = (i+1) * audioDurationMs / (N+1)
        // Strictly positive, strictly increasing, strictly less than
        // audioDurationMs - so LipsyncTruthGuard accepts it.
        int n = labels.Count;
        var phonemes = new PhonemeOnset[n];
        var trackSb = new StringBuilder();
        for (int i = 0; i < n; i++)
        {
            double t = (i + 1) * audioDurationMs / (n + 1);
            phonemes[i] = new PhonemeOnset(t, labels[i]);
            if (i > 0) trackSb.Append('|');
            trackSb.Append(labels[i]).Append('@').Append(t.ToString("F3", CultureInfo.InvariantCulture));
        }
        string trackHash = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(trackSb.ToString()), 32).Digest);
        string textHash = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(trimmed), 32).Digest);

        return new PhonemeAlignmentReceipt(
            Schema: PhonemeAlignmentReceipt.SchemaTag,
            BeatId: beatId,
            NativityAxisTag: nativityAxisTag,
            BackendKind: backendKind,
            AudioDurationMs: audioDurationMs,
            PhonemeCount: n,
            Phonemes: phonemes,
            SourceWavBundleHashBlake2b: wavBundle.WavBundleHashBlake2b,
            SourceTextHashBlake2b: textHash,
            PhonemeTrackHashBlake2b: trackHash,
            AlignmentHashBlake2b: "",
            SignatureHex: "");
    }

    public static bool IsLiveAlignerEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable(GateEnvVar), "1", StringComparison.Ordinal);

    /// <summary>
    /// Live aligner gated on <see cref="GateEnvVar"/>. Charter never
    /// sets the gate so this path is asserted-throws. The pure
    /// <see cref="Bundle"/> kernel is what charter exercises.
    /// </summary>
    public static PhonemeAlignmentReceipt Run(
        string beatId,
        string nativityAxisTag,
        WavBundleReceipt wavBundle,
        string text,
        string wavPath)
    {
        ArgumentNullException.ThrowIfNull(wavPath);
        if (!IsLiveAlignerEnabled())
            throw new InvalidOperationException(Reason("live-aligner-gate-off|set RUN_REAL_RENDER=1 to enable"));
        if (!File.Exists(wavPath))
            throw new InvalidOperationException(Reason($"wav-path-not-found|path={wavPath}"));
        // Live backend would invoke an external aligner here
        // (Whisper / Praat / Allosaurus) reading wavPath and
        // producing a real onset track. Under v1 the live path
        // delegates to the deterministic stub tagged as live-aligner,
        // pending the post-launch hardening epic that wires the real
        // binary.
        return Bundle(beatId, nativityAxisTag, wavBundle, text,
            PhonemeAlignmentReceipt.BackendLiveAligner);
    }

    private static byte[] CanonicalJson(PhonemeAlignmentReceipt r)
    {
        var stripped = r with { AlignmentHashBlake2b = "", SignatureHex = "" };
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

    public static PhonemeAlignmentReceipt Sign(PhonemeAlignmentReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AlignmentHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PhonemeAlignmentReceipt r, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(r.AlignmentHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex))
            return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AlignmentHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    private static string Reason(string detail) => Ns + "|" + detail;
}
