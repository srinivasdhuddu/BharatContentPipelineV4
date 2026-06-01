// Bharat Cinema OS · Tier 3.1 (BE-17) · LivedState evolution engine.
//
// Pure-static closed-form step function. NO LLM (per BE-17 G-LS5).
// Given (prev: LivedState, stimulus: LivedStateStimulus), emits the
// post-state via post[i] = clamp(prev[i] + stimulus[i], 0, 1).
//
// Determinism: identical inputs ⇒ byte-identical outputs (G-LS1).
// Cross-observer divergence (G-LS3): two observers with different
// stimulus vectors at the same frame index yield distinct post-states
// (provided the deltas differ in at least one channel).
//
// Layered ON TOP of the existing `LivedState` record (Tier 2.14 — Law 15
// preserved; no field deletion). Adds `LivedStateStimulus`,
// `LivedStateTransition`, evolution engine, and signer.

namespace SharedLibrary.Intelligence.Observer.V1.Evolution;

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public sealed record LivedStateStimulus(
    double DAnticipation,
    double DEmotionalInertia,
    double DSymbolicSaturation,
    double DMemoryActivation,
    double DIdentityResonance,
    double DExistentialTension,
    double DTranscendenceThreshold)
{
    public const string SchemaTag      = "cinema.observer.lived-state.stimulus.v1";
    public const double DeltaAbsCeiling = 1.0;

    public double[] AsArray() => new[]
    {
        DAnticipation, DEmotionalInertia, DSymbolicSaturation,
        DMemoryActivation, DIdentityResonance, DExistentialTension, DTranscendenceThreshold,
    };
}

public sealed record LivedStateTransition(
    string     Schema,
    string     ObserverId,
    long       FrameIndex,
    LivedState PreState,
    LivedStateStimulus Stimulus,
    LivedState PostState,
    double     DeltaL1,
    string     ContentIdBlake2b,
    string     TransitionHashBlake2b,
    string     SignatureHex)
{
    public const string SchemaTag = "cinema.observer.lived-state.transition.v1";
}

public static class LivedStateEvolutionEngine
{
    public const string Ns = "cinema.observer.lived-state.engine";

    public static LivedState Step(LivedState prev, LivedStateStimulus s)
    {
        ArgumentNullException.ThrowIfNull(prev);
        ArgumentNullException.ThrowIfNull(s);
        ValidateStimulus(s);

        return new LivedState(
            Anticipation:            Clamp(prev.Anticipation            + s.DAnticipation),
            EmotionalInertia:        Clamp(prev.EmotionalInertia        + s.DEmotionalInertia),
            SymbolicSaturation:      Clamp(prev.SymbolicSaturation      + s.DSymbolicSaturation),
            MemoryActivation:        Clamp(prev.MemoryActivation        + s.DMemoryActivation),
            IdentityResonance:       Clamp(prev.IdentityResonance       + s.DIdentityResonance),
            ExistentialTension:      Clamp(prev.ExistentialTension      + s.DExistentialTension),
            TranscendenceThreshold:  Clamp(prev.TranscendenceThreshold  + s.DTranscendenceThreshold));
    }

    public static double L1Distance(LivedState a, LivedState b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var av = a.AsArray();
        var bv = b.AsArray();
        var sum = 0.0;
        for (var i = 0; i < LivedState.ChannelCount; i++) sum += Math.Abs(av[i] - bv[i]);
        return sum;
    }

    public static void ValidateStimulus(LivedStateStimulus s)
    {
        foreach (var d in s.AsArray())
        {
            if (double.IsNaN(d) || double.IsInfinity(d))
                throw new InvalidOperationException(Reason($"stimulus-non-finite|{d}"));
            if (Math.Abs(d) > LivedStateStimulus.DeltaAbsCeiling)
                throw new InvalidOperationException(Reason($"stimulus-delta-over-ceiling|{d}"));
        }
    }

