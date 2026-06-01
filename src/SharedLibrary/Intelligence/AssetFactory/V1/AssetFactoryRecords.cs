// Bharat Cinema OS · Tier 2.18 · SelfAssetCreation V1 records.
//
// Four-discipline emission ledger pinning D1 Character & Prop, D2
// Environment, D3 Motion, D4 Audio per AIM §SelfAssetCreation.
// Stage-1 substrate: pure deterministic content-addressing, no
// external model invocation. Sealed primary-ctor only.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.AssetFactory.V1;

public enum AssetDiscipline
{
    D1Character    = 1,
    D2Environment  = 2,
    D3Motion       = 3,
    D4Audio        = 4,
}

public sealed record AssetEmitterReceipt(
    string          Schema,
    AssetDiscipline Discipline,
    int             DisciplineOrdinal,
    string          DisciplineName,
    long            Seed,
    string          PromptCanonicalHashBlake2b,
    string          ModelVersionHashBlake2b,
    string          EmissionIdBlake2b,
    string          ReceiptHashBlake2b,
    string          SignatureHex)
{
    public const string SchemaTag = "cinema.asset.emission.v1";
}

public sealed record AssetFactoryManifest(
    string Schema,
    string ManifestId,
    IReadOnlyList<AssetEmitterReceipt> Emissions,
    int    EmissionCount,
    string EmissionListHashBlake2b,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag             = "cinema.asset.factory.manifest.v1";
    public const int    LockedDisciplineCount = 4;
}
