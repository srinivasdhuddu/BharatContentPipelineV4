// ALS2-5 — End-to-end provenance write-back gate.
//
// Drives a synthetic dispatcher-paired registration and asserts:
//   1. Dispatcher returns Created + a non-null ProvenanceRecord.
//   2. The asset's provenance row is queryable via IAssetProvenanceStore.TryGet.
//   3. GetDescendants on the parent assetId surfaces the freshly registered
//      child (proving the chain wires up correctly across two assets).
//   4. Idempotent re-submit (same sha) returns Existing + null Provenance and
//      does NOT re-record.
//   5. Reason-trace echo: every dispatcher row carries Ns="asset.provenance.dispatch".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using AssetIntelligenceService.Data;
using AssetIntelligenceService.Services.Provenance;
using AssetIntelligenceService.Services.Stores;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Provenance;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary.Stage2;

public sealed class DispatcherProvenanceWriteBackTests : IDisposable
{
    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
    private readonly string _blobRoot = Path.Combine(Path.GetTempPath(),
        "als2-5-blob-" + Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _services;

    public DispatcherProvenanceWriteBackTests()
    {
        var dbName = "als2_5_" + Guid.NewGuid().ToString("N");
        var dbRoot = new InMemoryDatabaseRoot();
        var sc = new ServiceCollection();
        sc.AddDbContext<AiDbContext>(o => o.UseInMemoryDatabase(dbName, dbRoot));
        sc.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new[] { new KeyValuePair<string, string?>("AssetLibrary:BlobRoot", _blobRoot) })
            .Build());
        sc.AddSingleton<IAssetRegistry, EfV2AssetRegistry>();
        sc.AddSingleton<IAssetBlobStore, EfV2AssetBlobStore>();
        sc.AddSingleton<IAssetProvenanceStore, EfV2AssetProvenanceStore>();
        _services = sc.BuildServiceProvider();
    }

    public void Dispose()
    {
        _services.Dispose();
        try { if (Directory.Exists(_blobRoot)) Directory.Delete(_blobRoot, recursive: true); } catch { /* best-effort */ }
    }

    [Fact]
    public void FactoryFlow_Created_Records_Provenance_And_Reason_Trace_Echoed()
    {
        var registry   = _services.GetRequiredService<IAssetRegistry>();
        var blobs      = _services.GetRequiredService<IAssetBlobStore>();
        var provenance = _services.GetRequiredService<IAssetProvenanceStore>();

        var bytes = Encoding.UTF8.GetBytes("ALS2-5 synthetic asset bytes #1");
        var produce = new AssetFactoryProduce(
            Bytes:        bytes,
            Name:         "synthetic_one",
            CulturalCues: ImmutableArray<string>.Empty);
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "synthetic_one", null, ImmutableArray<string>.Empty);
        var claim = new ProvenanceClaim(
            ParentAssetIds:   ImmutableArray<Guid>.Empty,
            Prompt:           "synthetic test prompt",
            ModelId:          "test-model-1.0",
            WeightsHash:      "deadbeef",
            Seed:             42,
            ClipNeighbourIds: ImmutableArray<Guid>.Empty);

        var result = RegistrationDispatcher.RegisterFromFactoryWithProvenance(
            produce, spec, registry, blobs, provenance, claim, FixedUtc);

        result.Registration.Should().BeOfType<RegistrationResult.Created>();
        result.Provenance.Should().NotBeNull();
        result.Reason.Should().StartWith("asset.provenance.dispatch:");

        var created = (RegistrationResult.Created)result.Registration;
        var stored = provenance.TryGet(created.Candidate.AssetId);
        stored.Should().NotBeNull();
        stored!.Claim.Prompt.Should().Be("synthetic test prompt");
        stored.Claim.ModelId.Should().Be("test-model-1.0");
        stored.Claim.Seed.Should().Be(42);
        stored.Reason.Should().StartWith("asset.ef.provenance:");
    }

    [Fact]
    public void FactoryFlow_Idempotent_Resubmit_Returns_Existing_And_Does_Not_ReRecord()
    {
        var registry   = _services.GetRequiredService<IAssetRegistry>();
        var blobs      = _services.GetRequiredService<IAssetBlobStore>();
        var provenance = _services.GetRequiredService<IAssetProvenanceStore>();

        var bytes = Encoding.UTF8.GetBytes("ALS2-5 idempotent payload");
        var produce = new AssetFactoryProduce(bytes, "idempotent_one", ImmutableArray<string>.Empty);
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "idempotent_one", null, ImmutableArray<string>.Empty);
        var claim = new ProvenanceClaim(
            ImmutableArray<Guid>.Empty, "p", "m", "w", 1L, ImmutableArray<Guid>.Empty);

        var first  = RegistrationDispatcher.RegisterFromFactoryWithProvenance(
            produce, spec, registry, blobs, provenance, claim, FixedUtc);
        var second = RegistrationDispatcher.RegisterFromFactoryWithProvenance(
            produce, spec, registry, blobs, provenance, claim, FixedUtc.AddSeconds(1));

        first.Registration.Should().BeOfType<RegistrationResult.Created>();
        second.Registration.Should().BeOfType<RegistrationResult.Existing>();
        second.Provenance.Should().BeNull("provenance is immutable; re-submit must NOT re-record");
        provenance.All().Should().HaveCount(1);
    }

    [Fact]
    public void Descendants_Walk_Surfaces_Child_Of_Parent_Asset()
    {
        var registry   = _services.GetRequiredService<IAssetRegistry>();
        var blobs      = _services.GetRequiredService<IAssetBlobStore>();
        var provenance = _services.GetRequiredService<IAssetProvenanceStore>();

        // Register parent first.
        var parentBytes = Encoding.UTF8.GetBytes("ALS2-5 parent asset bytes");
        var parentProduce = new AssetFactoryProduce(parentBytes, "parent_rig", ImmutableArray<string>.Empty);
        var parentSpec    = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "parent_rig", null, ImmutableArray<string>.Empty);
        var parentClaim   = new ProvenanceClaim(
            ImmutableArray<Guid>.Empty, "p", "m", "w", 1L, ImmutableArray<Guid>.Empty);
        var parent = RegistrationDispatcher.RegisterFromFactoryWithProvenance(
            parentProduce, parentSpec, registry, blobs, provenance, parentClaim, FixedUtc);
        var parentId = ((RegistrationResult.Created)parent.Registration).Candidate.AssetId;

        // Register child whose ProvenanceClaim names parent as ancestor.
        var childBytes = Encoding.UTF8.GetBytes("ALS2-5 child asset bytes (derived)");
        var childProduce = new AssetFactoryProduce(childBytes, "child_rig", ImmutableArray<string>.Empty);
        var childSpec    = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "child_rig", null, ImmutableArray<string>.Empty);
        var childClaim   = new ProvenanceClaim(
            ParentAssetIds:   ImmutableArray.Create(parentId),
            Prompt:           "derived from parent_rig",
            ModelId:          "test-model-1.0",
            WeightsHash:      "deadbeef",
            Seed:             7,
            ClipNeighbourIds: ImmutableArray<Guid>.Empty);
        var child = RegistrationDispatcher.RegisterFromFactoryWithProvenance(
            childProduce, childSpec, registry, blobs, provenance, childClaim, FixedUtc.AddSeconds(1));
        var childId = ((RegistrationResult.Created)child.Registration).Candidate.AssetId;

        var descendants = provenance.GetDescendants(parentId);
        descendants.Should().Contain(childId);
        descendants.Should().NotContain(parentId, "GetDescendants excludes the root by contract");
    }

    [Fact]
    public void ScannerFlow_Records_OperatorStaged_Provenance()
    {
        var registry   = _services.GetRequiredService<IAssetRegistry>();
        var blobs      = _services.GetRequiredService<IAssetBlobStore>();
        var provenance = _services.GetRequiredService<IAssetProvenanceStore>();

        var sha = "11" + new string('a', 62);
        var assetId = Guid.NewGuid();
        var candidate = new AssetCandidate(
            AssetId:            assetId,
            Kind:               AssetKind3D.Rig,
            Name:               "scanner_one",
            Bcp47:              "hi-IN",
            NativityFamilyPath: "universal/indic/indo-aryan/hi-IN",
            CulturalCues:       ImmutableArray<string>.Empty,
            Revision:           1,
            StyleHash:          "default",
            RelativePath:       "rig/universal/indic/indo-aryan/hi-IN/scanner_one/v1/scanner_one.bin");
        var bytes = Encoding.UTF8.GetBytes("ALS2-5 scanner-staged bytes");
        var claim = new ProvenanceClaim(
            ImmutableArray<Guid>.Empty, "", "asset.provenance.dispatch/operator-staged", "", 0L, ImmutableArray<Guid>.Empty);

        var first  = RegistrationDispatcher.RegisterFromScannerWithProvenance(
            sha, candidate, bytes, candidate.RelativePath, registry, blobs, provenance, claim, FixedUtc);
        var second = RegistrationDispatcher.RegisterFromScannerWithProvenance(
            sha, candidate, bytes, candidate.RelativePath, registry, blobs, provenance, claim, FixedUtc.AddSeconds(1));

        first.Registration.Should().BeOfType<RegistrationResult.Created>();
        first.Provenance.Should().NotBeNull();
        provenance.TryGet(assetId).Should().NotBeNull();

        second.Registration.Should().BeOfType<RegistrationResult.Existing>();
        second.Provenance.Should().BeNull("idempotent re-staging must not re-record");
        provenance.All().Should().HaveCount(1, "exactly one provenance row for one sha");
    }
}
