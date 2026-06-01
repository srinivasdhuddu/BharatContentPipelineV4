// Bharat Cinema OS - Phase PCDU-4 - Substrate enum + request tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService substring).
// Locked RSA fixture triple D=2753 E=17 N=3233.
//
// Coverage:
//   * StoryCategory enum exhaustive 13 values.
//   * NativityLane enum exhaustive 17 values.
//   * OutputFormat enum exhaustive 31 values (F0..F30).
//   * DimensionalStyle enum exhaustive 8 values.
//   * PerformanceContractTag.All = exactly 8 single-bit flags OR'd.
//   * CinemaOsRequest mint signs + verifies.
//   * Different axis combinations produce different NodeIds.
//   * Replay byte-identical.
//   * Undefined story / nativity / format / dim throw.
//   * Empty emotionalMode / audienceBand throw.
//   * Tamper on payload breaks verify.

using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

namespace IntegrationTests.Pcdu;

[Trait("Phase", "PCDU-4")]
public sealed class PcduCinemaEnumsTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    [Fact]
    public void StoryCategory_has_exactly_13_values()
    {
        var values = System.Enum.GetValues<StoryCategory>();
        values.Length.Should().Be(13);
        values.Should().Contain(StoryCategory.T1);
        values.Should().Contain(StoryCategory.T7);
        values.Should().Contain(StoryCategory.T13);
    }

    [Fact]
    public void NativityLane_has_exactly_17_values()
    {
        var values = System.Enum.GetValues<NativityLane>();
        values.Length.Should().Be(17);
        values.Should().Contain(NativityLane.N1);
        values.Should().Contain(NativityLane.N17);
    }

    [Fact]
    public void OutputFormat_has_exactly_31_values_including_F0()
    {
        var values = System.Enum.GetValues<OutputFormat>();
        values.Length.Should().Be(31);
        values.Should().Contain(OutputFormat.F0);
        values.Should().Contain(OutputFormat.F1);
        values.Should().Contain(OutputFormat.F30);
    }

    [Fact]
    public void DimensionalStyle_has_exactly_8_values()
    {
        var values = System.Enum.GetValues<DimensionalStyle>();
        values.Length.Should().Be(8);
    }

    [Fact]
    public void PerformanceContractTag_All_is_eight_bits_set()
    {
        var all = (int)PerformanceContractTag.All;
        // popcount must be 8 (act, walk, react, lipsync, envReact,
        // cameraIntent, bgmAdaptive, vfxContextual)
        int popcount = System.Numerics.BitOperations.PopCount((uint)all);
        popcount.Should().Be(8);
    }

    [Fact]
    public void CinemaOsRequest_mint_signs_and_verifies()
    {
        var node = CinemaOsRequest.Mint(
            StoryCategory.T7, NativityLane.N1, OutputFormat.F1,
            DimensionalStyle.Dim3dFull,
            "devotional", "adult", 42, D, E, N);

        PcduSigner.Verify(node, E, N).Should().BeTrue();
        node.Kind.Should().Be(PcduKind.Memory);
        node.PayloadCanonical.Should().Contain("\"story\":\"T7\"");
        node.PayloadCanonical.Should().Contain("\"nativity\":\"N1\"");
        node.PayloadCanonical.Should().Contain("\"format\":\"F1\"");
        node.PayloadCanonical.Should().Contain("\"seed\":42");
        node.Reason.Should().Contain("story=T7");
    }

    [Fact]
    public void Different_axis_combinations_change_node_id()
    {
        var a = CinemaOsRequest.Mint(StoryCategory.T7, NativityLane.N1, OutputFormat.F1, DimensionalStyle.Dim3dFull, "x", "y", 42, D, E, N);
        var b = CinemaOsRequest.Mint(StoryCategory.T7, NativityLane.N2, OutputFormat.F1, DimensionalStyle.Dim3dFull, "x", "y", 42, D, E, N);
        var c = CinemaOsRequest.Mint(StoryCategory.T7, NativityLane.N1, OutputFormat.F4, DimensionalStyle.Dim3dFull, "x", "y", 42, D, E, N);
        var d = CinemaOsRequest.Mint(StoryCategory.T7, NativityLane.N1, OutputFormat.F1, DimensionalStyle.Dim2dFlat, "x", "y", 42, D, E, N);
        var e = CinemaOsRequest.Mint(StoryCategory.T7, NativityLane.N1, OutputFormat.F1, DimensionalStyle.Dim3dFull, "x", "y", 43, D, E, N);

        new[] { a.NodeId, b.NodeId, c.NodeId, d.NodeId, e.NodeId }
            .Distinct().Count().Should().Be(5);
    }

    [Fact]
    public void Replay_byte_identical()
    {
        var a = CinemaOsRequest.Mint(StoryCategory.T7, NativityLane.N1, OutputFormat.F1, DimensionalStyle.Dim3dFull, "devotional", "adult", 42, D, E, N);
        var b = CinemaOsRequest.Mint(StoryCategory.T7, NativityLane.N1, OutputFormat.F1, DimensionalStyle.Dim3dFull, "devotional", "adult", 42, D, E, N);
        a.NodeId.Should().Be(b.NodeId);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Undefined_story_throws()
    {
        var act = () => CinemaOsRequest.Mint(
            (StoryCategory)999, NativityLane.N1, OutputFormat.F1,
            DimensionalStyle.Dim3dFull, "x", "y", 42, D, E, N);
        act.Should().Throw<PcduMintFailedException>().Where(ex => ex.Stage == "story");
    }

    [Fact]
    public void Undefined_nativity_throws()
    {
        var act = () => CinemaOsRequest.Mint(
            StoryCategory.T7, (NativityLane)999, OutputFormat.F1,
            DimensionalStyle.Dim3dFull, "x", "y", 42, D, E, N);
        act.Should().Throw<PcduMintFailedException>().Where(ex => ex.Stage == "nativity");
    }

    [Fact]
    public void Undefined_format_throws()
    {
        var act = () => CinemaOsRequest.Mint(
            StoryCategory.T7, NativityLane.N1, (OutputFormat)999,
            DimensionalStyle.Dim3dFull, "x", "y", 42, D, E, N);
        act.Should().Throw<PcduMintFailedException>().Where(ex => ex.Stage == "format");
    }

    [Fact]
    public void Undefined_dim_throws()
    {
        var act = () => CinemaOsRequest.Mint(
            StoryCategory.T7, NativityLane.N1, OutputFormat.F1,
            (DimensionalStyle)999, "x", "y", 42, D, E, N);
        act.Should().Throw<PcduMintFailedException>().Where(ex => ex.Stage == "dim");
    }

    [Fact]
    public void Empty_emotional_mode_throws()
    {
        var act = () => CinemaOsRequest.Mint(
            StoryCategory.T7, NativityLane.N1, OutputFormat.F1,
            DimensionalStyle.Dim3dFull, "  ", "y", 42, D, E, N);
        act.Should().Throw<PcduMintFailedException>().Where(ex => ex.Stage == "emotional-mode");
    }

    [Fact]
    public void Empty_audience_band_throws()
    {
        var act = () => CinemaOsRequest.Mint(
            StoryCategory.T7, NativityLane.N1, OutputFormat.F1,
            DimensionalStyle.Dim3dFull, "x", "  ", 42, D, E, N);
        act.Should().Throw<PcduMintFailedException>().Where(ex => ex.Stage == "audience-band");
    }

    [Fact]
    public void Tamper_on_payload_breaks_verify()
    {
        var node = CinemaOsRequest.Mint(
            StoryCategory.T7, NativityLane.N1, OutputFormat.F1,
            DimensionalStyle.Dim3dFull, "devotional", "adult", 42, D, E, N);
        var tampered = node with { PayloadCanonical = node.PayloadCanonical.Replace("\"T7\"", "\"T8\"") };
        PcduSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
