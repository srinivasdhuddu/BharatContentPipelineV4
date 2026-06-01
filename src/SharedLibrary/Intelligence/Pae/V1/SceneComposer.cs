// Bharat Cinema OS - SceneComposer §3.3b.
//
// Pure-static composer per 13_PROCEDURAL_ASSET_NOTE.md §3.3:
//   "Pure-static composer taking a UPC PerformancePlan shot list
//    and deterministically placing: environment archetype, camera
//    per CinematicAttention.Derive, lights per material packet's
//    expected response, characters per beat blocking with foot IK
//    to ground plane, props."
//
// The composer does NOT compute beat blocking (that is the beat
// planner / UPC's job) and does NOT compute the cinematic
// attention intensity (that is CinematicAttentionDeriver's job).
// It deterministically TRANSLATES already-decided blocking +
// attention into integer-precise placement, then signs the result.
//
// Determinism contract:
//   Identical SceneInput + identical (d, eExp, n) -> byte-identical
//   SceneHashBlake2b + SignatureHex.
//
// Reason-trace Ns = "rcos.scene".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1;

public static class SceneComposer
{
    public const string Ns = "rcos.scene";

    public static SceneSpec Compose(
        SceneInput input, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrEmpty(input.PlanHashBlake2b))
            throw new InvalidOperationException($"{Ns}|refused|reason=plan-hash-empty");
        if (string.IsNullOrEmpty(input.ShotId))
            throw new InvalidOperationException($"{Ns}|refused|reason=shot-id-empty");
        if (string.IsNullOrEmpty(input.MaterialBindingHashBlake2b))
            throw new InvalidOperationException($"{Ns}|refused|reason=material-binding-empty");
        if (string.IsNullOrEmpty(input.CreatedUtcIso))
            throw new InvalidOperationException($"{Ns}|refused|reason=utc-empty");
        if (input.Blocking is null || input.Blocking.Count == 0)
            throw new InvalidOperationException($"{Ns}|refused|reason=blocking-empty");
        if (input.AttentionIntensity < 0 || input.AttentionIntensity > 100)
            throw new InvalidOperationException(
                $"{Ns}|refused|reason=attention-out-of-range|value={input.AttentionIntensity}");
        if (string.IsNullOrEmpty(input.FocalRole))
            throw new InvalidOperationException($"{Ns}|refused|reason=focal-role-empty");

        var env = EnvironmentLibrary.Resolve(input.Environment);
        var envHash = EnvironmentLibrary.RecipeHash(input.Environment);

        // Foot-IK each character to ground plane.
        var groundZ = env.GroundElevationCm;
        var characters = new List<CharacterPlacement>(input.Blocking.Count);
        SceneBlocking? focal = null;
        foreach (var b in input.Blocking)
        {
            if (string.IsNullOrEmpty(b.Role))
                throw new InvalidOperationException($"{Ns}|refused|reason=blocking-role-empty");
            characters.Add(new CharacterPlacement(
                Role: b.Role,
                AssetRequestHashBlake2b: b.AssetRequestHashBlake2b ?? "",
                PositionXCm: b.AnchorXCm,
                PositionYCm: b.AnchorYCm,
                PositionZCm: groundZ,
                FacingDegZ: NormalizeDeg(b.FacingDegZ)));
            if (b.Role == input.FocalRole) focal = b;
        }
        if (focal is null)
            throw new InvalidOperationException(
                $"{Ns}|refused|reason=focal-role-not-in-blocking|role={input.FocalRole}");

        // Camera: positioned behind the focal character on its facing
        // axis, distance shrinks as attention intensity grows
        // (tighter framing). Height = ground + 160cm eye line.
        // Distance: 400cm at intensity=0, 120cm at intensity=100.
        var distanceCm = 400 - ((400 - 120) * input.AttentionIntensity / 100);
        var (dx, dy) = OffsetForFacing(focal.FacingDegZ, distanceCm);
        var camPosX = focal.AnchorXCm - dx;
        var camPosY = focal.AnchorYCm - dy;
        var camPosZ = groundZ + 160;
        var lookAtZ = groundZ + 140;
        // Focal length: 35mm wide at 0, 85mm tight at 100.
        var focalMm = 35 + ((85 - 35) * input.AttentionIntensity / 100);
        var camera = new CameraPose(
            PositionXCm: camPosX,
            PositionYCm: camPosY,
            PositionZCm: camPosZ,
            LookAtXCm: focal.AnchorXCm,
            LookAtYCm: focal.AnchorYCm,
            LookAtZCm: lookAtZ,
            FocalLengthMm: focalMm);

