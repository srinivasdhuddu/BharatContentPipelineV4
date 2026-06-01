# Task A41 — SQL Server Contract Lock — **SQLSERVER-CONTRACT**

> **Scope.** Database substrate discipline. Sibling to A39 (Stack-SSOT) and A40 (Hard-Exclusions). Locks the canonical RDBMS contract end-to-end: container → connection strings → schemas → ADR-0010 one-writer-per-schema → Hangfire durability → `SqlServerAssetCache`.
> **Status:** 0 % — locked. Awaiting brother's `proceed sqlserver contract` trigger.
> **Honesty (Law 18):** SQL Server 2022 is deployed and used today ([`08_HONEST_STATE.md`](../../BharatCinemaOSAIM/08_HONEST_STATE.md) line 38, [`docker-compose.yml`](../../docker-compose.yml) lines 5-17). The contract is **not yet locked** — connection strings live in three places (compose, appsettings, env), schemas are referenced in code but not enumerated in a manifest, and ADR-0010's "one writer per schema" rule has no runtime gate.

## 1. Why this exists

SQL Server is the **canonical world / character / asset state store** for Bharat Cinema OS. Everything else (Redis cache, Neo4j graph, Qdrant vector) is downstream. A drifted SQL Server schema or a silently-broken connection string is a Film#1 outage. This task installs the four guards that lock the contract:

1. **Connection-string canonicalization** — one builder, one env var, one truth.
2. **Schema enumeration** — `intel` / `ai` / `style` / `timeline` declared once in a signed manifest, code references checked against it.
3. **ADR-0010 one-writer-per-schema** — schema-owner attribute on every writer; runtime guard refuses cross-schema writes.
4. **Hangfire durability contract** — declared retention, dashboard auth, backup policy; not a side-effect of "we just used it."

## 2. Primitives

### 2.1 `SqlServerContract` sealed record

```csharp
sealed record SqlServerContract(
    string                       Image,                  // mcr.microsoft.com/mssql/server:2022-latest
    string                       ContainerName,          // bharat_sqlserver
    int                          Port,                   // 1433
    string                       DatabaseName,           // BharatPipelineV3
    IReadOnlyList<SchemaOwner>   Schemas,                // intel,ai,style,timeline
    HangfireContract             Hangfire,
    string                       CanonicalHashBlake2b,
    string                       SignatureRsa);

sealed record SchemaOwner(
    string  SchemaName,             // "intel"
    string  OwnerServiceName,       // "IntelligenceService"
    string  OwnerAssemblyPattern,   // "IntelligenceService.*"
    string  AdrReference);          // "ADR-0010"

sealed record HangfireContract(
    string  StorageSchema,          // "hangfire"
    int     JobRetentionDays,       // 30
    bool    DashboardAuthRequired,  // true
    string  BackupCadence);         // "daily"
```

### 2.2 Connection-string builder

`SqlServerConnectionStringBuilder` pure-static. One method:

```csharp
public static string Build(SqlServerContract contract, string saPasswordEnvKey = "SA_PASSWORD")
    => $"Server={contract.ContainerName},{contract.Port};Database={contract.DatabaseName};User Id=sa;Password=${{{saPasswordEnvKey}}};TrustServerCertificate=True;";
```

Every `appsettings*.json` and every service's compose entry calls this builder at config-bind time. Hand-rolled connection strings forbidden by A40 (a new exclusion category `sqlserver-string-handcraft` is added to `exclusion-list.json`).

### 2.3 Schema-owner runtime guard

`SchemaOwnerGuard` middleware on every `DbContext`:

```csharp
public override int SaveChanges()
{
    foreach (var entry in ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged))
    {
        var schema = entry.Metadata.GetSchema() ?? "dbo";
        var caller = Assembly.GetCallingAssembly().GetName().Name ?? "unknown";
        var owner  = _contract.Schemas.FirstOrDefault(s => s.SchemaName == schema);
        if (owner is null) throw new SqlServerContractViolation($"cinema.stack.sqlserver.unknown-schema:{schema}");
        if (!Regex.IsMatch(caller, owner.OwnerAssemblyPattern))
            throw new SqlServerContractViolation($"cinema.stack.sqlserver.cross-schema-write:{caller}->{schema} (ADR-0010)");
    }
    return base.SaveChanges();
}
```

Every cross-schema write attempt fails at runtime with a Law-18 reason string; no silent corruption.

## 3. Brother-locked canon slot

`src/MyBrotherMemory/sqlserver-contract-v0/contract.json` — brother-signed:

