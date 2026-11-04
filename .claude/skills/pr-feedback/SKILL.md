---
name: pr-feedback
description: Sweep a pull request for review feedback and CI failures and resolve every item (fix or justified pushback). Use before moving an issue to Human Review and during Rework.
---

# PR feedback sweep

Repeat until a full pass finds nothing actionable:

1. `mcp__tracker__get_pull_request` (no number = the PR linked to this issue).
2. **Checks:** if `checks.state` is `FAILURE` or `ERROR`, get logs for failing check runs with
   `mcp__tracker__github_api` `GET /repos/{owner}/{repo}/actions/jobs/{id}/logs` (the check-run
   `id` is the job id), fix the cause, verify locally with `tools/unity.sh`, and push. For
   `PENDING`, wait (`sleep 60` in Bash) and re-check. Don't hand off with pending checks.
3. **Reviews and threads:** every entry in `unresolved_threads`, every `CHANGES_REQUESTED` review
   body, and every PR or issue comment from a human or bot posted since your last push is
   **blocking** until either:
   - you changed the code/tests/docs to address it (reply on the thread with the commit sha), or
   - you replied with a concrete, justified pushback (acknowledge, give the reason, offer an
     alternative).

   To reply to a review comment: `github_api` `POST
   /repos/{owner}/{repo}/pulls/{number}/comments/{comment_id}/replies` with `{"body": "..."}`.
4. Mirror each item in the workpad (`Review feedback` checklist) with its resolution.
5. After pushing changes, re-run the relevant `tools/unity.sh` checks and start again at step 1.

Don't resolve or dismiss reviewers' threads yourself. Reply, and let the reviewer resolve them.
