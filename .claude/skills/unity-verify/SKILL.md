---
name: unity-verify
description: Verify Unity changes headlessly with tools/unity.sh (compile, EditMode/PlayMode tests, screenshots, builds) and record evidence. Use after any code or asset change and before pushing.
---

# Unity verification loop

1. **Compile:** `tools/unity.sh compile`
   - On failure, fix each listed `error CSxxxx` and re-run. Don't move on with compile errors.
   - New files now have `.meta` files: `git status` should show them. Stage them with their
     assets.
2. **Targeted tests:** `tools/unity.sh test editmode "<Namespace.ClassUnderTest>"` for the code you
   touched.
   - If no test covers the behaviour, write one first (it should fail before your fix and pass
     after).
   - For runtime, physics or coroutine behaviour, use `tools/unity.sh test playmode "<filter>"`.
3. **Full suites before pushing:** `tools/unity.sh test editmode`, and `tools/unity.sh test
   playmode` if PlayMode tests exist.
4. **Visual changes:** `tools/unity.sh screenshot Assets/Scenes/<Scene>.unity Logs/symphony/<name>.png`.
   - Check the image yourself (open it with the Read tool).
   - Describe what it shows in the workpad. Mention the screenshot in the PR body.
5. **Build-affecting changes** (platform code, build settings, packages): `tools/unity.sh build`.
6. **Record evidence:** add the commands and their one-line results to the workpad `Validation`
   section, e.g. `tests: total=42 passed=42 failed=0`.

**Exit codes:**

- `compile`: 1 = compile errors.
- `test`: 2 = some tests failed; other non-zero = editor failure (check the log).
- Every command: 3 = editor not found; 4 = no Unity slot free in time (retry later and note it in
  the workpad).

**Flaky or slow:** re-run a failing PlayMode test once with a filter. If it is flaky on `main`
too, note it in the workpad and file a follow-up instead of "fixing" unrelated code.
