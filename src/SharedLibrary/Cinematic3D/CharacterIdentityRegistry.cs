using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Cinematic3D;

/// <summary>
/// INNOVATION-LOCK Phase 5.1 — Identity-persistent character pack.
///
/// 4 archetypes × 3 outfits = 12 deterministic characters. Each
/// character has a stable IdentityHash derived from (archetype, outfit)
/// so the same logical persona renders byte-identically across shots
/// and across two independent saga runs. The Cinematic saga consults
/// this registry to ensure character continuity (DoD: "persistent
/// character across shots").
/// </summary>
public static class CharacterIdentityRegistry
{
    private const string Ns = "VL.cog.cine.identity";

    public static readonly string[] Archetypes =
        { "narrator", "scholar", "merchant", "athlete" };
    public static readonly string[] Outfits =
        { "traditional", "modern", "uniform" };

    public static IReadOnlyList<CharacterIdentity> All()
    {
        var list = new List<CharacterIdentity>(Archetypes.Length * Outfits.Length);
        foreach (var a in Archetypes)
            foreach (var o in Outfits)
                list.Add(Resolve(a, o));
        return list;
    }

    public static CharacterIdentity Resolve(string archetype, string outfit)
    {
        if (Array.IndexOf(Archetypes, archetype) < 0)
            throw new ArgumentException($"unknown archetype '{archetype}'.", nameof(archetype));
        if (Array.IndexOf(Outfits, outfit) < 0)
            throw new ArgumentException($"unknown outfit '{outfit}'.", nameof(outfit));

        string id = $"{archetype}:{outfit}";
        string hash = Sha256Hex($"VL.identity|{id}");
        // Deterministic feature vector seeded by the same hash bytes.
        var features = new double[8];
        var bytes = Convert.FromHexString(hash);
        for (int i = 0; i < features.Length; i++)
        {
            // Map two bytes -> [-1,1].
            int v = (bytes[2 * i] << 8) | bytes[2 * i + 1];
            features[i] = (v / 32767.5) - 1.0;
        }
        return new CharacterIdentity(id, archetype, outfit, hash, features,
            $"{Ns} id={id} hash={hash[..12]}");
    }

    /// <summary>
    /// Identity drift score in [0,1]: 0 = identical, 1 = orthogonal.
    /// Computed as 1 - cosine(features_a, features_b). Used by the
    /// Phase 5.7 quality gate ("identity drift score").
    /// </summary>
    public static double DriftScore(CharacterIdentity a, CharacterIdentity b)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (b is null) throw new ArgumentNullException(nameof(b));
        double dot = 0, na = 0, nb = 0;
        for (int i = 0; i < a.Features.Length; i++)
        {
            dot += a.Features[i] * b.Features[i];
            na += a.Features[i] * a.Features[i];
            nb += b.Features[i] * b.Features[i];
        }
        double cos = dot / Math.Max(1e-12, Math.Sqrt(na) * Math.Sqrt(nb));
        return Math.Clamp(1.0 - cos, 0.0, 2.0) / 2.0; // -> [0,1]
    }

    private static string Sha256Hex(string s)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
    }
}

public sealed record CharacterIdentity(
    string Id,
    string Archetype,
    string Outfit,
    string IdentityHash,
    double[] Features,
    string Reason);

/// <summary>
/// INNOVATION-LOCK Phase 5.3 — Lighting / material presets.
///
/// 4 deterministic presets: 3-point, golden-hour, rim, low-key. Each
/// produces a stable parameter dict (key lights, fill, kelvin, gamma)
/// hashed for manifest reproducibility.
/// </summary>
public static class LightingPresets
{
    private const string Ns = "VL.cog.cine.light";
    public static readonly string[] Names = { "three-point", "golden-hour", "rim", "low-key" };

    public static LightingPreset Get(string name)
    {
        return name switch
        {
            "three-point" => Build(name, kelvin: 5600, key: 1.0, fill: 0.5, back: 0.7, gamma: 1.0),
            "golden-hour" => Build(name, kelvin: 3200, key: 1.2, fill: 0.3, back: 0.4, gamma: 0.95),
            "rim"         => Build(name, kelvin: 6500, key: 0.4, fill: 0.2, back: 1.4, gamma: 1.05),
            "low-key"     => Build(name, kelvin: 4000, key: 0.7, fill: 0.1, back: 0.3, gamma: 0.9),
            _ => throw new ArgumentException($"unknown lighting preset '{name}'.", nameof(name)),
        };
    }

    private static LightingPreset Build(string name, double kelvin, double key, double fill, double back, double gamma)
    {
        string sig = $"{name}|K{kelvin}|k{key}|f{fill}|b{back}|g{gamma}";
        using var sha = SHA256.Create();
        string hash = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sig)));
        return new LightingPreset(name, kelvin, key, fill, back, gamma, hash,
            $"{Ns} preset={name} kelvin={kelvin} hash={hash[..10]}");
    }
}

public sealed record LightingPreset(
    string Name,
    double Kelvin,
    double KeyIntensity,
    double FillIntensity,
    double BackIntensity,
    double Gamma,
    string Hash,
    string Reason);
