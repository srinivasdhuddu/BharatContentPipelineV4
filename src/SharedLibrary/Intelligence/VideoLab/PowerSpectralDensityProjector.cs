using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PsdReport(
    IReadOnlyList<double> Psd,
    double SampleRateHz,
    int FftLength,
    double TotalEnergy,
    string Reason);

/// <summary>
/// Power Spectral Density via the periodogram estimator with optional Hann window:
///   S_k = (1/(fs * U)) * |sum_n w_n x_n exp(-2 pi i k n / N)|^2,  U = (1/N) sum w_n^2
/// One-sided spectrum (k = 0..N/2). Parseval: total energy = sum_k S_k * (fs/N).
/// </summary>
public static class PowerSpectralDensityProjector
{
    private const string Ns = "VL.cog.psd";

    public static PsdReport Project(IReadOnlyList<double> signal, double sampleRateHz, bool applyHann = true)
    {
        if (signal is null) throw new ArgumentNullException(nameof(signal));
        if (signal.Count == 0) throw new ArgumentException("signal must be non-empty.", nameof(signal));
        if (sampleRateHz <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRateHz));

        int n = 1;
        while (n < signal.Count) n <<= 1;

        var w = new double[n];
        if (applyHann)
        {
            for (int i = 0; i < signal.Count; i++)
                w[i] = 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * i / (signal.Count - 1 == 0 ? 1 : signal.Count - 1)));
        }
        else
        {
            for (int i = 0; i < signal.Count; i++) w[i] = 1.0;
        }

        // Window normalisation U = (1/N) sum w_n^2 over the original (unpadded) range.
        double u = 0;
        for (int i = 0; i < signal.Count; i++) u += w[i] * w[i];
        u /= signal.Count;
        if (u <= 0) u = 1.0;

        var padded = new Complex[n];
        for (int i = 0; i < signal.Count; i++) padded[i] = new Complex(signal[i] * w[i], 0);
        var spec = FftProjector.Forward(padded).Output;

        int half = n / 2;
        var psd = new double[half + 1];
        double scale = 1.0 / (sampleRateHz * u * signal.Count);
        for (int k = 0; k <= half; k++)
        {
            double mag2 = spec[k].Real * spec[k].Real + spec[k].Imaginary * spec[k].Imaginary;
            // One-sided: double interior bins (not DC, not Nyquist).
            double factor = (k == 0 || k == half) ? 1.0 : 2.0;
            psd[k] = scale * factor * mag2;
        }

        // Total energy approximation: sum_k S_k * df where df = fs / N.
        double df = sampleRateHz / n;
        double total = 0;
        for (int k = 0; k <= half; k++) total += psd[k] * df;

        return new PsdReport(
            psd,
            sampleRateHz,
            n,
            total,
            $"{Ns}: periodogram {(applyHann ? "with Hann" : "rectangular")}, N={n}, df={df}; one-sided.");
    }
}
