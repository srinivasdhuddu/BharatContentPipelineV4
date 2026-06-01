// Bharat Cinema OS · Tier 2.2 · UPC PerformancePlan.Compile entry point.
//
// Compiles a signed CinemaOsRequest into a deterministic
// UpcCompiledPerformancePlan carrying:
//
//   1. A reason-trace echoing all five dial axes plus the source
//      request hash (no axis silently dropped).
//   2. A single-axis counterfactual branch (StoryCategory rotates
//      +1 mod 13) whose hash must differ from the chosen plan.
//   3. A signed compile hash (Blake2b-256 over canonical JSON
//      with CompileHashBlake2b + SignatureHex stripped, textbook
//      RSA modular signature, charter triple D=2753 E=17 N=3233).
//
// Reason-trace Ns = "cinema.upc.compile".
//
// The compiler refuses:
//   - null requests
//   - requests with empty RequestHashBlake2b / SignatureHex
//   - requests carrying any default-value enum (defensive; the
//     CinemaOsRequest signer should already reject these, but
//     the compiler treats request-input as untrusted)
//   - empty JobId / UtcIso
//
// Brutal-honest scope (Vow-4): this layer is the compile-time
// front door of UPC. It does NOT bind scene-level
// EnsEmotionalTensor / AssetManifest — those flow through
// AssembleConverged. Compile produces the receipt that Phase A
// dispatch consumers use as the deterministic root of every
// scene render.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Upc.V1.Compile;

public static class UpcPerformancePlanCompiler
{
    public const string Ns = "cinema.upc.compile";

