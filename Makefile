# Common commands. `make help` lists them. Rules: AGENTS.md, docs/conventions/.
SHELL := /bin/bash
.DEFAULT_GOAL := help
CORE := core/SpatialLife.Core.slnx
# Windows (Git Bash): python3 may be missing or a Store stub, so probe python3, python, py in turn.
PY := $(shell for p in python3 python py; do $$p -c "import sys" >/dev/null 2>&1 && { echo $$p; break; }; done)
export PYTHONUTF8 := 1

.PHONY: help setup lint-docs check-config check-envelopes check-commits core-build core-test verify coord

help: ## List commands
	@grep -E '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*?## "}; {printf "  %-15s %s\n", $$1, $$2}'

setup: ## Enable repo git hooks (commit message + no agent attribution)
	git config core.hooksPath .githooks
	@if command -v git-lfs >/dev/null; then git lfs install --local >/dev/null && echo "git-lfs enabled"; else echo "WARN: git-lfs not installed (needed before adding binary assets)"; fi
	@command -v dotnet >/dev/null || echo "WARN: .NET SDK not installed (needed for core-build / core-test)"

lint-docs: ## Check doc headers, names and relative links
	$(PY) scripts/check_docs.py

check-config: ## Validate config profiles and content packs against schema/
	uv run -q scripts/check_config.py
	uv run -q scripts/check_config.py --fixtures

check-envelopes: ## Validate event-envelope fixtures against schema/events/
	uv run -q scripts/check_envelopes.py

RANGE = $$(git merge-base HEAD origin/main 2>/dev/null || git rev-list --max-parents=0 HEAD)..HEAD

check-commits: ## Check commits not yet on origin/main: IDs, no agent attribution, execution records
	$(PY) scripts/check_commit_msg.py --range $(RANGE)
	$(PY) scripts/check_records.py --range $(RANGE)

coord: ## Show the cross-harness coordination channel (sessions, claims, open messages)
	$(PY) scripts/coord.py status

core-build: ## Build the C# core
	dotnet build $(CORE) -warnaserror

core-test: ## Run core tests (includes module boundary checks)
	dotnet test $(CORE)

verify: lint-docs check-config check-envelopes ## Everything required before committing
	@if command -v dotnet >/dev/null; then $(MAKE) --no-print-directory core-test && uv run -q scripts/check_envelopes.py --generated core/artifacts/envelope-samples; else echo "SKIP core-test: .NET SDK not installed"; fi
