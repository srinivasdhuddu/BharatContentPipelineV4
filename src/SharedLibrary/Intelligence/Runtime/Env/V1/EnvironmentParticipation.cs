// Bharat Cinema OS · Tier 6.2 / Stream 04 — Environment Participation deriver.
// ENS → EnvironmentDelta : 5 GN-driven parameters
// (WindVectorMps × {x,y,z}, FogDensity, ParticleRatePerSec, RiverSpeedMps,
//  BannerAmplitudeMeters). Pure-static, deterministic, RSA-signed.
// Spec-named Ns "runtime.env.v1.participation" per
// src/MyBrotherMemory/TASK_STREAM_04_ENVIRONMENT.md acceptance criteria.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Env.V1;

public sealed record EnvironmentDelta(
    string Schema,
    string BeatId,
    long Seed,
    double WindVectorXMps,
    double WindVectorYMps,
    double WindVectorZMps,
    double FogDensity,            // [0, 0.025]
    double ParticleRatePerSec,    // [0, 5000]
    double RiverSpeedMps,         // [0, 5]
    double BannerAmplitudeMeters, // [0, 1.5]
    string SourceTensorHashBlake2b,
    IReadOnlyList<string> ReasonTrace,
    string DeltaHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "runtime.env.v1.participation.v1";
    public const int ParameterCount = 5;
    // Per-axis bounds (locked, brother-canon, matches AcpbrWorldFogDirective ceiling on fog):
    public const double WindMaxMps = 25.0;
    public const double FogMax = 0.025;
    public const double ParticleMax = 5000.0;
    public const double RiverMax = 5.0;
    public const double BannerMax = 1.5;
}

public static class EnvironmentParticipation
{
    public const string Ns = "runtime.env.v1.participation";

    public static EnvironmentDelta Derive(
        EnsEmotionalTensor tensor, long seed,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(tensor.SignatureHex))
            throw new InvalidOperationException(Reason("tensor-unsigned-sig"));
        if (string.IsNullOrWhiteSpace(tensor.BeatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        if (seed < 0) throw new InvalidOperationException(Reason("seed-negative"));

        // Wind: war/tension → strong gusts; hope → gentle breeze. Direction
        // from seed (deterministic) so replays match. Magnitude from ENS.
        double windMag = Clamp01(0.7 * tensor.WarPressure + 0.4 * tensor.Tension + 0.2 * tensor.Hope) * EnvironmentDelta.WindMaxMps;
        // direction unit-vector from seed hash bytes 0..6
        var dirSeed = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes($"{Ns}|wind-dir|{tensor.TensorHashBlake2b}|{seed}"), 32).Digest;
        double dirX = ((dirSeed[0] / 255.0) * 2.0) - 1.0;
        double dirY = ((dirSeed[1] / 255.0) * 2.0) - 1.0;
        double dirZ = ((dirSeed[2] / 255.0) * 2.0) - 1.0;
        double dirNorm = Math.Sqrt(dirX*dirX + dirY*dirY + dirZ*dirZ);
        if (dirNorm < 1e-9) { dirX = 1.0; dirY = 0.0; dirZ = 0.0; dirNorm = 1.0; }
        dirX /= dirNorm; dirY /= dirNorm; dirZ /= dirNorm;
        double windX = dirX * windMag, windY = dirY * windMag, windZ = dirZ * windMag;

        // FogDensity: chaos pushes up, sanctity reins in
        double chaosProxy = Clamp01(0.5 * tensor.WarPressure + 0.4 * tensor.Fear + 0.3 * tensor.Grief);
        double sanctityProxy = Clamp01(0.6 * tensor.Divinity + 0.4 * tensor.Awe);
        double fog = Clamp(((1.0 - sanctityProxy) * chaosProxy) * EnvironmentDelta.FogMax, 0.0, EnvironmentDelta.FogMax);

        // ParticleRate: tension+war → embers/dust; intimacy quietens
        double partUnit = Clamp01(0.6 * tensor.Tension + 0.4 * tensor.WarPressure - 0.5 * tensor.Intimacy + 0.2);
        double particleRate = partUnit * EnvironmentDelta.ParticleMax;

        // RiverSpeed: grief slows river to crawl; hope speeds it. Symbolic motion rule.
        double riverUnit = Clamp01(0.6 * tensor.Hope - 0.7 * tensor.Grief + 0.4);
        double riverSpeed = riverUnit * EnvironmentDelta.RiverMax;

        // BannerAmplitude: tension+war flutter hard; awe steady gentle; grief droops to 0
        double bannerUnit = Clamp01(0.5 * tensor.Tension + 0.4 * tensor.WarPressure + 0.2 * tensor.Awe - 0.7 * tensor.Grief + 0.2);
        double banner = bannerUnit * EnvironmentDelta.BannerMax;

        var reasons = new List<string>
        {
            $"{Ns}/beat={tensor.BeatId}|seed={seed}",
            $"{Ns}/wind-mag={windMag.ToString("F4", CultureInfo.InvariantCulture)}mps|dir=({dirX.ToString("F4", CultureInfo.InvariantCulture)},{dirY.ToString("F4", CultureInfo.InvariantCulture)},{dirZ.ToString("F4", CultureInfo.InvariantCulture)})",
            $"{Ns}/fog={fog.ToString("F6", CultureInfo.InvariantCulture)}|chaos={chaosProxy.ToString("F4", CultureInfo.InvariantCulture)}|sanctity={sanctityProxy.ToString("F4", CultureInfo.InvariantCulture)}",
            $"{Ns}/particles={particleRate.ToString("F2", CultureInfo.InvariantCulture)}|river={riverSpeed.ToString("F4", CultureInfo.InvariantCulture)}mps|banner={banner.ToString("F4", CultureInfo.InvariantCulture)}m",
            $"{Ns}/symbolic-rule=grief-slows-river+resolve-ripples-banners",
        };

        var delta = new EnvironmentDelta(
            Schema: EnvironmentDelta.SchemaTag,
            BeatId: tensor.BeatId,
            Seed: seed,
            WindVectorXMps: windX,
            WindVectorYMps: windY,
            WindVectorZMps: windZ,
            FogDensity: fog,
            ParticleRatePerSec: particleRate,
            RiverSpeedMps: riverSpeed,
            BannerAmplitudeMeters: banner,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            ReasonTrace: reasons,
            DeltaHashBlake2b: "",
            SignatureHex: "");

        return Sign(delta, d, n);
    }

