---
name: pull
description: Sync the issue branch with the latest origin/main (merge, Unity-aware conflict resolution, re-verify). Use before starting edits, before handing off for review, and when the PR has conflicts.
---

# Sync with origin/main

1. `git status`. Commit or stash any work in progress first.
2. `git fetch origin && git merge origin/main` (merge, not rebase, so review history stays
   intact).
3. On conflicts:
   - **C# or text:** resolve by hand, keeping both intents; then `git add`.
   - **`.unity`, `.prefab`, `.asset` and other serialized files:** git uses UnityYAMLMerge
     (`merge=unityyamlmerge` in `.gitattributes`), which resolves most conflicts automatically.
     If one remains, run `git checkout --theirs <file>` (take main's version), then re-apply your
     change with your editor script via `tools/unity.sh method …`. Never hand-edit the YAML
     markers.
   - **`.meta`:** keep main's GUID (`git checkout --theirs`). If both sides added the same asset,
     keep one asset and its `.meta`.
4. `tools/unity.sh compile` and the EditMode tests (see `unity-verify`) must pass after the merge.
5. Commit the merge, then record in the workpad Notes: merge source, result (`clean` or
   `conflicts resolved: <files>`), and the new `HEAD` short sha.
