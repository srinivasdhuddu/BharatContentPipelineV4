// Bharat Cinema OS — A41 SqlServerContract sealed records.
//
// Pure data types. Loaded from src/MyBrotherMemory/sqlserver-contract-v0/
// contract.json at service startup. The runtime enforcement primitives
// (SqlServerConnectionStringBuilder, SchemaOwnerGuard) live in sibling
// files in this folder.
//
// Charter:
//   - sealed records, primary-ctors only, no body validators
//   - signed canonical-JSON (Blake2b-256 + textbook RSA D=2753,E=17,N=3233)
//   - Ns = "cinema.stack.sqlserver"
//   - Law 15: schemas accumulate, never silently dropped
//   - Law 18: every contract violation names file+assembly+schema
//
// Wiring into Program.cs is brother-triggered (not auto-wired here).

namespace SharedLibrary.Persistence.SqlServerContract;

using System.Collections.Immutable;

public sealed record SqlServerContract(
    string                                  Schema,
    string                                  FixedUtc,
    string                                  Image,
    string                                  ContainerName,
    int                                     Port,
    string                                  DatabaseName,
    bool                                    TrustServerCertificate,
    string                                  SaPasswordEnvKey,
    ImmutableArray<SqlServerSchemaOwner>    Schemas,
    SqlServerHangfireContract               Hangfire,
    string                                  ManifestHashBlake2b,
    string                                  ManifestSignatureRsa);

public sealed record SqlServerSchemaOwner(
    string  SchemaName,
    string  OwnerServiceName,
    string  OwnerAssemblyPattern,
    string  AdrReference,
    string  Honest);

public sealed record SqlServerHangfireContract(
    string  StorageSchema,
    string  OwnerServiceName,
    string  OwnerAssemblyPattern,
    int     JobRetentionDays,
    bool    DashboardAuthRequired,
    string  BackupCadence,
    string  Honest);

public sealed class SqlServerContractViolation : System.Exception
{
    public string Reason { get; }
    public SqlServerContractViolation(string reason) : base(reason)
    {
        Reason = reason;
    }
}
