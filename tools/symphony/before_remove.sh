#!/usr/bin/env bash
# Symphony before_remove hook: detach the worktree from the seed repo before Symphony deletes it.
set -uo pipefail
seed="${SYMPHONY_SEED_REPO:-$SYMPHONY_WORKFLOW_DIR}"
git -C "$seed" worktree remove --force "$SYMPHONY_WORKSPACE" 2>/dev/null || true
git -C "$seed" worktree prune
# Local branch only; the remote branch is deleted by GitHub on merge.
git -C "$seed" branch -D "$SYMPHONY_ISSUE_BRANCH" 2>/dev/null || true
