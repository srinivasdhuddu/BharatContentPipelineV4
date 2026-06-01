// Bharat Cinema OS · N17 sub-step N17.1 · BuUpscaleKernels.
//
// v0 catalogue of 4 ordinal-sorted kernel tags.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Bu.V1.Upscaler;

public static class BuUpscaleKernels
{
    public const string Bicubic   = "kernel-bicubic";
    public const string Bilinear  = "kernel-bilinear";
    public const string Lanczos3  = "kernel-lanczos3";
    public const string Nearest   = "kernel-nearest";

    public static readonly IReadOnlyList<string> Kernels = new[]
    {
        Bicubic, Bilinear, Lanczos3, Nearest,
    };

    public static bool IsKernel(string kernel)
    {
        if (string.IsNullOrEmpty(kernel)) return false;
        for (var i = 0; i < Kernels.Count; i++)
            if (string.Equals(Kernels[i], kernel, StringComparison.Ordinal)) return true;
        return false;
    }

    public static int OrdinalIndex(string kernel)
    {
        for (var i = 0; i < Kernels.Count; i++)
            if (string.Equals(Kernels[i], kernel, StringComparison.Ordinal)) return i;
        return -1;
    }
}