    /// <summary>
    /// Compiles a signed CinemaOsRequest into a signed
    /// UpcCompiledPerformancePlan. Deterministic: same (request,
    /// d, eExp, n) → byte-identical canonical JSON + identical
    /// CompileHashBlake2b + identical SignatureHex.
    /// </summary>
    public static UpcCompiledPerformancePlan Compile(
        CinemaOsRequest request,
        BigInteger      d,
        BigInteger      eExp,
        BigInteger      n)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.JobId))
            throw new InvalidOperationException(Reason("request-job-id-empty"));
        if (string.IsNullOrWhiteSpace(request.UtcIso))
            throw new InvalidOperationException(Reason("request-utc-empty"));
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(request.SignatureHex))
            throw new InvalidOperationException(Reason("request-signature-missing"));
        if (!System.Enum.IsDefined(typeof(StoryCategory), request.StoryCategory))
            throw new InvalidOperationException(Reason("request-story-category-invalid"));
        if (!System.Enum.IsDefined(typeof(NativityLane), request.NativityLane))
            throw new InvalidOperationException(Reason("request-nativity-lane-invalid"));
        if (!System.Enum.IsDefined(typeof(OutputFormat), request.OutputFormat))
            throw new InvalidOperationException(Reason("request-output-format-invalid"));
        if (!System.Enum.IsDefined(typeof(DimensionalStyle), request.DimensionalStyle))
            throw new InvalidOperationException(Reason("request-dimensional-style-invalid"));
        if (!System.Enum.IsDefined(typeof(PerformanceContractTag), request.ContractTag))
            throw new InvalidOperationException(Reason("request-contract-tag-invalid"));

        var chosenTrace = BuildReasonTrace(
            request,
            request.StoryCategory,
            derivationLabel: "chosen");

        var chosenTraceHash = HashCanonical(chosenTrace);

        var counterfactualStory = RotateStoryCategory(request.StoryCategory);
        var counterfactualTrace = BuildReasonTrace(
            request,
            counterfactualStory,
            derivationLabel: "counterfactual:story-category+1");

        var counterfactualHash = HashCanonical(counterfactualTrace);

        if (string.Equals(chosenTraceHash, counterfactualHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("counterfactual-hash-collides-with-chosen"));

        var branch = new UpcCounterfactualBranch(
            InvertedAxis: "story-category",
            CounterfactualReasonTraceHashBlake2b: counterfactualHash,
            CounterfactualTrace: counterfactualTrace);

        var unsigned = new UpcCompiledPerformancePlan(
            Schema: UpcCompiledPerformancePlan.SchemaTag,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            ReasonTrace: chosenTrace,
            ReasonTraceHashBlake2b: chosenTraceHash,
            Counterfactual: branch,
            CompileHashBlake2b: "",
            SignatureHex: "");

        return Sign(unsigned, d, eExp, n);
    }

    public static bool Verify(UpcCompiledPerformancePlan plan, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrEmpty(plan.CompileHashBlake2b)) return false;
        if (string.IsNullOrEmpty(plan.SignatureHex)) return false;
        if (!string.Equals(plan.Schema, UpcCompiledPerformancePlan.SchemaTag, StringComparison.Ordinal))
            return false;
        if (string.IsNullOrEmpty(plan.ReasonTraceHashBlake2b)) return false;
        if (plan.Counterfactual is null) return false;
        if (string.Equals(plan.ReasonTraceHashBlake2b,
                          plan.Counterfactual.CounterfactualReasonTraceHashBlake2b,
                          StringComparison.OrdinalIgnoreCase))
            return false;

        // Recompute reason-trace hash from embedded trace; must match
        // declared ReasonTraceHashBlake2b (catches in-flight tamper).
        var recomputedChosen = HashCanonical(plan.ReasonTrace);
        if (!string.Equals(recomputedChosen, plan.ReasonTraceHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var recomputedCounter = HashCanonical(plan.Counterfactual.CounterfactualTrace);
        if (!string.Equals(recomputedCounter,
                           plan.Counterfactual.CounterfactualReasonTraceHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJson(plan);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest),
                           plan.CompileHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + plan.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture,
                                 out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── internal helpers ──────────────────────────────────────────

    private static UpcCompileReasonTrace BuildReasonTrace(
        CinemaOsRequest request,
        StoryCategory   storyAxis,
        string          derivationLabel)
    {
        var derivation = string.Join(
            "|",
            "ns:" + Ns,
            "schema:" + UpcCompileReasonTrace.SchemaTag,
            "label:" + derivationLabel,
            "src-hash:" + request.RequestHashBlake2b,
            "job:" + request.JobId,
            "seed:" + request.Seed.ToString(CultureInfo.InvariantCulture),
            "utc:" + request.UtcIso,
            "story:" + storyAxis.Tag(),
            "nativity:" + ((int)request.NativityLane).ToString(CultureInfo.InvariantCulture),
            "format:" + ((int)request.OutputFormat).ToString(CultureInfo.InvariantCulture),
            "dim:" + ((int)request.DimensionalStyle).ToString(CultureInfo.InvariantCulture),
            "contract:" + request.ContractTag.Tag());

        return new UpcCompileReasonTrace(
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            JobId: request.JobId,
            Seed: request.Seed,
            UtcIso: request.UtcIso,
            StoryCategoryTag: storyAxis.Tag(),
            NativityLaneNumber: (int)request.NativityLane,
            OutputFormatNumber: (int)request.OutputFormat,
            DimensionalStyleNumber: (int)request.DimensionalStyle,
            ContractTagTag: request.ContractTag.Tag(),
            DerivationPath: derivation);
    }

    private static StoryCategory RotateStoryCategory(StoryCategory current)
    {
        const int storyCount = 13;
        var nextOrdinal = ((int)current % storyCount) + 1;
        return (StoryCategory)nextOrdinal;
    }

    private static byte[] CanonicalJson(UpcCompileReasonTrace t)
    {
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
            NumberHandling       = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, t, opts);
        return ms.ToArray();
    }

    private static byte[] CanonicalJson(UpcCompiledPerformancePlan p)
    {
        var stripped = p with { CompileHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
            NumberHandling       = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    private static string HashCanonical(UpcCompileReasonTrace t)
        => Convert.ToHexString(Blake2bHash.Hash(CanonicalJson(t), 32).Digest);

    private static UpcCompiledPerformancePlan Sign(
        UpcCompiledPerformancePlan unsigned,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        var bytes = CanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            CompileHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