    public static void ValidateLivedState(LivedState s)
    {
        foreach (var v in s.AsArray())
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new InvalidOperationException(Reason($"state-non-finite|{v}"));
            if (v < LivedState.ChannelMin || v > LivedState.ChannelMax)
                throw new InvalidOperationException(Reason($"state-out-of-range|{v}"));
        }
    }

    private static double Clamp(double v) =>
        v < LivedState.ChannelMin ? LivedState.ChannelMin :
        v > LivedState.ChannelMax ? LivedState.ChannelMax : v;

    private static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class LivedStateTransitionSigner
{
    public const string Ns = "cinema.observer.lived-state.transition";

    public static string ComputeContentId(string observerId, long frameIndex, LivedState pre, LivedStateStimulus s)
    {
        if (string.IsNullOrEmpty(observerId))
            throw new InvalidOperationException(Reason("observer-id-empty"));
        if (frameIndex < 0)
            throw new InvalidOperationException(Reason("frame-index-negative"));
        var preKey = string.Join(",", Array.ConvertAll(pre.AsArray(), v => v.ToString("G17", CultureInfo.InvariantCulture)));
        var stKey  = string.Join(",", Array.ConvertAll(s  .AsArray(), v => v.ToString("G17", CultureInfo.InvariantCulture)));
        var key    = $"{observerId}|{frameIndex.ToString(CultureInfo.InvariantCulture)}|{preKey}|{stKey}";
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static LivedStateTransition Mint(
        string observerId,
        long   frameIndex,
        LivedState prev,
        LivedStateStimulus stimulus,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        LivedStateEvolutionEngine.ValidateLivedState(prev);
        LivedStateEvolutionEngine.ValidateStimulus(stimulus);
        var post = LivedStateEvolutionEngine.Step(prev, stimulus);
        var l1   = LivedStateEvolutionEngine.L1Distance(prev, post);
        var cid  = ComputeContentId(observerId, frameIndex, prev, stimulus);

        var draft = new LivedStateTransition(
            Schema:                LivedStateTransition.SchemaTag,
            ObserverId:            observerId,
            FrameIndex:            frameIndex,
            PreState:              prev,
            Stimulus:              stimulus,
            PostState:             post,
            DeltaL1:               l1,
            ContentIdBlake2b:      cid,
            TransitionHashBlake2b: "",
            SignatureHex:          "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            TransitionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex          = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LivedStateTransition t, BigInteger eExp, BigInteger n)
    {
        if (t is null) return false;
        if (t.Schema != LivedStateTransition.SchemaTag) return false;
        if (string.IsNullOrEmpty(t.TransitionHashBlake2b)) return false;
        if (string.IsNullOrEmpty(t.SignatureHex)) return false;
        if (string.IsNullOrEmpty(t.ObserverId)) return false;
        if (t.FrameIndex < 0) return false;

        var expectedCid = ComputeContentId(t.ObserverId, t.FrameIndex, t.PreState, t.Stimulus);
        if (!string.Equals(expectedCid, t.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var expectedPost = LivedStateEvolutionEngine.Step(t.PreState, t.Stimulus);
        if (LivedStateEvolutionEngine.L1Distance(expectedPost, t.PostState) > 1e-12) return false;

        var draft = t with { TransitionHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), t.TransitionHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(t.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(LivedStateTransition t)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",       t.Schema);
            w.WriteString("observer_id",  t.ObserverId);
            w.WriteNumber("frame_index",  t.FrameIndex);
            WriteState (w, "pre_state",  t.PreState);
            WriteStim  (w, "stimulus",   t.Stimulus);
            WriteState (w, "post_state", t.PostState);
            w.WriteNumber("delta_l1",   t.DeltaL1);
            w.WriteString("content_id", t.ContentIdBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static void WriteState(Utf8JsonWriter w, string name, LivedState s)
    {
        w.WriteStartObject(name);
        w.WriteNumber("anticipation",            s.Anticipation);
        w.WriteNumber("emotional_inertia",       s.EmotionalInertia);
        w.WriteNumber("symbolic_saturation",     s.SymbolicSaturation);
        w.WriteNumber("memory_activation",       s.MemoryActivation);
        w.WriteNumber("identity_resonance",      s.IdentityResonance);
        w.WriteNumber("existential_tension",     s.ExistentialTension);
        w.WriteNumber("transcendence_threshold", s.TranscendenceThreshold);
        w.WriteEndObject();
    }

    private static void WriteStim(Utf8JsonWriter w, string name, LivedStateStimulus s)
    {
        w.WriteStartObject(name);
        w.WriteNumber("d_anticipation",            s.DAnticipation);
        w.WriteNumber("d_emotional_inertia",       s.DEmotionalInertia);
        w.WriteNumber("d_symbolic_saturation",     s.DSymbolicSaturation);
        w.WriteNumber("d_memory_activation",       s.DMemoryActivation);
        w.WriteNumber("d_identity_resonance",      s.DIdentityResonance);
        w.WriteNumber("d_existential_tension",     s.DExistentialTension);
        w.WriteNumber("d_transcendence_threshold", s.DTranscendenceThreshold);
        w.WriteEndObject();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}