        // Three-light rig from env recipe.
        var (keyDx, keyDy) = OffsetForFacing(env.KeyLightAzimuthDeg, 300);
        var keyZ = groundZ + Math.Max(60, env.KeyLightElevationDeg * 6);
        var key = new LightSpec(
            Role: "key",
            PositionXCm: focal.AnchorXCm + keyDx,
            PositionYCm: focal.AnchorYCm + keyDy,
            PositionZCm: keyZ,
            Lumens: env.KeyLightLumens,
            TemperatureK: 5400);
        // Fill: opposite azimuth, half lumens, slightly lower.
        var (fillDx, fillDy) = OffsetForFacing(env.KeyLightAzimuthDeg + 180, 260);
        var fill = new LightSpec(
            Role: "fill",
            PositionXCm: focal.AnchorXCm + fillDx,
            PositionYCm: focal.AnchorYCm + fillDy,
            PositionZCm: groundZ + 140,
            Lumens: env.KeyLightLumens / 2,
            TemperatureK: 4200);
        // Rim: 90deg from key, high.
        var (rimDx, rimDy) = OffsetForFacing(env.KeyLightAzimuthDeg + 90, 240);
        var rim = new LightSpec(
            Role: "rim",
            PositionXCm: focal.AnchorXCm + rimDx,
            PositionYCm: focal.AnchorYCm + rimDy,
            PositionZCm: groundZ + 220,
            Lumens: env.KeyLightLumens / 3,
            TemperatureK: 6500);

        // Props: deterministic scatter from (env.LayoutSeed XOR propSeed).
        // Count = density (per 100m^2) * (extent_m)^2 / 100.
        // extent_m = env.GroundExtentCm / 100. Use integer math.
        long extentM = env.GroundExtentCm / 100;
        long countLong = (long)env.PropDensityPerHundredM2 * extentM * extentM / 100;
        // Cap props to keep scene tractable; 256 is more than any
        // EEVEE-Next shot needs and well below GN scatter limits.
        int propCount = (int)Math.Min(countLong, 256);
        var props = ScatterProps(
            propCount,
            seed: env.LayoutSeed ^ input.PropSeed,
            extentCm: env.GroundExtentCm,
            blocking: input.Blocking);

        var unsigned = new SceneSpec(
            Schema: SceneSpec.SchemaTag,
            PlanHashBlake2b: input.PlanHashBlake2b,
            ShotId: input.ShotId,
            Environment: input.Environment,
            EnvironmentRecipeHashBlake2b: envHash,
            MaterialBindingHashBlake2b: input.MaterialBindingHashBlake2b,
            Camera: camera,
            KeyLight: key,
            FillLight: fill,
            RimLight: rim,
            Characters: characters,
            Props: props,
            CreatedUtcIso: input.CreatedUtcIso,
            SceneHashBlake2b: "",
            SignatureHex: "");

        return Sign(unsigned, d, eExp, n);
    }

    private static IReadOnlyList<PropPlacement> ScatterProps(
        int count, int seed, int extentCm, IReadOnlyList<SceneBlocking> blocking)
    {
        if (count <= 0) return Array.Empty<PropPlacement>();
        // Half-extent so scatter is centred on origin.
        int half = extentCm / 2;
        // Deterministic LCG. Numerical Recipes constants.
        long state = unchecked((uint)(seed * 2654435761));
        if (state == 0) state = 1;
        var props = new List<PropPlacement>(count);
        // Minimum distance (sq) from any character anchor.
        long minSepSq = 80L * 80L;
        int safety = 0;
        for (int i = 0; i < count; i++)
        {
            int x, y, rot;
            while (true)
            {
                state = (state * 1664525L + 1013904223L) & 0xFFFFFFFFL;
                x = (int)(state % (uint)(extentCm)) - half;
                state = (state * 1664525L + 1013904223L) & 0xFFFFFFFFL;
                y = (int)(state % (uint)(extentCm)) - half;
                state = (state * 1664525L + 1013904223L) & 0xFFFFFFFFL;
                rot = (int)(state % 360u);
                bool clash = false;
                foreach (var b in blocking)
                {
                    long ddx = x - b.AnchorXCm, ddy = y - b.AnchorYCm;
                    if (ddx * ddx + ddy * ddy < minSepSq) { clash = true; break; }
                }
                if (!clash) break;
                if (++safety > count * 32) break; // give up tightening, accept clash
            }
            props.Add(new PropPlacement(Slot: i, PositionXCm: x, PositionYCm: y, RotationDegZ: rot));
        }
        return props;
    }

    private static (int dx, int dy) OffsetForFacing(int facingDeg, int distanceCm)
    {
        // Integer cosine/sine via a 360-entry table would be heavy.
        // Use degree -> radian double, then round to int cm. The
        // result is deterministic because the inputs are integers
        // and the rounding is fixed.
        var deg = NormalizeDeg(facingDeg);
        var rad = deg * Math.PI / 180.0;
        var dx = (int)Math.Round(Math.Sin(rad) * distanceCm, MidpointRounding.AwayFromZero);
        var dy = (int)Math.Round(Math.Cos(rad) * distanceCm, MidpointRounding.AwayFromZero);
        return (dx, dy);
    }

    private static int NormalizeDeg(int deg)
    {
        int r = deg % 360;
        return r < 0 ? r + 360 : r;
    }

    private static byte[] CanonicalJson(SceneSpec s)
    {
        var stripped = s with { SceneHashBlake2b = "", SignatureHex = "" };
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

    public static SceneSpec Sign(SceneSpec s, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(s);
        var bytes = CanonicalJson(s);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return s with
        {
            SceneHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SceneSpec s, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (string.IsNullOrEmpty(s.SceneHashBlake2b)) return false;
        if (string.IsNullOrEmpty(s.SignatureHex)) return false;
        var bytes = CanonicalJson(s);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(
                Convert.ToHexString(hash.Digest),
                s.SceneHashBlake2b,
                StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse(
                "0" + s.SignatureHex,
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }
}
