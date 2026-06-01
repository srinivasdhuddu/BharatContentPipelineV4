// RCOS-INFRA-4 (KAN-362) — Multi-pass cinematic compiler receipt.
//
// Emitted once per multi-pass compile run. Carries enough information to
// replay (planId, sceneId, seed, perPassHashes) and is signed with the
// charter triple (D=2753, E=17, N=3233 for fixtures) mirroring
// StageOutcomeReceiptSigner exactly.
//
// Schema: cinema.compiler.performance.v1

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Receipts;

public sealed record CompilerPassFingerprint(
    string PassName,         // e.g. "beats" | "shots" | "consistency" | "audio-timing" | "lock"
    int    Order,            // 0-based pass order
    int    InputCount,       // number of rows fed into this pass
    int    OutputCount,      // number of rows this pass emitted
    string OutputDigestBlake2bHex, // Blake2b-256 hex of canonical-JSON of the pass output
    string Reason);          // VL.cog.<axis> reason-trace string

public sealed record CompilerPerformanceReceipt(
    string Schema,
    string JobId,
    string PlanId,
    string SceneId,
    string StyleProfileName,
    long   Seed,
    int    BeatCount,
    int    ShotCount,
    int    TotalDurationSeconds,
    string CompiledAtUtcIso,
    long   DurationMs,
    IReadOnlyList<CompilerPassFingerprint> Passes,
    string ContentHashBlake2b,
    string SignatureHex);

public static class CompilerPerformanceReceiptSigner
{
    private const string Ns = "cinema.compiler.performance.sign";
    public const string Schema = "cinema.compiler.performance.v1";

    public static byte[] CanonicalJson(CompilerPerformanceReceipt receipt)
    {
        var stripped = receipt with { ContentHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new System.IO.MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static CompilerPerformanceReceipt Sign(CompilerPerformanceReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(CompilerPerformanceReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }
}
