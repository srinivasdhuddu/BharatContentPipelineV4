// Phase A1 — RenderedArtifact signer.
//
// PascalCase canonical JSON, Blake2b-256, textbook RSA charter triple.
// Refuses artefacts with empty hashes, zero-byte frames, or schema mismatch.
//
// Ns: cinema.rcos.runtime.bpy

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.Runtime.Bpy.V1;

public static class RenderedArtifactSigner
{
    public const string Ns = "cinema.rcos.runtime.bpy";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(RenderedArtifact a)
    {
        var stripped = a with { ArtifactHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static RenderedArtifact Sign(RenderedArtifact a, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (!string.Equals(a.Schema, RenderedArtifact.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("schema-mismatch"));
        if (string.IsNullOrWhiteSpace(a.JobId))
            throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(a.ScriptHashBlake2b))
            throw new InvalidOperationException(Reason("script-hash-empty"));
        if (string.IsNullOrWhiteSpace(a.FrameBytesHashBlake2b))
            throw new InvalidOperationException(Reason("frame-hash-empty"));
        if (a.FrameWidth <= 0 || a.FrameHeight <= 0)
            throw new InvalidOperationException(Reason($"frame-dims-non-positive:{a.FrameWidth}x{a.FrameHeight}"));
        if (a.FrameByteLength <= 0)
            throw new InvalidOperationException(Reason("frame-zero-bytes"));
        if (string.IsNullOrWhiteSpace(a.BlenderVersionLine))
            throw new InvalidOperationException(Reason("blender-version-empty"));
        if (string.IsNullOrWhiteSpace(a.ProducedAtUtcIso))
            throw new InvalidOperationException(Reason("produced-at-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(a), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return a with
        {
            ArtifactHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RenderedArtifact a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (!string.Equals(a.Schema, RenderedArtifact.SchemaTag, StringComparison.Ordinal)) return false;
        if (string.IsNullOrWhiteSpace(a.JobId)) return false;
        if (string.IsNullOrWhiteSpace(a.ScriptHashBlake2b)) return false;
        if (string.IsNullOrWhiteSpace(a.FrameBytesHashBlake2b)) return false;
        if (a.FrameWidth <= 0 || a.FrameHeight <= 0) return false;
        if (a.FrameByteLength <= 0) return false;
        if (string.IsNullOrWhiteSpace(a.BlenderVersionLine)) return false;
        if (string.IsNullOrWhiteSpace(a.ProducedAtUtcIso)) return false;
        if (string.IsNullOrEmpty(a.ArtifactHashBlake2b) || string.IsNullOrEmpty(a.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(a), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.ArtifactHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
