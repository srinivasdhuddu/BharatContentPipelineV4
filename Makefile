# DEPLOY.5 — Bharat Content Pipeline operations Makefile.
#
# Cross-platform shims for the most common operator commands.  Works on
# Linux/macOS bash + Windows Git-Bash; PowerShell users can mirror these via
# the matching `scripts/*.ps1` files.

SHELL := /bin/bash
.DEFAULT_GOAL := help

REPO := $(shell basename $(CURDIR))
OWNER ?= srinivasdhuddu
REGISTRY ?= ghcr.io/$(OWNER)
SERVICES := ApiGateway OrchestratorService ContentService ScriptService \
            AssetFactoryService CinematicRenderService MediaService VoiceService \
            TranslationService LabService TimelineService StyleService \
            SceneIntelligenceService WorldService YouTubeService

# ── Help ─────────────────────────────────────────────────────────────────
.PHONY: help
help:
	@echo "Bharat Content Pipeline V3 — operator targets"
	@echo ""
	@echo "  make build           Build everything (.slnx + docker images)"
	@echo "  make test            dotnet test (IntegrationTests + Harness)"
	@echo "  make up              docker compose up (core services + override)"
	@echo "  make up-obs          docker compose --profile obs up (observability stack)"
	@echo "  make down            docker compose down"
	@echo "  make logs SVC=<n>    Tail logs for one service"
	@echo "  make smoke           scripts/deploy-smoke.ps1 (PowerShell required)"
	@echo "  make rollback VERSION=vX.Y.Z   Re-tag GHCR images to a prior release"
	@echo "  make backup          scripts/backup.ps1 (daily SQL + media snapshot)"

# ── Build / test ────────────────────────────────────────────────────────
.PHONY: build
build:
	dotnet build BharatContentPipelineV3.slnx -c Release

.PHONY: test
test:
	dotnet test tests/IntegrationTests/IntegrationTests.csproj --nologo
	dotnet test tests/Harness/Harness.csproj --nologo

# ── Compose lifecycle ───────────────────────────────────────────────────
.PHONY: up
up:
	docker compose up -d

.PHONY: up-obs
up-obs:
	docker compose --profile obs up -d

# KAN-343 (RCOS-INFRA-1) — full-stack launch + integration gate.
.PHONY: rcos-up
rcos-up:
	pwsh -NoProfile -ExecutionPolicy Bypass -File ./scripts/rcos-infra1-up.ps1

.PHONY: rcos-infra1-e2e
rcos-infra1-e2e:
	RUN_RCOS_INFRA1=1 npx playwright test --config=tests/integration/playwright.config.ts

.PHONY: down
down:
	docker compose down

.PHONY: logs
logs:
	@if [ -z "$(SVC)" ]; then echo "Usage: make logs SVC=<service-name>"; exit 1; fi
	docker compose logs -f --tail=200 $(SVC)

# ── Smoke / backup / rollback ───────────────────────────────────────────
.PHONY: smoke
smoke:
	pwsh -NoProfile -ExecutionPolicy Bypass -File ./scripts/deploy-smoke.ps1

.PHONY: backup
backup:
	pwsh -NoProfile -ExecutionPolicy Bypass -File ./scripts/backup.ps1

# DEPLOY.5 — one-shot rollback.
# Re-tags every service image's `:latest` to a prior $(VERSION) and restarts compose.
.PHONY: rollback
rollback:
	@if [ -z "$(VERSION)" ]; then echo "Usage: make rollback VERSION=vX.Y.Z"; exit 1; fi
	@echo "→ Rolling back to $(VERSION)"
	@for s in $(SERVICES); do \
	  echo "  $$s"; \
	  docker pull $(REGISTRY)/bharat-$$s:$(VERSION); \
	  docker tag  $(REGISTRY)/bharat-$$s:$(VERSION) $(REGISTRY)/bharat-$$s:latest; \
	done
	docker compose down; docker compose up -d
	@echo "✓ Rolled back to $(VERSION).  Verify: make logs SVC=apigateway"
