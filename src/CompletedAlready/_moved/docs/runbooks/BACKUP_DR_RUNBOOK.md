# BACKUP / DR RUNBOOK
*Phase 1 prelaunch sub-item P1.9 — Backup / Disaster-Recovery plan*
*Reason-trace Ns: `cinema.prelaunch.backupdr`*

> **Operator-side runbook.** The Cinema OS process does not silently
> mutate prod state; backups + restores run from this runbook by an
> operator with ops-role permissions. Every backup MUST emit a signed
> [`BackupAttestationReceipt`](../../src/SharedLibrary/Receipts/BackupAttestationReceipt.cs)
> (schema `cinema.backup.attestation.v1`, charter signer mirrors
> `ModerationRejectReceipt` / `StageOutcomeReceiptSigner`).

---

## 1. RPO / RTO targets (LOCKED)

| Target | Value                                  | Notes                                                      |
|--------|----------------------------------------|------------------------------------------------------------|
| RPO    | **≤ 15 minutes**                       | SQL Server transaction-log backup cadence (Scenario B).    |
| RTO    | **≤ 60 minutes** (single-region loss)  | Restore drill (Scenario B + C) MUST close inside 60 min.   |
| RTO    | **≤ 240 minutes** (full-region loss)   | Cross-region restore (Scenario D).                         |

Reason-trace prefix for every operator log line:
`cinema.prelaunch.backupdr|<scenario>|<step>`.

---

## 2. State-bearing surface (audit, 2026-05-14)

Docker volumes from `docker-compose.yml` that carry durable state:

| Volume            | Owner       | Backup tier                                       |
|-------------------|-------------|---------------------------------------------------|
| `sqlserver_data`  | sqlserver   | **CRITICAL** — full + diff + log (Scenarios A/B). |
| `rabbitmq_data`   | rabbitmq    | **CRITICAL** — daily volume snapshot (Scenario C).|
| `bharat_media`    | shared      | **CRITICAL** — daily volume snapshot (Scenario C).|
| `redis_data`      | redis       | OPTIONAL — cache; rebuildable, snapshot weekly.   |
| `tempo_data`      | observability | RETENTION-ONLY — 7d trace store, no DR target.  |
| `loki_data`       | observability | RETENTION-ONLY.                                  |
| `prometheus_data` | observability | RETENTION-ONLY.                                  |
| `grafana_data`    | observability | RETENTION-ONLY (dashboards re-provisioned).      |
| `indic_tts_models`| voice       | re-pullable — model weights, NOT backed up.       |
| `depth_models`    | depth       | re-pullable.                                      |
| `lipsync_models`  | lipsync     | re-pullable.                                      |

SQL Server schemas in scope: `bharat` (app), `Hangfire` (job
scheduler — sub-schema of the same DB).

---

## 3. Scenario A — Full backup + integrity verification

**Cadence:** weekly (Sunday 02:00 UTC).
**Retention:** 30 days hot + 365 days cold.

Step 1 — Full backup (T-SQL inside sqlserver container):

```sql
BACKUP DATABASE [bharat]
TO DISK = N'/var/opt/mssql/backup/bharat-full-{utc-yyyymmdd}.bak'
WITH FORMAT, INIT, COMPRESSION, CHECKSUM,
     STATS = 5,
     NAME = N'cinema.prelaunch.backupdr|A|full';
```

Step 2 — Verify (must run before declaring success):

```sql
RESTORE VERIFYONLY
FROM DISK = N'/var/opt/mssql/backup/bharat-full-{utc-yyyymmdd}.bak'
WITH CHECKSUM;
```

Step 3 — Sign attestation receipt
(`schema = cinema.backup.attestation.v1`, `Scenario = "A"`,
 `BackupHashBlake2b = blake2b256(.bak file)`).

**Pass criteria — Scenario A:**
- `RESTORE VERIFYONLY` returns `The backup set on file 1 is valid.`
- Signed receipt verifies via `BackupAttestationReceiptSigner.Verify`.
- File copied off-host within 60 min of completion.

---

## 4. Scenario B — Differential + log restore drill (point-in-time)

**Cadence:** differential daily 02:00 UTC; log every 15 min (RPO).
**Retention:** diff 30 days, log 7 days.

Step 1 — Differential:

```sql
BACKUP DATABASE [bharat]
TO DISK = N'/var/opt/mssql/backup/bharat-diff-{utc-yyyymmddHHMM}.bak'
WITH DIFFERENTIAL, COMPRESSION, CHECKSUM,
     NAME = N'cinema.prelaunch.backupdr|B|diff';
```

Step 2 — Transaction log (every 15 min):

```sql
BACKUP LOG [bharat]
TO DISK = N'/var/opt/mssql/backup/bharat-log-{utc-yyyymmddHHMM}.trn'
WITH COMPRESSION, CHECKSUM,
     NAME = N'cinema.prelaunch.backupdr|B|log';
```

