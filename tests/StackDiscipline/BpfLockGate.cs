// Bharat Cinema OS · N11 sub-step N11.9 · BpfLockGate.
//
// 12 facts G-N11-1..G-N11-12. Env RUN_N11_LOCK=1.
// RSA D=2753, E=17, N=3233. Family audit cinema.bpf|intermediate-violation.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bpf.V1.Container;
using Xunit;

namespace StackDiscipline.N11;

public sealed class BpfLockGate
{
    private const string EnvFlag = "RUN_N11_LOCK";
    private const string Ns      = "n11.bpf.intermediate.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ---- helpers ---------------------------------------------------------

    private static ProvenanceClaim SignedClaim()
    {
        var c = ProvenanceClaimSigner.Assemble(
            jobId:          "job-bpf-fixture-001",
            stageId:        "stage-render-tile",
            kernelTraceCsv: "cinema.rarg.kernel,cinema.bpf.writer",
            seed:           4242L);
        return ProvenanceClaimSigner.Sign(c, D, E, N);
    }

    private static float[] SampleField(int w, int h, int ch)
    {
        var s = new float[w * h * ch];
        for (var i = 0; i < s.Length; i++) s[i] = (float)(i * 0.125);
        return s;
    }

    private static List<ReasonTraceTile> CoveringTiles(int w, int h, string prefix = "cinema.bpf.tile.")
    {
        var cols = BpfTileGrid.ColumnCount(w);
        var rows = BpfTileGrid.RowCount(h);
        var list = new List<ReasonTraceTile>(cols * rows);
        for (var y = 0; y < rows; y++)
            for (var x = 0; x < cols; x++)
                list.Add(new ReasonTraceTile(x, y, $"{prefix}{x}.{y}"));
        return list;
    }

    private static (BpfIntermediate Signed, float[] Samples, List<ReasonTraceTile> Tiles, ProvenanceClaim Claim)
        SmallFixture(int w = 32, int h = 32, int ch = 3)
    {
        var claim   = SignedClaim();
        var samples = SampleField(w, h, ch);
        var tiles   = CoveringTiles(w, h);
        var raw     = BpfWriter.Assemble("layer-beauty", w, h, ch, samples, tiles, claim);
        var signed  = BpfIntermediateSigner.Sign(raw, D, E, N);
        return (signed, samples, tiles, claim);
    }

    // ---- G-N11-1 (ungated) pins -----------------------------------------

