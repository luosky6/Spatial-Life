# Common commands. `make help` lists them. Rules: AGENTS.md, docs/conventions/.
SHELL := /bin/bash
.DEFAULT_GOAL := help
CORE := core/SpatialLife.Core.slnx

.PHONY: help setup lint-docs check-config check-commits core-build core-test verify

help: ## List commands
	@grep -E '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*?## "}; {printf "  %-15s %s\n", $$1, $$2}'

setup: ## Enable repo git hooks (commit message + no agent attribution)
	git config core.hooksPath .githooks
	@if command -v git-lfs >/dev/null; then git lfs install --local >/dev/null && echo "git-lfs enabled"; else echo "WARN: git-lfs not installed (needed before adding binary assets)"; fi
	@command -v dotnet >/dev/null || echo "WARN: .NET SDK not installed (needed for core-build / core-test)"

lint-docs: ## Check doc headers, names and relative links
	python3 scripts/check_docs.py

check-config: ## Validate config profiles and content packs against schema/
	uv run -q scripts/check_config.py

check-commits: ## Check commit messages on this branch vs origin/main
	python3 scripts/check_commit_msg.py --range $$(git merge-base HEAD origin/main 2>/dev/null || git rev-list --max-parents=0 HEAD)..HEAD

core-build: ## Build the C# core
	dotnet build $(CORE) -warnaserror

core-test: ## Run core tests (includes module boundary checks)
	dotnet test $(CORE)

verify: lint-docs check-config ## Everything required before committing
	@if command -v dotnet >/dev/null; then $(MAKE) --no-print-directory core-test; else echo "SKIP core-test: .NET SDK not installed"; fi
