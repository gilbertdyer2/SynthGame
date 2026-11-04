---
name: land
description: Land an approved PR (issue status Merging) by keeping it conflict-free and green, then squash-merging it through the tracker tools and moving the issue to Done.
---

# Land an approved PR

Preconditions: the issue status is `Merging` (a human approved it), and you are on the PR branch
with a clean working tree.

Loop until merged:

1. `mcp__tracker__get_pull_request`. Note `head_sha`, `mergeable`, `merge_state_status`,
   `review_decision` and `checks`.
2. **Conflicts** (`mergeable: CONFLICTING` or `merge_state_status: DIRTY`): run the `pull` skill,
   push, and go back to 1.
3. **Behind main** (`merge_state_status: BEHIND`): `github_api` `PUT
   /repos/{owner}/{repo}/pulls/{n}/update-branch`, or run the `pull` skill and push. Then wait for
   checks.
4. **Checks failing:** fix them as in `pr-feedback` step 2, push, and go back to 1.
5. **Checks pending:** `sleep 60` and go back to 1.
6. **New review feedback since approval:** if it is blocking, address it and push. If changes are
   requested again, `set_status` → `Rework` and stop.
7. **Green and approved:** `mcp__tracker__merge_pull_request` with `method: squash` and
   `expected_head_sha: <head_sha>`. If it fails because the head moved, go back to 1.
8. After `merged: true`: `set_status` → `Done`. Symphony then stops the session and removes the
   workspace.

Never merge with failing or pending checks, and never bypass branch protection.
