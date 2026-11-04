#!/usr/bin/env bash
# Symphony after_create hook: turn the empty workspace dir into a git worktree of the seed repo,
# give it a warm Library, and do the (expensive) first import once.
#
# Runs with cwd = new workspace. The seed repo is the clone that holds WORKFLOW.md
# (SYMPHONY_WORKFLOW_DIR); keep it on main and don't edit it by hand.
set -euo pipefail

seed="${SYMPHONY_SEED_REPO:-$SYMPHONY_WORKFLOW_DIR}"
ws="$SYMPHONY_WORKSPACE"
branch="$SYMPHONY_ISSUE_BRANCH"
base="${SYMPHONY_BASE_BRANCH:-main}"

git -C "$seed" fetch --prune origin

# Reuse the remote branch if it already exists (e.g. workspace was deleted mid-review), else start
# from origin/main. A branch can only be checked out in one worktree; prune stale ones first.
git -C "$seed" worktree prune
if git -C "$seed" show-ref --verify --quiet "refs/remotes/origin/$branch"; then
  git -C "$seed" worktree add --force -B "$branch" "$ws" "origin/$branch"
  git -C "$ws" branch --set-upstream-to="origin/$branch" "$branch" >/dev/null
else
  git -C "$seed" worktree add --force -B "$branch" "$ws" "origin/$base"
fi

if command -v git-lfs >/dev/null 2>&1; then
  git -C "$ws" lfs pull   # LFS objects are shared through the seed's .git/lfs store
fi

project_rel="${UNITY_PROJECT_PATH:-.}"
seed_lib="$seed/$project_rel/Library"
ws_lib="$ws/$project_rel/Library"
if [[ -d "$seed_lib" && ! -e "$ws_lib" ]]; then
  # APFS clone-on-write copy: near-instant and uses no extra disk until files diverge.
  if [[ "$(uname)" == "Darwin" ]]; then cp -c -R "$seed_lib" "$ws_lib"; else cp -R --reflink=auto "$seed_lib" "$ws_lib"; fi
  echo "after_create: cloned warm Library from seed"
fi

# Tracked files the editor rewrites on every import (machine-specific noise, e.g. IDE solution
# names, plugin caches): hide their local changes from git in this worktree so agents don't commit
# them. One repo-relative path per line in tools/symphony/skip-worktree.txt; '#' starts a comment.
skip_list="$ws/tools/symphony/skip-worktree.txt"
if [[ -f "$skip_list" ]]; then
  while IFS= read -r path || [[ -n "$path" ]]; do
    path="${path%%#*}"; path="$(printf '%s' "$path" | sed 's/[[:space:]]*$//')"
    [[ -n "$path" ]] || continue
    git -C "$ws" update-index --skip-worktree -- "$path" 2>/dev/null || echo "after_create: not tracked, skipped: $path"
  done < "$skip_list"
fi

# Initial import + compile so the agent starts from a known-good state. Long: give this hook a
# generous hooks.timeouts_ms.after_create.
"$ws/tools/unity.sh" compile
