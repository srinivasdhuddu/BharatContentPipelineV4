using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SpectralBandEnergy(double LowHz, double HighHz, double Energy);

public sealed record SpectralFilterBankReport(
    IReadOnlyList<SpectralBandEnergy> Bands,
    double SampleRateHz,
    int FftLength,
    string Reason);

/// <summary>
/// Spectral filter bank: partitions [0, fs/2] into K contiguous bands and accumulates
/// |X_k|^2 energy per band over a power-of-two-length FFT (uses FftProjector).
/// Frequency resolution = fs / N. Bin k corresponds to f = k * fs / N.
/// </summary>
public static class SpectralFilterBank
{
    private const string Ns = "VL.cog.filterbank";

    public static SpectralFilterBankReport Project(
        IReadOnlyList<double> signal,
        double sampleRateHz,
        IReadOnlyList<(double LowHz, double HighHz)> bands)
    {
        if (signal is null) throw new ArgumentNullException(nameof(signal));
        if (bands is null) throw new ArgumentNullException(nameof(bands));
        if (signal.Count == 0) throw new ArgumentException("signal must be non-empty.", nameof(signal));
        if (sampleRateHz <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRateHz));
        double nyquist = sampleRateHz / 2.0;
        foreach (var (lo, hi) in bands)
        {
            if (lo < 0 || hi <= lo || hi > nyquist + 1e-12) throw new ArgumentOutOfRangeException(nameof(bands), $"band [{lo},{hi}] invalid (nyquist={nyquist}).");
        }

        int n = 1;
        while (n < signal.Count) n <<= 1;
        var padded = new Complex[n];
        for (int i = 0; i < signal.Count; i++) padded[i] = new Complex(signal[i], 0);
        var spec = FftProjector.Forward(padded).Output;

        double binHz = sampleRateHz / n;
        // |X_k|^2 over k = 0..N/2.
        var mag2 = new double[n / 2 + 1];
        for (int k = 0; k <= n / 2; k++) mag2[k] = spec[k].Real * spec[k].Real + spec[k].Imaginary * spec[k].Imaginary;

        var result = new SpectralBandEnergy[bands.Count];
        for (int b = 0; b < bands.Count; b++)
        {
            int kLo = (int)Math.Ceiling(bands[b].LowHz / binHz);
            int kHi = (int)Math.Floor(bands[b].HighHz / binHz);
            if (kLo < 0) kLo = 0;
            if (kHi > n / 2) kHi = n / 2;
            double energy = 0;
            for (int k = kLo; k <= kHi; k++) energy += mag2[k];
            result[b] = new SpectralBandEnergy(bands[b].LowHz, bands[b].HighHz, energy);
        }

        return new SpectralFilterBankReport(
            result,
            sampleRateHz,
            n,
            $"{Ns}: |X_k|^2 binned to {bands.Count} bands; binHz={binHz}, fftN={n}.");
    }
}
