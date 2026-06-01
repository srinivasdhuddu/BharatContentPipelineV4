# PROD IMAGE BUILD RUNBOOK
# (P1.15 — Prelaunch Phase 1, final image hygiene + build smoke)
# Reason-trace Ns: `cinema.prelaunch.image-hygiene`
# Receipt schema:  `cinema.image-hygiene.attestation.v1`

This runbook is the operator-side companion to
[`src/SharedLibrary/Hygiene/ImageHygieneManifest.cs`](../../src/SharedLibrary/Hygiene/ImageHygieneManifest.cs)
and
[`src/SharedLibrary/Receipts/ImageHygieneAttestationReceipt.cs`](../../src/SharedLibrary/Receipts/ImageHygieneAttestationReceipt.cs).
It documents the **final image-hygiene policy** and the **prod build
smoke** procedure for the Bharat Cinema OS docker images.

P1.15 is the closing gate of Phase 1 Prelaunch — the parent trigger
`brother lock phase 1 prep done` fires only when P1.1..P1.15 are all
ACK'd.

---

## §1. Forbidden-pattern matrix (locked)

The .dockerignore at the repo root MUST contain a line that matches
every glob below. The pure-static
[`ImageHygieneManifest.ForbiddenPatterns`](../../src/SharedLibrary/Hygiene/ImageHygieneManifest.cs)
is the source of truth — the P1.15 lint suite cross-asserts each
glob against the actual `.dockerignore` content.

| Section | Glob | Reason |
|---|---|---|
| `BuildArtefacts` | `**/bin/` | build artefacts rebuilt inside container |
| `BuildArtefacts` | `**/obj/` | build artefacts rebuilt inside container |
| `ImageHygieneP1_2` | `*.err` | stderr captures may leak prod env |
| `ImageHygieneP1_2` | `**/*.jsonl` | Copilot transcripts may leak PII |
| `ImageHygieneP1_2` | `**/appsettings.Development.json` | dev settings must never ship to prod |
| `ImageHygieneP1_2` | `BNOS_*_MSG.txt` | BNOS commit-message stragglers |
| `ImageHygieneP1_2` | `*_COMMIT_MSG.txt` | generic commit-message stragglers |
| `ImageHygieneP1_2` | `*_FOLLOWUP_MSG.txt` | follow-up commit-message stragglers |
| `ImageHygieneP1_2` | `docs/commit-messages/` | archived commit messages — history only |
| `ImageHygieneP1_2` | `firstmovie-frames/` | rendered frames bloat the build context |
| `ImageHygieneP1_2` | `gpu_probe.py` | scratch probe — never ships |
| `ImageHygieneP1_2` | `playwright-report/` | test reports — never ship |
| `ImageHygieneP1_2` | `probe-*.json` | scratch probe captures — never ship |
| `ImageHygieneP1_2` | `samples/` | sample receipts bloat the build context |
| `ImageHygieneP1_2` | `test-results/` | test outputs — never ship |
| `LogsTemp` | `*.log` | log files may leak prod env |
| `SecretsEnv` | `.env` | local secrets must never ship |
| `SourceControl` | `.git/` | VCS history must never ship |
| `TestsBenchmarks` | `tests/` | tests never ship to a prod image |

**19 patterns, 6 canonical sections** in active use (`BuildArtefacts`,
`ImageHygieneP1_2`, `LogsTemp`, `SecretsEnv`, `SourceControl`,
`TestsBenchmarks`). Sorted Ordinal by glob.

---

## §2. Final hygiene actions taken at P1.15

