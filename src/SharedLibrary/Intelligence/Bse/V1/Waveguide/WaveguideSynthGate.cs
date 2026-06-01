// Bharat Cinema OS · N7 sub-step N7.7 · WaveguideSynthGate.
//
// Single audit signal: "cinema.bse.waveguide|waveguide-violation".
//
// Contract rules:
//   (a) score   signature verifies.
//   (b) params  signature verifies.
//   (c) bundle  signature verifies.
//   (d) bundle.ScoreHashBlake2b   == score.BundleHashBlake2b.
//   (e) bundle.ParamsHashBlake2b  == params.ParamsHashBlake2b.
//   (f) bundle.InstrumentTag      == params.InstrumentTag.
//   (g) bundle.SampleRate         == params.SampleRate.
//   (h) bundle.ChannelCount       == params.ChannelCount.
//   (i) Re-render with (score, params, scene, bundle.Seed)
//       reproduces bundle.PcmHashBlake2b byte-for-byte (G-WG1).

using System;
using System.Numerics;
using SharedLibrary.Intelligence.Bse.V1.Conductor;

namespace SharedLibrary.Intelligence.Bse.V1.Waveguide;

public static class WaveguideSynthGate
{
    public const string Ns          = "cinema.bse.waveguide.gate";
    public const string FamilyNs    = "cinema.bse.waveguide";
    public const string AuditDetail = "waveguide-violation";

    public static void Validate(
        BseScoreBundle  score,
        WaveguideParams parameters,
        PcmBundle       bundle,
        BigInteger      eExp,
        BigInteger      n)
    {
        if (score is null || parameters is null || bundle is null)
            throw new InvalidOperationException(Violation());

        if (!BseScoreBundleSigner.Verify(score, eExp, n))
            throw new InvalidOperationException(Violation());
        if (!WaveguideParamsSigner.Verify(parameters, eExp, n))
            throw new InvalidOperationException(Violation());
        if (!PcmBundleSigner.Verify(bundle, eExp, n))
            throw new InvalidOperationException(Violation());

        if (!string.Equals(bundle.ScoreHashBlake2b, score.BundleHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(bundle.ParamsHashBlake2b, parameters.ParamsHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(bundle.InstrumentTag, parameters.InstrumentTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (bundle.SampleRate   != parameters.SampleRate)   throw new InvalidOperationException(Violation());
        if (bundle.ChannelCount != parameters.ChannelCount) throw new InvalidOperationException(Violation());

        // Replay determinism (the heart of G-WG1).
        PcmBundle replayed;
        try
        {
            replayed = WaveguideSynth.Render(score, parameters, bundle.SceneNodeId, bundle.Seed);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }
        if (!string.Equals(bundle.PcmHashBlake2b, replayed.PcmHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
        if (bundle.SampleCount != replayed.SampleCount)
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
