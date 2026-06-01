// Phase A2 — ActionClip signer.
//
// PascalCase canonical JSON, Blake2b-256, textbook RSA charter triple.
// Refuses clips with mismatched schema, empty bones/frames, fps <= 0,
// or frame indices that don't form a 0..N-1 sequence.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.Runtime.Action.V1;

public static class ActionClipSigner
{
    public const string Ns = "cinema.rcos.runtime.action";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(ActionClip c)
    {
        var stripped = c with { ClipHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static ActionClip Sign(ActionClip c, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (c is null) throw new ArgumentNullException(nameof(c));
        if (!string.Equals(c.Schema, ActionClip.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("schema-mismatch"));
        if (string.IsNullOrWhiteSpace(c.JobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(c.ClipId)) throw new InvalidOperationException(Reason("clip-id-empty"));
        if (string.IsNullOrWhiteSpace(c.RigName)) throw new InvalidOperationException(Reason("rig-name-empty"));
        if (c.FramesPerSecond <= 0) throw new InvalidOperationException(Reason("fps-non-positive"));
        if (c.FrameCount <= 0) throw new InvalidOperationException(Reason("frame-count-non-positive"));
        if (c.Frames.IsDefault || c.Frames.Length != c.FrameCount)
            throw new InvalidOperationException(Reason("frame-count-mismatch"));
        for (int i = 0; i < c.Frames.Length; i++)
        {
            if (c.Frames[i].FrameIndex != i)
                throw new InvalidOperationException(Reason($"frame-index-out-of-sequence:{i}"));
            if (c.Frames[i].BoneFrames.IsDefault || c.Frames[i].BoneFrames.Length == 0)
                throw new InvalidOperationException(Reason($"empty-bone-frames-at:{i}"));
        }
        if (string.IsNullOrWhiteSpace(c.SeedHashBlake2b))
            throw new InvalidOperationException(Reason("seed-hash-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(c), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            ClipHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ActionClip c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (!string.Equals(c.Schema, ActionClip.SchemaTag, StringComparison.Ordinal)) return false;
        if (string.IsNullOrWhiteSpace(c.JobId) || string.IsNullOrWhiteSpace(c.ClipId)) return false;
        if (string.IsNullOrWhiteSpace(c.RigName)) return false;
        if (c.FramesPerSecond <= 0 || c.FrameCount <= 0) return false;
        if (c.Frames.IsDefault || c.Frames.Length != c.FrameCount) return false;
        if (!c.Frames.Select((f, i) => f.FrameIndex == i).All(x => x)) return false;
        if (string.IsNullOrEmpty(c.ClipHashBlake2b) || string.IsNullOrEmpty(c.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(c), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.ClipHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