1. **Moved 6 commit-message stragglers** from repo root into
   [`docs/commit-messages/`](../commit-messages/) (history-only
   archive, already `.dockerignore`'d):
   - `BNOS_P1_10_MOTIF_LIBRARY_MSG.txt`
   - `BNOS_P1_11_TTS_MSG.txt`
   - `BNOS_P1_12_GPU_MSG.txt`
   - `BNOS_P1_13_KRISHNA_MSG.txt`
   - `BNOS_P1_14_LEGAL_MSG.txt`
   - `TIER_C_FINAL_SEAL_MSG.txt`
2. **Confirmed `.dockerignore` covers all 19 forbidden globs** in §1
   (P1.2 baseline + P1.15 lint enforcement).
3. **Signed image-hygiene attestation** primitive shipped — every
   future hygiene change MUST re-sign the manifest.

This closes the only remaining `IntegrationTests.Hygiene.
ImageHygieneTests.No_BNOS_Commit_Message_Files_At_Repo_Root` failure
that was baseline-tolerated through P1.10..P1.14.

---

## §3. Prod build smoke procedure

```powershell
# 1. Pre-build hygiene check — slice + charter must be green first
dotnet test tests/IntegrationTests `
  --filter "FullyQualifiedName~IntegrationTests.Hygiene.Image" `
  --nologo --verbosity minimal

# 2. Real prod build — all services through docker compose
docker compose --profile prod build --no-cache 2>&1 | Tee-Object build.log

# 3. Build-context size guard (each service's COPY . . should ship
#    well under 100 MB of source bytes after .dockerignore filtering)
docker history --no-trunc bharatcinemaos/orchestratorservice:latest

# 4. Smoke: bring the stack up and exercise /health on every service
docker compose up -d
Start-Sleep -Seconds 20
$services = @(
    "apigateway:5000", "orchestratorservice:5001",
    "narrativeservice:5008", "assetfactoryservice:5021",
    "voiceservice:5006", "cinematicrenderservice:5015"
)
foreach ($s in $services) {
    $port = $s.Split(":")[1]
    curl -fsS "http://localhost:$port/health" | Out-Host
}

# 5. Tear down
docker compose down
```

The P1.15 lint suite + the existing P1.2 ImageHygieneTests cover
items 1-2 automatically. Items 3-5 are operator-judgement steps and
NOT gated by the test suite.

---

## §4. Charter wiring

- Primitive: `SharedLibrary.Hygiene.ImageHygieneManifest`
  (Ns `cinema.prelaunch.image-hygiene`).
- Signed receipt:
  `SharedLibrary.Receipts.ImageHygieneAttestationReceipt`
  (schema `cinema.image-hygiene.attestation.v1`).
- Charter triple D=2753 / E=17 / N=3233 used for fixture sign +
  verify.
- Lint suite:
  `tests/IntegrationTests/ImageHygieneAttestation/
   ImageHygieneManifestTests.cs`
  cross-asserts every glob against `.dockerignore` + asserts the
  manifest matches the runbook §1 table.

---

## §5. Honest Deferrals (Vow-12)

1. **CIS Docker Benchmark / Trivy CVE scan.** Image-level CVE
   scanning + CIS hardening lands at Phase 2 / Phase 5
   security-close-out. Not gated here.
2. **SBOM emission per image (CycloneDX).** Not pinned in this
   manifest. Tracked separately by the dep-scanning gate
   (alongside the SPDX NuGet scan from P1.14 §5.5).
3. **Image-signing via cosign / Sigstore.** Receipt-level signing
   (this primitive) is in place. OCI-image signing is a
   Phase 2 deploy-pipeline deliverable.
4. **Distroless / minimal-runtime image variants.** Current
   Dockerfiles use `mcr.microsoft.com/dotnet/aspnet:10.0` runtime
   image. Switching to distroless is a Phase 2 hardening item.
5. **Real `docker compose --profile prod build` execution as a
   gated test.** Running docker-in-docker inside the xUnit
   integration suite is OUT OF SCOPE for P1.15 — operator runs the
   §3 procedure manually as part of the parent
   `brother lock phase 1 prep done` review. The lint suite covers
   the static surface (forbidden patterns + .dockerignore canon).

---

## §6. Phase trigger

ACK is gated on brother's verbatim phrase:

> `brother lock p1.15 prod image done`

Parent Phase 1 trigger (only fires when P1.1..P1.15 all ACK'd):

> `brother lock phase 1 prep done`
