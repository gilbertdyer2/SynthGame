#!/usr/bin/env bash
# Symphony before_run hook: keep remotes current. Never resets the agent's work.
set -euo pipefail
seed="${SYMPHONY_SEED_REPO:-$SYMPHONY_WORKFLOW_DIR}"

# Fast-forward the seed so WORKFLOW.md / CLAUDE.md / skills merged to main reach future runs
# (Symphony hot-reloads WORKFLOW.md). Concurrent hooks may race on the lock; that's fine.
git -C "$seed" pull --ff-only --quiet 2>/dev/null || true
git -C "$SYMPHONY_WORKSPACE" fetch --prune --quiet origin || true
