using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharedLibrary.Cognitive;
using SharedLibrary.Privacy;
using SharedLibrary.Provenance;
using Xunit;

namespace IntegrationTests.Fusion;

/// <summary>
/// LEVEL3 Phase 15 — Provenance × Cognitive Binding.
///
/// CognitiveBundleHash is now a first-class field on ProvenanceClaim.
/// The signed manifest structurally binds Level-1 (recipe + video hash)
/// AND Level-2 (cognitive bundle hash) in a single RSA signature.
/// </summary>
[Collection("LegacyShortDigestSerial")]
public class ProvenanceCognitiveBindingTests
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private const string Baseline = "deadbeef" + "00000000000000000000000000000000000000000000000000000000";

    // ---------- 15.A — ProvenanceClaim canonical JSON has new field ----------

    [Fact]
    public void Canonical_Json_Includes_CognitiveBundleHash_Field()
    {
        var claim = new ProvenanceClaim(
            JobId: "j1", Producer: "p", ManifestVersion: "VL.prov.v1",
            CreatedAtUtc: "2026-05-04T12:00:00Z",
            RecipeHashBlake2b: "rrrr",
            VideoContentHash: "vvvv",
            PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1 },
            CognitiveBundleHash: "DEADBEEF");

        var canon = System.Text.Encoding.UTF8.GetString(ProvenanceManifest.CanonicalJson(claim));
        Assert.Contains("\"cognitiveBundleHash\":\"DEADBEEF\"", canon);
    }

    [Fact]
    public void Canonical_Json_Default_Empty_Bundle_Hash_Still_Present()
    {
        // Backward compat: old call site (no cognitive layer) still emits
        // the field as "" so the canonical-JSON ⇒ signature path is stable.
        var claim = new ProvenanceClaim(
            JobId: "j1", Producer: "p", ManifestVersion: "VL.prov.v1",
            CreatedAtUtc: "2026-05-04T12:00:00Z",
            RecipeHashBlake2b: "rrrr",
            VideoContentHash: "vvvv",
            PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1 });

        var canon = System.Text.Encoding.UTF8.GetString(ProvenanceManifest.CanonicalJson(claim));
        Assert.Contains("\"cognitiveBundleHash\":\"\"", canon);
    }

    // ---------- 15.B — Sign/verify round-trip with bundle hash ----------

    [Fact]
    public void Sign_Then_Verify_RoundTrip_Honours_BundleHash()
    {
        var claim = new ProvenanceClaim(
            JobId: "j1", Producer: "p", ManifestVersion: "VL.prov.v1",
            CreatedAtUtc: "2026-05-04T12:00:00Z",
            RecipeHashBlake2b: Baseline,
            VideoContentHash: "vvvv",
            PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1 },
            CognitiveBundleHash: "ABCDEF0123456789");

        var signed = ProvenanceManifest.SignClaim(claim, D, N);
        var v = ProvenanceManifest.Verify(signed, E, N);
        Assert.True(v.HashMatches);
        Assert.True(v.SignatureValid);
    }

    [Fact]
    public void Tampering_Bundle_Hash_Breaks_Signature()
    {
        var claim = new ProvenanceClaim(
            JobId: "j1", Producer: "p", ManifestVersion: "VL.prov.v1",
            CreatedAtUtc: "2026-05-04T12:00:00Z",
            RecipeHashBlake2b: Baseline,
            VideoContentHash: "vvvv",
            PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1 },
            CognitiveBundleHash: "ORIGINAL");

        var signed = ProvenanceManifest.SignClaim(claim, D, N);
        var swapped = signed with { CognitiveBundleHash = "TAMPERED" };
        var v = ProvenanceManifest.Verify(swapped, E, N);
        Assert.False(v.HashMatches);
    }

    // ---------- 15.C — Backward compatibility ----------

    [Fact]
    public void Existing_Fixtures_Without_Bundle_Hash_Verify_Identically()
    {
        // Two distinct claims with default ("") CognitiveBundleHash should
        // sign + verify equally to a single signed-then-replayed claim.
        var c = new ProvenanceClaim(
            JobId: "j1", Producer: "p", ManifestVersion: "VL.prov.v1",
            CreatedAtUtc: "2026-05-04T12:00:00Z",
            RecipeHashBlake2b: Baseline,
            VideoContentHash: "vvvv",
            PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1 });
        var s1 = ProvenanceManifest.SignClaim(c, D, N);
        var s2 = ProvenanceManifest.SignClaim(c, D, N);

        Assert.Equal(s1.ContentHashBlake2b, s2.ContentHashBlake2b);
        Assert.Equal(s1.SignatureHex, s2.SignatureHex);
        Assert.True(ProvenanceManifest.Verify(s1, E, N).SignatureValid);
        Assert.True(ProvenanceManifest.Verify(s2, E, N).SignatureValid);
    }

    // ---------- 15.D — Flow integration ----------

    private static CilExternalUserFlow.CilFlowRequest CilReq() => new(
        Intent: new IntentVector("balanced", "neutral", "family"),
        Outcome: new OutcomeInput(
            "rrrr".PadRight(64, 'r'), "mmmm".PadRight(64, 'm'),
            "pppp".PadRight(64, 'p'), "cccc".PadRight(64, 'c'), "family"),
        CinematicManifest: new CinematicManifest(new[]
        {
            new CinematicShot(3.0, 0.8, 0.6),
            new CinematicShot(2.5, 0.5, 0.4),
        }),
        CognitiveSeed: 42,
        PrivacyScope: "bind:flow");

    private static PublishSagaRequest PubReq() => new(
        JobId: "bind-job-1",
        Producer: "external-creator",
        CreatedAtUtc: new System.DateTime(2026, 5, 4, 12, 0, 0, System.DateTimeKind.Utc),
        RecipeHash: Baseline,
        VideoContentHash: "2222".PadRight(64, '2'),
        PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1, ["sign"] = 1 },
        Title: "Bind Demo",
        Description: "phase 15",
        Tags: new[] { "bind" },
        Language: "en",
        Thumbnails: new[] { new ThumbnailCandidate("only", 1280, 720, 200, 0.7) });

    private static CilExternalUserFlow.CilFlowReport RunFlow()
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("bind:flow:predict",  5.0, 1e-3);
        ledger.RegisterScope("bind:flow:simulate", 5.0, 1e-3);
        ledger.RegisterScope("bind:flow:fuse",     5.0, 1e-3);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.10, deltaPerCall: 1e-7);
        var saga = new PublishSaga(new FakeYouTubePublishSink());
        return CilExternalUserFlow.Run(
            "ext-bind", saga, PubReq(), CilReq(),
            new OutcomePredictorModel(), new RetentionCurveModel(),
            new InMemoryCognitiveInferenceCache(), gate,
            D, E, N);
    }

    [Fact]
    public void Flow_Stamps_BundleHash_Into_Signed_Claim()
    {
        var report = RunFlow();
        Assert.True(report.Success);
        Assert.NotNull(report.Audit);
        Assert.Equal(report.CognitiveBundleHash, report.Audit!.Provenance.CognitiveBundleHash);
        Assert.False(string.IsNullOrEmpty(report.Audit.Provenance.CognitiveBundleHash));
        // The signature is still valid because the hash is computed AFTER
        // CognitiveBundleHash is stamped into the claim.
        Assert.True(report.Audit.Verification.SignatureValid);
        Assert.True(report.Audit.Verification.HashMatches);
    }

    [Fact]
    public void CognitiveVerifier_Catches_Resigned_Swapped_Bundle()
    {
        // Adversary swaps the report's bundle for a different one and
        // re-signs. The RSA sig path may pass on its own claim, but the
        // structural binding (claim.CognitiveBundleHash vs recomputed
        // bundle hash) must mismatch.
        var report = RunFlow();
        var fakeBundle = new CognitiveBundle("AAAA", "BBBB", "CCCC", "DDDD");
        var fakeBundleHash = CognitiveBundleHasher.Hash(fakeBundle);

        // Build a claim that is internally consistent (signed afresh) but
        // whose CognitiveBundleHash points at the *original* bundle (so
        // claim.CognitiveBundleHash != recomputed(fakeBundle)).
        var swappedClaim = report.Audit!.Provenance with
        {
            // Keep CognitiveBundleHash = original; clear the signature so
            // SignClaim recomputes both hash and sig.
            ContentHashBlake2b = "",
            SignatureHex = "",
        };
        var resigned = ProvenanceManifest.SignClaim(swappedClaim, D, N);
        var swappedAudit = report.Audit with { Provenance = resigned };
        var swappedReport = report with
        {
            Bundle = fakeBundle,
            CognitiveBundleHash = fakeBundleHash,
            Audit = swappedAudit,
        };

        var v = CognitiveVerifier.Verify(swappedReport, E, N);
        // Sig is technically valid (we re-signed), but the structural
        // binding fails.
        Assert.True(v.ProvenanceSignatureValid);
        Assert.False(v.BundleHashMatches);
        Assert.Contains("UNBOUND", v.Reason);
    }

    [Fact]
    public void Flow_Stamps_Are_Deterministic_Across_Replays()
    {
        var a = RunFlow();
        var b = RunFlow();
        Assert.Equal(a.CognitiveBundleHash, b.CognitiveBundleHash);
        Assert.Equal(a.Audit!.Provenance.CognitiveBundleHash, b.Audit!.Provenance.CognitiveBundleHash);
        Assert.Equal(a.Audit.Provenance.SignatureHex, b.Audit.Provenance.SignatureHex);
    }

    [Fact]
    public void Legacy_ShortDigest_Toggle_Off_Drops_PrimitiveCallCounts_Key()
    {
        var prev = CognitiveBinding.LegacyShortDigest;
        try
        {
            CognitiveBinding.LegacyShortDigest = false;
            var report = RunFlow();
            Assert.True(report.Success);
            // No legacy cil.digest:* key.
            Assert.DoesNotContain(report.Audit!.Provenance.PrimitiveCallCounts.Keys,
                k => k.StartsWith("cil.digest:", System.StringComparison.Ordinal));
            // First-class field is still present.
            Assert.Equal(report.CognitiveBundleHash, report.Audit.Provenance.CognitiveBundleHash);
        }
        finally
        {
            CognitiveBinding.LegacyShortDigest = prev;
        }
    }

    [Fact]
    public void Legacy_ShortDigest_Toggle_On_Preserves_PrimitiveCallCounts_Key()
    {
        Assert.True(CognitiveBinding.LegacyShortDigest); // default
        var report = RunFlow();
        Assert.Contains(report.Audit!.Provenance.PrimitiveCallCounts.Keys,
            k => k.StartsWith("cil.digest:", System.StringComparison.Ordinal));
    }
}
