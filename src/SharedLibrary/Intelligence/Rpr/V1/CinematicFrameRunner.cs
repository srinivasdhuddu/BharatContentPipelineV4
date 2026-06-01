// Bharat Cinema OS - Phase M4 - CinematicFrameRunner.
//
// Pure-static. Sibling of EeveeNextRunner; consumes a signed
// M3 CinematicSceneBpyScriptReceipt instead of a flat
// RiggedArmatureBpyScriptReceipt. Two surfaces:
//
//   1. Bundle(script, frameBytes, backendKind) - PURE kernel.
//      Validates the script is signed, backend allow-listed,
//      frame count matches script.FramesPerBeat AND is >=
//      MinCinemaFrames, every frame non-empty. Computes merkle
//      hash (Blake2b-256 of each frame, joined by '|', then
//      Blake2b-256 of that string). Cross-binds locked-cell axes
//      + script hash + asset bundle hash. Charter-suite testable
//      with no Blender binary.
//
//   2. Run(script, assetRoot, outDir, blenderExe) - LIVE Blender
//      5.1 spawner. Gated on RUN_REAL_RENDER=1. NEVER silently
//      falls back to the stub backend; if the gate is off, throws
//      with namespace (vow 8 honesty).
//
// Reason-trace Ns = "cinema.rpr.cinematic-runner".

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

public static class CinematicFrameRunner
{
    public const string Ns = "cinema.rpr.cinematic-runner";
    public const string GateEnvVar = "RUN_REAL_RENDER";

    private static readonly HashSet<string> AllowedBackends = new(StringComparer.Ordinal)
    {
        CinematicFrameBundleReceipt.BackendEeveeNext,
        CinematicFrameBundleReceipt.BackendDeterministicStub,
    };

    public static CinematicFrameBundleReceipt Bundle(
        CinematicSceneBpyScriptReceipt script,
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
        if (frameBytes.Count < CinematicFrameBundleReceipt.MinCinemaFrames)
            throw new InvalidOperationException(Reason($"frame-count-below-cinema-floor|frames={frameBytes.Count}|min={CinematicFrameBundleReceipt.MinCinemaFrames}"));
        if (script.ResolutionX != CinematicSceneBpyScriptReceipt.CinemaResolutionX
            || script.ResolutionY != CinematicSceneBpyScriptReceipt.CinemaResolutionY)
            throw new InvalidOperationException(Reason($"resolution-not-cinema|x={script.ResolutionX}|y={script.ResolutionY}"));

        var sb = new StringBuilder();
        for (int i = 0; i < frameBytes.Count; i++)
        {
            var f = frameBytes[i];
            if (f is null || f.Length == 0)
                throw new InvalidOperationException(Reason($"frame-bytes-empty|index={i.ToString(CultureInfo.InvariantCulture)}"));
            if (i > 0) sb.Append('|');
            sb.Append(Convert.ToHexString(Blake2bHash.Hash(f, 32).Digest));
        }
        var merkle = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);

        return new CinematicFrameBundleReceipt(
            Schema: CinematicFrameBundleReceipt.SchemaTag,
            BeatId: script.BeatId,
            EmbodimentId: script.EmbodimentId,
            StoryAxisTag: script.StoryAxisTag,
            NativityAxisTag: script.NativityAxisTag,
            FormatAxisTag: script.FormatAxisTag,
            BackendKind: backendKind,
            FrameCount: frameBytes.Count,
            ResolutionX: script.ResolutionX,
            ResolutionY: script.ResolutionY,
            FrameBytesMerkleHashBlake2b: merkle,
            SourceScriptHashBlake2b: script.ScriptHashBlake2b,
            SourceAssetBundleHashBlake2b: script.SourceAssetBundleHashBlake2b,
            BundleHashBlake2b: "",
            Reason: Reason($"bundled|frames={frameBytes.Count.ToString(CultureInfo.InvariantCulture)}|backend={backendKind}|res={script.ResolutionX}x{script.ResolutionY}"),
            SignatureHex: "");
    }

    public static bool IsLiveRenderEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable(GateEnvVar), "1", StringComparison.Ordinal);

    public static CinematicFrameBundleReceipt Run(
        CinematicSceneBpyScriptReceipt script,
        string assetRoot,
        string outDir,
        string blenderExecutable = "blender")
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(assetRoot);
        ArgumentNullException.ThrowIfNull(outDir);
        if (!IsLiveRenderEnabled())
            throw new InvalidOperationException(Reason("live-render-gate-off|set RUN_REAL_RENDER=1 to enable"));
        if (string.IsNullOrEmpty(script.ScriptHashBlake2b) || string.IsNullOrEmpty(script.SignatureHex))
            throw new InvalidOperationException(Reason("script-unsigned"));
        if (string.IsNullOrWhiteSpace(blenderExecutable))
            throw new InvalidOperationException(Reason("blender-executable-empty"));
        if (!Directory.Exists(assetRoot))
            throw new InvalidOperationException(Reason($"asset-root-missing|path={assetRoot}"));

        Directory.CreateDirectory(outDir);
        var scriptPath = Path.Combine(outDir, $"bharat-m4-{script.BeatId}.py");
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
        psi.ArgumentList.Add(assetRoot);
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

        return Bundle(script, frameBytes, CinematicFrameBundleReceipt.BackendEeveeNext);
    }

    private static byte[] CanonicalJson(CinematicFrameBundleReceipt r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static CinematicFrameBundleReceipt Sign(
        CinematicFrameBundleReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(CinematicFrameBundleReceipt r, BigInteger eExp, BigInteger n)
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
