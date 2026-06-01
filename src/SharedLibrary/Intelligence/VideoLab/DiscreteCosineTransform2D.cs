using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Dct2dResult(
    double[,] Coefficients,
    string Reason);

/// <summary>
/// 2D type-II DCT (separable, naive O(N^2 * M^2) per axis sum). For an
/// N x M block X, computes
///   Y[u,v] = alpha(u) alpha(v) sum_{x,y} X[x,y]
///            cos(pi*(2x+1)*u/(2N)) cos(pi*(2y+1)*v/(2M))
/// with alpha(0) = 1/sqrt(N), alpha(k>0) = sqrt(2/N) (orthonormal). Inverse
/// is the symmetric type-III DCT. Used in JPEG, MPEG, H.264 8x8 blocks.
/// </summary>
public static class DiscreteCosineTransform2D
{
    private const string Ns = "VL.cog.dct2d";

    public static Dct2dResult Forward(double[,] x)
    {
        if (x is null) throw new ArgumentNullException(nameof(x));
        int N = x.GetLength(0);
        int M = x.GetLength(1);
        if (N == 0 || M == 0) throw new ArgumentException("input must be non-empty.", nameof(x));

        var y = new double[N, M];
        for (int u = 0; u < N; u++)
        {
            double au = u == 0 ? Math.Sqrt(1.0 / N) : Math.Sqrt(2.0 / N);
            for (int v = 0; v < M; v++)
            {
                double av = v == 0 ? Math.Sqrt(1.0 / M) : Math.Sqrt(2.0 / M);
                double s = 0;
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < M; j++)
                        s += x[i, j]
                            * Math.Cos(Math.PI * (2 * i + 1) * u / (2.0 * N))
                            * Math.Cos(Math.PI * (2 * j + 1) * v / (2.0 * M));
                y[u, v] = au * av * s;
            }
        }
        return new Dct2dResult(y, $"{Ns} N={N}, M={M}, dir=fwd");
    }

    public static Dct2dResult Inverse(double[,] y)
    {
        if (y is null) throw new ArgumentNullException(nameof(y));
        int N = y.GetLength(0);
        int M = y.GetLength(1);
        if (N == 0 || M == 0) throw new ArgumentException("input must be non-empty.", nameof(y));

        var x = new double[N, M];
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j < M; j++)
            {
                double s = 0;
                for (int u = 0; u < N; u++)
                {
                    double au = u == 0 ? Math.Sqrt(1.0 / N) : Math.Sqrt(2.0 / N);
                    for (int v = 0; v < M; v++)
                    {
                        double av = v == 0 ? Math.Sqrt(1.0 / M) : Math.Sqrt(2.0 / M);
                        s += au * av * y[u, v]
                             * Math.Cos(Math.PI * (2 * i + 1) * u / (2.0 * N))
                             * Math.Cos(Math.PI * (2 * j + 1) * v / (2.0 * M));
                    }
                }
                x[i, j] = s;
            }
        }
        return new Dct2dResult(x, $"{Ns} N={N}, M={M}, dir=inv");
    }
}