Step 3 — Quarterly restore drill (point-in-time to `T-30 minutes`):

```sql
RESTORE DATABASE [bharat_drill]
FROM DISK = N'.../bharat-full-{latest}.bak'
WITH NORECOVERY, REPLACE, MOVE 'bharat' TO N'/var/opt/mssql/data/bharat_drill.mdf';

RESTORE DATABASE [bharat_drill]
FROM DISK = N'.../bharat-diff-{latest}.bak'
WITH NORECOVERY;

RESTORE LOG [bharat_drill]
FROM DISK = N'.../bharat-log-{latest}.trn'
WITH STOPAT = '{T-30}', RECOVERY;
```

Step 4 — Sign attestation receipt
(`Scenario = "B"`, `RestoreElapsedSeconds <= 3600`).

**Pass criteria — Scenario B:**
- `RESTORE LOG ... STOPAT` returns success without orphaned LSNs.
- `SELECT MAX(CreatedAtUtc) FROM bharat_drill.dbo.PipelineJobs;`
  is within 15 min of the chosen STOPAT instant (RPO proven).
- End-to-end elapsed ≤ 60 min (RTO proven).

---

## 5. Scenario C — Volume snapshot + cross-host copy

**Cadence:** daily 03:00 UTC.

For each volume in the CRITICAL tier:

```powershell
docker run --rm --volumes-from bharat_sqlserver `
  -v ${PWD}/backup:/backup alpine `
  tar czf /backup/sqlserver_data-{utc-yyyymmdd}.tar.gz /var/opt/mssql

docker run --rm --volumes-from bharat_rabbitmq `
  -v ${PWD}/backup:/backup alpine `
  tar czf /backup/rabbitmq_data-{utc-yyyymmdd}.tar.gz /var/lib/rabbitmq

docker run --rm -v bharat_media:/data -v ${PWD}/backup:/backup alpine `
  tar czf /backup/bharat_media-{utc-yyyymmdd}.tar.gz /data
```

Then sign attestation receipt (`Scenario = "C"`,
`Volumes = ["sqlserver_data","rabbitmq_data","bharat_media"]`,
`ArchiveHashesBlake2b = [...]`).

**Pass criteria — Scenario C:**
- All 3 archives present + sha256-checksummed against the local copy.
- Off-host copy completes within RTO budget.
- Signed receipt verifies.

---

## 6. Scenario D — Disaster simulation (full-region loss)

**Cadence:** quarterly fire drill.

Step 1 — Operator sets `BHARAT_DR__SIMULATE=1` and tears down the
primary stack: `docker compose down -v`.

Step 2 — Restore in cold-stand-by region from the latest Scenario A
backup + Scenario B log chain + Scenario C tarballs.

Step 3 — Smoke-test with the existing
[BL_SMOKE_RUNBOOK](BL_SMOKE_RUNBOOK.md) Scenario A end-to-end.

Step 4 — Sign attestation receipt (`Scenario = "D"`,
`RestoreElapsedSeconds <= 14400` for full-region RTO).

**Pass criteria — Scenario D:**
- BL smoke Scenario A green on the recovered stack.
- End-to-end elapsed ≤ 240 min (full-region RTO proven).
- Reason-trace `cinema.prelaunch.backupdr|D|smoke-green`
  recorded in the operator log.

---

## 7. Operator runbook — quick reference

1. Verify yesterday's Scenario A receipt verifies + checksum matches.
2. Confirm last log backup ≤ 15 min old (RPO check).
3. Confirm last cross-host copy ≤ 24 h old.
4. If any check fails: page on-call; do NOT advance the deploy.
5. Quarterly: run Scenario B drill; semi-annually: Scenario D drill.
6. Every backup MUST emit a signed
   `BackupAttestationReceipt` (`cinema.backup.attestation.v1`).

---

## 8. Honest Deferrals (truthful-verdicts vow)

1. **Automation deferred.** This runbook is the locked plan + signed
   attestation surface. Ops automation (cron / Azure Automation /
   AWS Backup) is operator-bounded and DOES NOT live in this repo.
2. **Cross-region storage deferred.** Choice of cold storage
   (Azure Blob LRS / S3 Glacier / on-prem NAS) is an ops decision
   bounded by retention budget; the runbook is storage-agnostic.
3. **Restore drill execution deferred.** This locks the procedure +
   the signed-attestation contract. The first quarterly drill itself
   is an operator action, gated by signed receipts produced by this
   pipeline.
4. **`bharat_media` content addressing.** Long-term we plan to move
   the media volume to a content-addressed object store so backup
   reduces to "copy missing CIDs." That's a separate prelaunch item
   (not P1.9). For now, full tarball is the contract.