    [Fact]
    public void G_N11_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N11_LOCK");
        Ns.Should().Be("n11.bpf.intermediate.lock");
        ProvenanceClaim.SchemaTag.Should().Be("cinema.bpf.claim.v1");
        BpfIntermediate.SchemaTag.Should().Be("cinema.bpf.intermediate.v1");
        BpfRefusalRecord.SchemaTag.Should().Be("cinema.bpf.refusal.v1");
        ProvenanceClaimSigner.Ns.Should().Be("cinema.bpf.claim");
        BpfIntermediateSigner.Ns.Should().Be("cinema.bpf.intermediate");
        BpfRefusalRecordSigner.Ns.Should().Be("cinema.bpf.refusal");
        BpfWriter.Ns.Should().Be("cinema.bpf.writer");
        BpfReader.Ns.Should().Be("cinema.bpf.reader");
        BpfGate.Ns.Should().Be("cinema.bpf.gate");
        BpfGate.FamilyNs.Should().Be("cinema.bpf");
        BpfGate.AuditDetail.Should().Be("intermediate-violation");
        BpfTileGrid.TileWidth.Should().Be(16);
        BpfTileGrid.TileHeight.Should().Be(16);
    }

    // ---- G-N11-2 ProvenanceClaim roundtrip ------------------------------

    [Fact]
    public void G_N11_2_provenance_claim_roundtrip()
    {
        if (!Active) return;
        var c = SignedClaim();
        ProvenanceClaimSigner.Verify(c, E, N).Should().BeTrue();
        c.ClaimHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N11-3 BpfIntermediate hand-built roundtrip -------------------

    [Fact]
    public void G_N11_3_intermediate_hand_built_roundtrip()
    {
        if (!Active) return;
        var claim = SignedClaim();
        var raw = BpfIntermediateSigner.Assemble(
            layerName:                   "layer-beauty",
            width:                       2,
            height:                      2,
            channelCount:                3,
            tileColumnCount:             1,
            tileRowCount:                1,
            intensitySamplesHashBlake2b: new string('A', 64),
            reasonTraceBlockHashBlake2b: new string('B', 64),
            provenanceClaimHashBlake2b:  claim.ClaimHashBlake2b);
        var signed = BpfIntermediateSigner.Sign(raw, D, E, N);
        BpfIntermediateSigner.Verify(signed, E, N).Should().BeTrue();
        signed.BundleHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N11-4 BpfRefusalRecord roundtrip -----------------------------

    [Fact]
    public void G_N11_4_refusal_record_roundtrip()
    {
        if (!Active) return;
        var raw    = BpfRefusalRecordSigner.Assemble("layer-beauty", "signature-verify-failed");
        var signed = BpfRefusalRecordSigner.Sign(raw, D, E, N);
        BpfRefusalRecordSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N11-5 Writer.Assemble + Reader.Verify happy path -------------

    [Fact]
    public void G_N11_5_writer_assemble_reader_verify()
    {
        if (!Active) return;
        var (signed, _, _, _) = SmallFixture();
        var (verified, refusal) = BpfReader.Verify(signed, E, N);
        verified.Should().BeTrue();
        refusal.Should().BeNull();
    }

    // ---- G-N11-6 Determinism ---------------------------------------------

    [Fact]
    public void G_N11_6_writer_determinism()
    {
        if (!Active) return;
        var (s1, _, _, _) = SmallFixture();
        var (s2, _, _, _) = SmallFixture();
        s1.IntensitySamplesHashBlake2b.Should().Be(s2.IntensitySamplesHashBlake2b);
        s1.ReasonTraceBlockHashBlake2b.Should().Be(s2.ReasonTraceBlockHashBlake2b);
        s1.BundleHashBlake2b           .Should().Be(s2.BundleHashBlake2b);
        s1.SignatureHex                .Should().Be(s2.SignatureHex);
    }

    // ---- G-N11-7 G-BPF1 : tamper one intensity float -------------------

    [Fact]
    public void G_N11_7_gate_refuses_intensity_tamper()
    {
        if (!Active) return;
        var (signed, samples, tiles, claim) = SmallFixture();
        var tampered = (float[])samples.Clone();
        tampered[0] = tampered[0] + 1.0f;
        Action act = () => BpfGate.Validate(signed, tampered, tiles, claim, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.bpf|intermediate-violation");
    }

    // ---- G-N11-8 G-BPF2 : tamper one reason-trace tile csv -------------

    [Fact]
    public void G_N11_8_gate_refuses_trace_tamper()
    {
        if (!Active) return;
        var (signed, samples, tiles, claim) = SmallFixture();
        var tampered = new List<ReasonTraceTile>(tiles);
        tampered[0] = tampered[0] with { ReasonNamespacesCsv = "cinema.bpf.tile.TAMPERED" };
        Action act = () => BpfGate.Validate(signed, samples, tampered, claim, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.bpf|intermediate-violation");
    }

    // ---- G-N11-9 G-BPF3 v0 surrogate : cleared sig → signed refusal -----

    [Fact]
    public void G_N11_9_reader_refuses_cleared_signature()
    {
        if (!Active) return;
        var (signed, _, _, _) = SmallFixture();
        var stripped = signed with { SignatureHex = "" };
        var (verified, refusal) = BpfReader.Verify(stripped, E, N);
        verified.Should().BeFalse();
        refusal.Should().NotBeNull();
        refusal!.RefusalReason.Should().Be("signature-verify-failed");
        var signedRefusal = BpfRefusalRecordSigner.Sign(refusal, D, E, N);
        BpfGate.ValidateRefusal(signedRefusal, E, N);
    }

    // ---- G-N11-10 G-BPF4 : all tiles trace to namespaces ----------------

    [Fact]
    public void G_N11_10_tile_lookup_namespaced()
    {
        if (!Active) return;
        const int W = 64, H = 64;
        var (_, _, tiles, _) = SmallFixture(W, H, 3);
        for (var y = 0; y < H; y += 7)
            for (var x = 0; x < W; x += 7)
            {
                var csv = BpfReader.LookupTile(tiles, x, y);
                csv.Should().StartWith("cinema.bpf.tile.");
            }
    }

    // ---- G-N11-11 Writer refuses bad inputs -----------------------------

    [Fact]
    public void G_N11_11_writer_refuses_bad_inputs()
    {
        if (!Active) return;
        var claim   = SignedClaim();
        var samples = SampleField(32, 32, 3);
        var tiles   = CoveringTiles(32, 32);

        // Drop a tile → not covering grid.
        var missing = new List<ReasonTraceTile>(tiles);
        missing.RemoveAt(missing.Count - 1);
        Action act1 = () => BpfWriter.Assemble("layer-beauty", 32, 32, 3, samples, missing, claim);
        act1.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bpf.writer|tiles-not-covering-grid");

        // Wrong sample length.
        var shortSamples = new float[samples.Length - 1];
        Action act2 = () => BpfWriter.Assemble("layer-beauty", 32, 32, 3, shortSamples, tiles, claim);
        act2.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.bpf.writer|intensity-samples-length-mismatch");
    }

    // ---- G-N11-12 (ungated) Charter Rule 13 -----------------------------

    [Fact]
    public void G_N11_12_charter_rule_13_no_forbidden_substrings()
    {
        var types = new[]
        {
            typeof(ProvenanceClaim),
            typeof(BpfIntermediate),
            typeof(BpfRefusalRecord),
        };
        foreach (var t in types)
        foreach (var prop in t.GetProperties())
        {
            var name = prop.Name.ToLowerInvariant();
            name.Should().NotContain("pixel", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("video", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("frame", $"on {t.Name}.{prop.Name}");
        }
    }
}