    public static bool Verify(EnvironmentDelta r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != EnvironmentDelta.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.DeltaHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (r.ReasonTrace is null || r.ReasonTrace.Count < 3) return false;
        if (r.Seed < 0) return false;
        if (!InMag(r.WindVectorXMps, EnvironmentDelta.WindMaxMps)) return false;
        if (!InMag(r.WindVectorYMps, EnvironmentDelta.WindMaxMps)) return false;
        if (!InMag(r.WindVectorZMps, EnvironmentDelta.WindMaxMps)) return false;
        if (!InRange(r.FogDensity, 0.0, EnvironmentDelta.FogMax)) return false;
        if (!InRange(r.ParticleRatePerSec, 0.0, EnvironmentDelta.ParticleMax)) return false;
        if (!InRange(r.RiverSpeedMps, 0.0, EnvironmentDelta.RiverMax)) return false;
        if (!InRange(r.BannerAmplitudeMeters, 0.0, EnvironmentDelta.BannerMax)) return false;

        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.DeltaHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static EnvironmentDelta Sign(EnvironmentDelta r, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            DeltaHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(EnvironmentDelta r)
    {
        var stripped = r with { DeltaHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("beatId", stripped.BeatId);
            w.WriteNumber("seed", stripped.Seed);
            w.WriteString("windX", stripped.WindVectorXMps.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("windY", stripped.WindVectorYMps.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("windZ", stripped.WindVectorZMps.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("fog", stripped.FogDensity.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("particles", stripped.ParticleRatePerSec.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("river", stripped.RiverSpeedMps.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("banner", stripped.BannerAmplitudeMeters.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("tensorHash", stripped.SourceTensorHashBlake2b);
            w.WriteStartArray("reasonTrace");
            foreach (var s in stripped.ReasonTrace) w.WriteStringValue(s);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;
    private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    private static bool InMag(double v, double max) => double.IsFinite(v) && Math.Abs(v) <= max + 1e-9;
    private static bool InRange(double v, double lo, double hi) => double.IsFinite(v) && v >= lo - 1e-9 && v <= hi + 1e-9;
    public static string Reason(string detail) => $"{Ns}/{detail}";
}