```jsonc
{
  "schema": "sqlserver-contract-v0",
  "fixedUtc": "2026-05-04T12:00:00Z",
  "image": "mcr.microsoft.com/mssql/server:2022-latest",
  "containerName": "bharat_sqlserver",
  "port": 1433,
  "databaseName": "BharatPipelineV3",
  "schemas": [
    { "schemaName": "intel",    "ownerServiceName": "IntelligenceService",      "ownerAssemblyPattern": "IntelligenceService.*",      "adrReference": "ADR-0010" },
    { "schemaName": "ai",       "ownerServiceName": "AssetIntelligenceService", "ownerAssemblyPattern": "AssetIntelligenceService.*", "adrReference": "ADR-0010" },
    { "schemaName": "style",    "ownerServiceName": "StyleService",             "ownerAssemblyPattern": "StyleService.*",             "adrReference": "ADR-0010" },
    { "schemaName": "timeline", "ownerServiceName": "TimelineService",          "ownerAssemblyPattern": "TimelineService.*",          "adrReference": "ADR-0010" }
  ],
  "hangfire": { "storageSchema": "hangfire", "jobRetentionDays": 30, "dashboardAuthRequired": true, "backupCadence": "daily" },
  "manifestHashBlake2b": "…",
  "manifestSignatureRsa": "…"
}
```

Adding a schema requires brother's signature (matches Law 15 — schemas accumulate, do not silently fragment).

## 4. Cross-cutting wiring

| Consumer | Effect |
|----------|--------|
| Every service's `Program.cs` | Reads `contract.json` at startup; refuses to start if unsigned |
| Every `DbContext` | `SchemaOwnerGuard` middleware injected automatically |
| `OrchestratorService` Hangfire setup | Reads `HangfireContract`; uses declared retention + auth |
| `SqlServerAssetCache` ([`08_HONEST_STATE.md`](../../BharatCinemaOSAIM/08_HONEST_STATE.md) line 38) | Already exists; A41 adds contract-bind check |
| `docker-compose.yml` | Linted against contract: image, container name, port must match |
| Future BRF / Metaphysics / Pipeline migrations | Add their schemas to the contract first; migration rejected if schema is not declared |

## 5. Definition of Done

- `contract.json` exists, brother-signed, RSA-verifies.
- `SqlServerContract` + `SchemaOwnerGuard` + `SqlServerConnectionStringBuilder` ship as `SharedLibrary.Persistence.SqlServerContract`.
- All five services (Orchestrator, Intelligence, AssetIntelligence, Style, Timeline) bind to `contract.json` at startup.
- Cross-schema write plant test → throws `SqlServerContractViolation`.
- Hand-crafted connection string plant test → A40 grep gate red (sibling enforcement).
- Hangfire dashboard locked behind auth per contract.
- Playwright fixture gate `RUN_SQLSERVER_CONTRACT_LOCK=1` green.

## 6. Falsifying gates (`RUN_SQLSERVER_CONTRACT_LOCK=1`)

- **G-SQL-1** All five services start clean against signed `contract.json`.
- **G-SQL-2** Unsigned `contract.json` → all services refuse to start with reason `cinema.stack.sqlserver.frozen.no-contract`.
- **G-SQL-3** Cross-schema write attempt (`IntelligenceService` writes to schema `ai`) → `SqlServerContractViolation` raised with reason `cinema.stack.sqlserver.cross-schema-write` (ADR-0010 enforcement).
- **G-SQL-4** Schema referenced in code but not declared in contract → migration build refuses.
- **G-SQL-5** Connection string in `appsettings*.json` not produced by `SqlServerConnectionStringBuilder` → A40 grep gate red.
- **G-SQL-6** Hangfire dashboard reachable without auth → red (contract breach).
- **G-SQL-7** `docker-compose.yml` image / container / port drift from contract → A39 stack-ssot gate red (sibling enforcement).

## 7. Charter compliance

Sealed records, primary-ctor only. Pure-static builder + guard. Signed canonical-JSON manifest. `Ns = "cinema.stack.sqlserver"` echoed in every reason. ADR-0010 one-writer-per-schema enforced at runtime, not honour system. Law 15: schemas accumulate (never silently dropped). Law 18: every violation says exactly which assembly tried to write which schema.

## 8. Honest level model

This task claims:
> *A signed contract for SQL Server 2022 covering container identity, connection-string construction, schema ownership (ADR-0010), and Hangfire durability — enforced at startup, at runtime, and in CI.*

It does **not** claim that the schemas inside SQL Server are well-modelled (that is per-service work). It does not claim that SQL Server is the right RDBMS (architecture review is out of scope). It claims **alignment** of the named runtime with the declared runtime — the same class of guard A39 provides for the stack-wide picture.

## 9. Dependencies / coupling

- Consumes: [`docker-compose.yml`](../../docker-compose.yml) MSSQL block, every service's `appsettings*.json`, every `DbContext`, ADR-0010, brother-signed `contract.json`.
- Consumed by: every persistence-touching service, every future schema migration, BRF + Metaphysics + Pipeline phases that touch SQL Server.
- Sibling tasks: A39 (stack-wide SSOT manifest), A40 (hard-exclusion grep gate including new `sqlserver-string-handcraft` category).
- Brother-canon slot: `sqlserver-contract-v0/contract.json` — gating.
