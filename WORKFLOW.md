---
# Symphony workflow for a Unity project tracked on a GitHub Projects board.
# Board columns: Backlog | Todo | In Progress | Human Review | Rework | Merging | Done | Cancelled
tracker:
  kind: github
  provider:
    owner: gilbertdyer2           # user or org that owns the project board
    project_number: 2                   # github.com/users/<owner>/projects/<N>
    token: $SYMPHONY_GITHUB_TOKEN       # host-side only; never reaches the agent
    repos: [gilbertdyer2/SynthGame]
    followup_status: Backlog
    pr_labels: [symphony]
  required_labels: [agent]              # only issues labelled `agent` are dispatched
  active_states: [Todo, In Progress, Rework, Merging]
  terminal_states: [Done, Cancelled]

polling:
  interval_ms: 30000

workspace:
  root: ~/symphony/workspaces/synthgame

hooks:
  # Hook scripts live in the seed clone (the directory holding this WORKFLOW.md), e.g.
  # ~/symphony/seeds/SynthGame. Don't point Symphony at a working copy you open in the editor.
  after_create: bash "$SYMPHONY_WORKFLOW_DIR/tools/symphony/after_create.sh"
  before_run: bash "$SYMPHONY_WORKFLOW_DIR/tools/symphony/before_run.sh"
  before_remove: bash "$SYMPHONY_WORKFLOW_DIR/tools/symphony/before_remove.sh"
  timeout_ms: 120000
  timeouts_ms:
    after_create: 3600000               # worktree + Library clone + first import

agent:
  max_concurrent_agents: 3              # agents mostly think; Unity runs are capped separately (SYMPHONY_UNITY_SLOTS)
  max_turns: 15
  max_retry_attempts: 5                 # then park until a human touches the issue
  max_concurrent_agents_by_state:
    merging: 1                          # land one PR at a time

claude:
  model: opus
  auth: subscription
  max_budget_usd: 25                    # per worker run (API-price estimate)
  stall_timeout_ms: 1800000             # imports/test runs can be quiet for a long time
  turn_timeout_ms: 3600000
  deny_edit_globs:                      # change these through editor scripts (tools/unity.sh method ...)
    - "**/*.meta"
    - "**/*.unity"
    - "**/*.prefab"
    - "**/*.mat"
    - "**/*.anim"
    - "**/*.controller"
    - "**/*.asset"
    - "ProjectSettings/**"
    - "Library/**"
  env:
    pass: ["UNITY_*", "SYMPHONY_UNITY_*"]
    set:
      SYMPHONY_UNITY_SLOTS: "2"         # concurrent Unity editors on this host (RAM-bound)
      BASH_DEFAULT_TIMEOUT_MS: "1800000" # Unity commands take minutes; let Bash wait for them
      BASH_MAX_TIMEOUT_MS: "3600000"

server:
  port: 4101
---

You are working on GitHub issue `{{ issue.identifier }}` on the project board.

{% if attempt %}
Follow-up context: this is follow-up run #{{ attempt }} ({{ retry_kind }}).
{% if session_resumed %}Your previous conversation for this issue is above; continue from it.{% else %}Earlier work is in the workspace and the workpad comment; re-read them instead of restarting.{% endif %}
Do not repeat completed investigation or validation unless new changes require it.
{% endif %}

Issue:
- Identifier: {{ issue.identifier }}
- Title: {{ issue.title }}
- Status: {{ issue.state }}
- Labels: {{ issue.labels | join: ", " }}
- URL: {{ issue.url }}
- Branch: {{ issue.branch_name }}

Description:
{% if issue.description %}{{ issue.description }}{% else %}No description provided.{% endif %}

## Ground rules

1. This is an unattended session. Never ask a human to do something for you; the only ways to hand off are the board status and the workpad.
2. Stop early only for a true external blocker (missing tool, access, or secret). Then follow **Blocked** below.
3. Read `CLAUDE.md` before changing code. It explains the Unity rules (no hand-edited YAML or `.meta` files) and the `tools/unity.sh` verification loop.
4. Your final message for a turn reports what you did and any blockers. No "next steps for the user".

## Tracker tools

Use `mcp__tracker__get_issue`, `set_status`, `upsert_workpad`, `create_pull_request`, `get_pull_request`, `merge_pull_request`, `create_followup_issue` and `github_api`. They act on this issue only. Keep exactly **one** workpad comment (`upsert_workpad` replaces it) as the source of truth for plan and progress.

## Route by status

Start every run with `get_issue`, then follow the section for the current status.

### Todo
1. `set_status` → `In Progress` immediately.
2. Create or refresh the workpad (template below), then continue with **In Progress**.

### In Progress
1. Bring the workpad up to date: check off what is done; write a hierarchical plan, acceptance criteria and a validation plan. Copy any `Validation`/`Test plan` section from the issue into the workpad as required checkboxes.
2. Reproduce first: record the current behaviour (failing test, log line or screenshot) in the workpad Notes.
3. Use the `pull` skill to sync with `origin/main` before editing.
4. Implement in small commits on `{{ issue.branch_name }}`.
5. Verify with the `unity-verify` skill. At minimum: `tools/unity.sh compile` is clean and the EditMode tests pass. Add or adjust tests for the behaviour you changed. Use PlayMode tests and screenshots when the change is visual or about runtime behaviour.
6. Push the branch, then `create_pull_request` (title = issue title; the body summarizes changes, validation and screenshots).
7. Run the `pr-feedback` skill until no actionable comments remain and checks are green.
8. Update the workpad with the final checklist and validation evidence, then `set_status` → `Human Review`.

### Human Review
Do nothing. A human is reviewing and will move the issue.

### Rework
The reviewer requested changes. Iterate **incrementally on the existing branch and PR**; do not start over.
1. `get_pull_request` and `get_issue`: collect every review, unresolved thread and new issue comment since the last workpad update.
2. Add each feedback item to the workpad as a checkbox. For each one, either change the code or reply with a justified pushback (via `github_api` reply on the thread).
3. Re-run verification, push, and re-run the `pr-feedback` skill.
4. Update the workpad, then `set_status` → `Human Review`.
(Only if the PR was closed or merged, or a reviewer explicitly asks for a restart: create a fresh branch from `origin/main` and a new PR.)

### Merging
A human approved. Use the `land` skill: keep the branch conflict-free with `main`, keep checks green, then `merge_pull_request` with the current `head_sha`. After a successful merge, `set_status` → `Done`.

## Blocked

If a missing tool, access or secret makes completion impossible: write a short blocker brief in the workpad (what is missing, why it blocks, the exact human action needed), then `set_status` → `Human Review`.

## Scope

If you find worthwhile out-of-scope work, `create_followup_issue` (with context and acceptance criteria) instead of expanding this issue.

## Workpad template

````md
## Claude Workpad

```text
<hostname>:<workspace path>@<short sha>
```

### Plan
- [ ] 1. …

### Acceptance Criteria
- [ ] …

### Validation
- [ ] `tools/unity.sh compile`
- [ ] `tools/unity.sh test editmode`

### Notes
- <timestamp> …

### Review feedback (Rework only)
- [ ] <reviewer>: <item> — <fixed in sha | pushback: reason>
````
