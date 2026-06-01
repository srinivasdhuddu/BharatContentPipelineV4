// Bharat Cinema OS - Epic I2 - EeveeNextRunner.
// Pure-static. Two surfaces:
//   1. Bundle(script, frameBytes, backendKind) - PURE kernel.
//      Validates signed I1 script, frame count matches
//      script.FramesPerBeat, every frame non-empty, computes the
//      merkle hash of Blake2b-256(each frame) joined by '|', emits
//      an unsigned FrameBundleReceipt. Charter-suite testable.
//   2. Run(script, outDir) - LIVE Blender 5.1 spawner. Gated on
//      RUN_REAL_RENDER=1. If the env var is absent or not "1",
//      throws with namespace - NEVER silently substitutes stub
//      for real (vow 8). When gated on, writes the I1 script to
//      a temp .py, invokes "blender -b --python <script> -- <outDir>",
//      reads frame_*.png files in numerical order, calls Bundle
//      with BackendEeveeNext.
//
// Reason-trace Ns = "cinema.rpr.runner".

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rpr.V1;

public static class EeveeNextRunner
{
    public const string Ns = "cinema.rpr.runner";
    public const string GateEnvVar = "RUN_REAL_RENDER";

    private static readonly HashSet<string> AllowedBackends = new(StringComparer.Ordinal)
    {
        FrameBundleReceipt.BackendEeveeNext,
        FrameBundleReceipt.BackendDeterministicStub,
    };

    /// <summary>
    /// Pure kernel. Validates the I1 script + the frame bytes and
    /// returns an unsigned <see cref="FrameBundleReceipt"/>. The
    /// caller signs via <see cref="Sign"/>. No I/O. No Blender.
    /// </summary>
    public static FrameBundleReceipt Bundle(
        RiggedArmatureBpyScriptReceipt script,
        IReadOnlyList<byte[]> frameBytes,
        string backendKind)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(frameBytes);
        if (string.IsNullOrEmpty(script.ScriptHashBlake2b) || string.IsNullOrEmpty(script.SignatureHex))
            throw new InvalidOperationException(Reason("script-unsigned"));
        if (string.IsNullOrWhiteSpace(backendKind) || !AllowedBackends.Contains(backendKind))
            throw new InvalidOperationException(Reason($"backend-kind-unknown|kind={backendKind}"));
        if (frameBytes.Count == 0)
            throw new InvalidOperationException(Reason("frames-empty"));
        if (frameBytes.Count != script.FramesPerBeat)
            throw new InvalidOperationException(Reason($"frame-count-mismatch|expected={script.FramesPerBeat}|actual={frameBytes.Count}"));

        var sb = new StringBuilder();
        for (int i = 0; i < frameBytes.Count; i++)
        {
            var f = frameBytes[i];
            if (f is null || f.Length == 0)
                throw new InvalidOperationException(Reason($"frame-bytes-empty|index={i}"));
            if (i > 0) sb.Append('|');
            sb.Append(Convert.ToHexString(Blake2bHash.Hash(f, 32).Digest));
        }
        var merkle = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);

        return new FrameBundleReceipt(
            Schema: FrameBundleReceipt.SchemaTag,
            BeatId: script.BeatId,
            EmbodimentId: script.EmbodimentId,
            BackendKind: backendKind,
            FrameCount: frameBytes.Count,
            FrameBytesMerkleHashBlake2b: merkle,
            SourceScriptHashBlake2b: script.ScriptHashBlake2b,
            BundleHashBlake2b: "",
            SignatureHex: "");
    }

    /// <summary>
    /// Returns true iff the RUN_REAL_RENDER env var is exactly "1".
    /// Charter suite never has this set; live witness opts in.
    /// </summary>
    public static bool IsLiveRenderEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable(GateEnvVar), "1", StringComparison.Ordinal);

    /// <summary>
    /// Live Blender 5.1 EEVEE-Next render. Gated on
    /// <see cref="GateEnvVar"/>. NEVER silently falls back to the
    /// stub backend; if the gate is off, throws with namespace.
    /// </summary>
    public static FrameBundleReceipt Run(
        RiggedArmatureBpyScriptReceipt script,
        string outDir,
        string blenderExecutable = "blender")
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(outDir);
        if (!IsLiveRenderEnabled())
            throw new InvalidOperationException(Reason("live-render-gate-off|set RUN_REAL_RENDER=1 to enable"));
        if (string.IsNullOrEmpty(script.ScriptHashBlake2b) || string.IsNullOrEmpty(script.SignatureHex))
            throw new InvalidOperationException(Reason("script-unsigned"));
        if (string.IsNullOrWhiteSpace(blenderExecutable))
            throw new InvalidOperationException(Reason("blender-executable-empty"));

        Directory.CreateDirectory(outDir);
        var scriptPath = Path.Combine(outDir, $"bharat-i2-{script.BeatId}.py");
        File.WriteAllText(scriptPath, script.ScriptSource);

        var psi = new ProcessStartInfo
        {
            FileName = blenderExecutable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-b");
        psi.ArgumentList.Add("--python");
        psi.ArgumentList.Add(scriptPath);
        psi.ArgumentList.Add("--");
        psi.ArgumentList.Add(outDir);

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException(Reason("blender-start-failed"));
        proc.WaitForExit();
        if (proc.ExitCode != 0)
            throw new InvalidOperationException(Reason($"blender-exit-non-zero|code={proc.ExitCode}"));

        var pngs = Directory.GetFiles(outDir, "frame_*.png")
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
        if (pngs.Count != script.FramesPerBeat)
            throw new InvalidOperationException(Reason($"frame-count-mismatch|expected={script.FramesPerBeat}|actual={pngs.Count}"));

        var frameBytes = new List<byte[]>(pngs.Count);
        foreach (var p in pngs) frameBytes.Add(File.ReadAllBytes(p));

        return Bundle(script, frameBytes, FrameBundleReceipt.BackendEeveeNext);
    }

    private static byte[] CanonicalJson(FrameBundleReceipt r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static FrameBundleReceipt Sign(FrameBundleReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(FrameBundleReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
