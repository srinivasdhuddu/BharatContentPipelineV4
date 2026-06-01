// Bharat Cinema OS - Phase E7.1 + E7.2 - Telemetry + sibling-render
// branch query tests.

namespace IntegrationTests.Telemetry;

using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Telemetry.V1;
using Xunit;

[Trait("Phase", "TELEMETRY-E7")]
public sealed class TelemetryAndSiblingBranchTests
{
    // Charter RSA triple.
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static PcduStore NewStore([System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        var root = Path.Combine(Path.GetTempPath(), "bcp-telemetry-" + name + "-" + System.Guid.NewGuid().ToString("N"));
        return new PcduStore(root, E, N);
    }

    private static (PcduNode character, PcduNode performance, PcduNode artifact) BuildTriple(string formatTag)
    {
        var charPayload = "{\"name\":\"Krishna\",\"seed\":7}";
        var character = PcduSigner.Mint(
            PcduKind.Character,
            parentIds: System.Array.Empty<string>(),
            payloadCanonical: charPayload,
            reasonTail: "char",
            d: D, eExp: E, n: N);

        var perfPayload = "{\"beats\":3}";
        var performance = PcduSigner.Mint(
            PcduKind.Performance,
            parentIds: new[] { character.NodeId },
            payloadCanonical: perfPayload,
            reasonTail: "perf",
            d: D, eExp: E, n: N);

        var artPayload = "{\"schema\":\"rcos.pinterp.mp4-artifact.v1\",\"format\":\""
                       + formatTag + "\",\"bytes\":31878}";
        var artifact = PcduSigner.Mint(
            PcduKind.RenderArtifact,
            parentIds: new[] { performance.NodeId },
            payloadCanonical: artPayload,
            reasonTail: "artifact|format=" + formatTag,
            d: D, eExp: E, n: N);
        return (character, performance, artifact);
    }

    [Fact]
    public void TelemetryObservation_canonical_json_is_byte_identical()
    {
        var obs = new TelemetryObservation(
            ArtifactNodeId: "abcd",
            FormatTag: "F1",
            ByteLength: 31878,
            EncodeMillis: 13123,
            PredictedEngagementScore: 0.72,
            ObservedEngagementScore: 0.68);
        obs.ToCanonicalJson().Should().Be(obs.ToCanonicalJson());
        obs.ToCanonicalJson().Should().Contain("\"schema\":\"rcos.telemetry.observation.v1\"");
    }

    [Fact]
    public void TelemetryObservationKernel_mints_signed_CritiqueReport_under_artifact()
    {
        var (_, _, artifact) = BuildTriple("F1");
        var obs = new TelemetryObservation(
            artifact.NodeId, "F1", 31878, 13123, 0.72, 0.68);
        var node = TelemetryObservationKernel.Mint(obs, D, E, N);
        node.Kind.Should().Be(PcduKind.CritiqueReport);
        node.ParentIds.Should().ContainSingle().Which.Should().Be(artifact.NodeId);
        PcduSigner.Verify(node, E, N).Should().BeTrue();
        node.Reason.Should().Contain("telemetry|format=F1");
    }

    [Fact]
    public void Telemetry_mint_is_deterministic_for_same_inputs()
    {
        var (_, _, artifact) = BuildTriple("F4");
        var obs = new TelemetryObservation(artifact.NodeId, "F4", 31786, 13050, 0.55, 0.61);
        var a = TelemetryObservationKernel.Mint(obs, D, E, N);
        var b = TelemetryObservationKernel.Mint(obs, D, E, N);
        a.NodeId.Should().Be(b.NodeId);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Sibling_render_branches_are_queryable_under_performance()
    {
        var store = NewStore();
        var (character, performance, artF1) = BuildTriple("F1");

        var artF4 = PcduSigner.Mint(PcduKind.RenderArtifact,
            parentIds: new[] { performance.NodeId },
            payloadCanonical: "{\"format\":\"F4\",\"bytes\":31786}",
            reasonTail: "artifact|format=F4", d: D, eExp: E, n: N);
        var artF18 = PcduSigner.Mint(PcduKind.RenderArtifact,
            parentIds: new[] { performance.NodeId },
            payloadCanonical: "{\"format\":\"F18\",\"bytes\":31955}",
            reasonTail: "artifact|format=F18", d: D, eExp: E, n: N);
        var artF25 = PcduSigner.Mint(PcduKind.RenderArtifact,
            parentIds: new[] { performance.NodeId },
            payloadCanonical: "{\"format\":\"F25\",\"bytes\":32011}",
            reasonTail: "artifact|format=F25", d: D, eExp: E, n: N);

        store.Put(character);
        store.Put(performance);
        store.Put(artF1);
        store.Put(artF4);
        store.Put(artF18);
        store.Put(artF25);

        var renderChildren = store.FindChildren(performance.NodeId, PcduKind.RenderArtifact);
        renderChildren.Count.Should().Be(4);
        renderChildren.Should().Contain(artF1.NodeId);
        renderChildren.Should().Contain(artF4.NodeId);
        renderChildren.Should().Contain(artF18.NodeId);
        renderChildren.Should().Contain(artF25.NodeId);

        store.FindChildren(performance.NodeId, PcduKind.CritiqueReport)
            .Should().BeEmpty();
    }

    [Fact]
    public void Telemetry_node_is_queryable_under_its_artifact()
    {
        var store = NewStore();
        var (character, performance, artifact) = BuildTriple("F1");
        store.Put(character);
        store.Put(performance);
        store.Put(artifact);

        var obs = new TelemetryObservation(artifact.NodeId, "F1", 31878, 13123, 0.72, 0.68);
        var telNode = TelemetryObservationKernel.Mint(obs, D, E, N);
        store.Put(telNode);

        var critiques = store.FindChildren(artifact.NodeId, PcduKind.CritiqueReport);
        critiques.Should().ContainSingle().Which.Should().Be(telNode.NodeId);

        var got = store.Get(telNode.NodeId);
        got.Kind.Should().Be(PcduKind.CritiqueReport);
        got.PayloadCanonical.Should().Contain("rcos.telemetry.observation.v1");
    }

    [Fact]
    public void FindChildren_returns_ordinal_sorted_node_ids()
    {
        var store = NewStore();
        var (character, performance, _) = BuildTriple("F1");
        store.Put(character);
        store.Put(performance);
        var ids = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 5; i++)
        {
            var n = PcduSigner.Mint(PcduKind.RenderArtifact,
                parentIds: new[] { performance.NodeId },
                payloadCanonical: "{\"i\":" + i + "}",
                reasonTail: "artifact|i=" + i, d: D, eExp: E, n: N);
            store.Put(n);
            ids.Add(n.NodeId);
        }
        var found = store.FindChildren(performance.NodeId);
        found.Should().HaveCount(5);
        var sorted = new System.Collections.Generic.List<string>(ids);
        sorted.Sort(System.StringComparer.Ordinal);
        found.Should().Equal(sorted);
    }

    [Fact]
    public void FindChildren_with_unknown_parent_yields_empty()
    {
        var store = NewStore();
        var (character, performance, artifact) = BuildTriple("F1");
        store.Put(character);
        store.Put(performance);
        store.Put(artifact);
        var bogus = new string('0', 64);
        store.FindChildren(bogus).Should().BeEmpty();
    }
}
