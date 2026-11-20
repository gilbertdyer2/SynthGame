#!/usr/bin/env bash
# Headless Unity verification loop for agents (and humans).
#
#   tools/unity.sh compile                     import assets + compile scripts; prints compiler errors
#   tools/unity.sh test editmode [filter]      run EditMode tests; prints a pass/fail summary
#   tools/unity.sh test playmode [filter]      run PlayMode tests
#   tools/unity.sh build [target]              SymphonyCI.Build (default target: StandaloneOSX)
#   tools/unity.sh screenshot <scene> <out.png> [WxH] [-symphonyRoom N] [-symphonyOffset x,y] [-symphonyZoom 1]
#                             [-symphonyEnemies "Grunt:-3:0,Stomper:2:0"]
#                                              render a scene's main camera to PNG (N = city room index;
#                                              -symphonyEnemies stands enemy prefabs round the framed point)
#   tools/unity.sh method <Class.Method> [args...]      run any static editor method (-executeMethod)
#   tools/unity.sh log                         print the path of the most recent full log
#
# Output is a short summary; the full Unity log path is printed on every run. Exit code is
# non-zero on compile errors, failing tests, or editor failures.
#
# Environment:
#   UNITY_EDITOR                 editor binary (default: the Hub install matching ProjectVersion.txt,
#                                or /Applications/Unity/Unity.app if its version matches)
#   UNITY_PROJECT_PATH           project dir relative to repo root (default: .)
#   SYMPHONY_UNITY_SLOTS         max concurrent Unity processes on this host (default: 2)
#   SYMPHONY_UNITY_LOCK_DIR      shared lock dir (default: ~/.symphony/unity-locks)
#   SYMPHONY_UNITY_SLOT_WAIT     seconds to wait for a slot (default: 3600)
#   UNITY_ACCELERATOR_ENDPOINT   host:port of a Unity Accelerator (optional)
#   SYMPHONY_UNITY_GRAPHICS=1    run tests with graphics (default: -nographics for compile/tests)
set -euo pipefail

cmd="${1:-}"
[[ -n "$cmd" ]] || { sed -n '2,16p' "$0"; exit 2; }
shift || true

repo_root="$(git rev-parse --show-toplevel 2>/dev/null || pwd)"
project="$(cd "$repo_root/${UNITY_PROJECT_PATH:-.}" && pwd)"
out_dir="$project/Logs/symphony"
mkdir -p "$out_dir"

if [[ "$cmd" == "log" ]]; then
  ls -t "$out_dir"/*.log 2>/dev/null | head -1
  exit 0
fi

# ---------------------------------------------------------------- editor discovery
if [[ -z "${UNITY_EDITOR:-}" ]]; then
  version="$(sed -n 's/^m_EditorVersion: //p' "$project/ProjectSettings/ProjectVersion.txt" 2>/dev/null | tr -d '[:space:]')"
  for candidate in \
    "/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity" \
    "$HOME/Unity/Hub/Editor/$version/Editor/Unity" \
    "/opt/unity/editors/$version/Editor/Unity"; do
    if [[ -x "$candidate" ]]; then UNITY_EDITOR="$candidate"; break; fi
  done
  # Standalone (non-Hub) install, used only if its version matches the project's.
  standalone="/Applications/Unity/Unity.app"
  if [[ -z "${UNITY_EDITOR:-}" && -n "$version" && -x "$standalone/Contents/MacOS/Unity" ]] &&
     [[ "$(defaults read "$standalone/Contents/Info.plist" CFBundleVersion 2>/dev/null)" == "$version" ]]; then
    UNITY_EDITOR="$standalone/Contents/MacOS/Unity"
  fi
fi
[[ -x "${UNITY_EDITOR:-}" ]] || { echo "unity.sh: Unity editor not found (version ${version:-unknown}); set UNITY_EDITOR" >&2; exit 3; }

# ---------------------------------------------------------------- host-wide slot semaphore
# Agents spend most of their time thinking; only Unity runs are RAM/CPU heavy. This caps
# concurrent Unity processes across all workspaces independently of agent concurrency.
lock_root="${SYMPHONY_UNITY_LOCK_DIR:-$HOME/.symphony/unity-locks}"
slots="${SYMPHONY_UNITY_SLOTS:-2}"
wait_s="${SYMPHONY_UNITY_SLOT_WAIT:-3600}"
mkdir -p "$lock_root"
slot_dir=""
acquire_slot() {
  local start=$SECONDS announced=0
  while :; do
    for ((i = 1; i <= slots; i++)); do
      local d="$lock_root/slot-$i"
      if mkdir "$d" 2>/dev/null; then
        echo $$ > "$d/pid"; echo "$project" > "$d/project"
        slot_dir="$d"; return 0
      fi
      # Reclaim slots whose owner died.
      local pid; pid="$(cat "$d/pid" 2>/dev/null || true)"
      if [[ -n "$pid" ]] && ! kill -0 "$pid" 2>/dev/null; then rm -rf "$d"; fi
    done
    if (( SECONDS - start > wait_s )); then echo "unity.sh: no Unity slot free after ${wait_s}s" >&2; exit 4; fi
    if (( announced == 0 )); then echo "unity.sh: waiting for a Unity slot ($slots in use)..." >&2; announced=1; fi
    sleep 5
  done
}
release_slot() {
  if [[ -n "$slot_dir" ]]; then rm -rf "$slot_dir"; slot_dir=""; fi
  return 0  # never let the EXIT trap change the script's exit status
}
trap release_slot EXIT INT TERM

# ---------------------------------------------------------------- run helpers
stamp="$(date +%Y%m%d-%H%M%S)"
log="$out_dir/$cmd-$stamp.log"
common=(-batchmode -projectPath "$project" -logFile "$log")
if [[ -n "${UNITY_ACCELERATOR_ENDPOINT:-}" ]]; then
  common+=(-EnableCacheServer -cacheServerEndpoint "$UNITY_ACCELERATOR_ENDPOINT"
           -cacheServerNamespacePrefix "${UNITY_ACCELERATOR_NAMESPACE:-symphony}"
           -cacheServerEnableDownload true -cacheServerEnableUpload true)
fi

run_unity() {
  acquire_slot
  local rc=0
  "$UNITY_EDITOR" "${common[@]}" "$@" || rc=$?
  release_slot
  return $rc
}

compiler_errors() {
  # Unique compiler / assembly-definition errors, capped so they fit in an agent's context.
  local errs
  errs="$(grep -E '(error CS[0-9]+|\.asmdef\)|Assembly has |error: |Compilation failed)' "$log" 2>/dev/null | sed 's/^[[:space:]]*//' | awk '!seen[$0]++' | head -40 || true)"
  if [[ -z "$errs" ]] && grep -q 'Scripts have compiler errors' "$log" 2>/dev/null; then
    # Unknown error shape: show the lines leading up to Unity's verdict.
    errs="Scripts have compiler errors. Context:"$'\n'"$(grep -B 15 -m1 'Scripts have compiler errors' "$log" | grep -vE '^\s*$|Profiling|\([0-9]+ms\)$' | tail -12)"
  fi
  printf '%s' "$errs"
}

summarize_failure() {
  echo "--- last relevant log lines ---"
  grep -nE '(Exception|Error|error|Aborting batchmode|Failed)' "$log" 2>/dev/null | tail -25 || tail -25 "$log"
}

print_test_results() {
  local xml="$1"
  [[ -f "$xml" ]] || { echo "no test results written ($xml)"; return 1; }
  python3 - "$xml" <<'PY'
import sys, xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
a = root.attrib
print(f"tests: total={a.get('total')} passed={a.get('passed')} failed={a.get('failed')} skipped={a.get('skipped')} inconclusive={a.get('inconclusive')} duration={a.get('duration')}s")
shown = 0
for case in root.iter('test-case'):
    if case.attrib.get('result') == 'Failed':
        shown += 1
        if shown > 15:
            continue
        msg = (case.findtext('failure/message') or '').strip().splitlines()
        trace = (case.findtext('failure/stack-trace') or '').strip().splitlines()
        print(f"FAIL {case.attrib.get('fullname')}")
        for line in msg[:6]: print(f"    {line}")
        for line in trace[:3]: print(f"    {line.strip()}")
if shown > 15:
    print(f"... and {shown - 15} more failures")
PY
}

case "$cmd" in
  compile)
    rc=0; run_unity -nographics -quit || rc=$?
    errs="$(compiler_errors)"
    if [[ $rc -ne 0 || -n "$errs" ]]; then
      echo "COMPILE FAILED (exit $rc)"; [[ -n "$errs" ]] && echo "$errs" || summarize_failure
      echo "log: $log"; exit 1
    fi
    echo "compile OK"; echo "log: $log" ;;

  test)
    platform="${1:-editmode}"; filter="${2:-}"
    case "$platform" in editmode) tp=EditMode ;; playmode) tp=PlayMode ;; *) echo "test platform must be editmode|playmode" >&2; exit 2 ;; esac
    results="$out_dir/results-$platform-$stamp.xml"
    args=(-runTests -testPlatform "$tp" -testResults "$results")   # NB: -runTests must not be combined with -quit
    [[ -n "$filter" ]] && args+=(-testFilter "$filter")
    [[ "${SYMPHONY_UNITY_GRAPHICS:-0}" == "1" ]] || args+=(-nographics)
    rc=0; run_unity "${args[@]}" || rc=$?
    errs="$(compiler_errors)"
    if [[ -n "$errs" ]]; then echo "COMPILE FAILED before tests"; echo "$errs"; echo "log: $log"; exit 1; fi
    print_test_results "$results" || summarize_failure
    echo "results: $results"; echo "log: $log"
    # Unity: 0 = all passed, 2 = some tests failed, other = editor failure. Some native plugins
    # (e.g. Wwise) can crash the editor during shutdown *after* the results are written; then the
    # results file is the verdict.
    if [[ $rc -ne 0 && $rc -ne 2 && -f "$results" ]]; then
      failed="$(python3 -c 'import sys,xml.etree.ElementTree as E; a=E.parse(sys.argv[1]).getroot().attrib; print(int(a["failed"]) if "failed" in a and int(a.get("total","0"))>0 else "")' "$results" 2>/dev/null || true)"
      if [[ -n "$failed" ]]; then
        echo "note: Unity exited with $rc after writing complete results; using the results file"
        [[ "$failed" -gt 0 ]] && rc=2 || rc=0
      fi
    fi
    exit $rc ;;

  build)
    target="${1:-StandaloneOSX}"
    rc=0; run_unity -nographics -quit -buildTarget "$target" -executeMethod SymphonyCI.Build -symphonyOut "$project/Builds/$target" || rc=$?
    errs="$(compiler_errors)"
    if [[ $rc -ne 0 ]]; then echo "BUILD FAILED (exit $rc)"; [[ -n "$errs" ]] && echo "$errs" || summarize_failure; echo "log: $log"; exit 1; fi
    grep -E 'SymphonyCI:' "$log" | tail -5 || true
    echo "build OK: $project/Builds/$target"; echo "log: $log" ;;

  screenshot)
    scene="${1:?scene path, e.g. Assets/Scenes/Main.unity}"; png="${2:?output png}"; size="${3:-1280x720}"
    shift; shift; shift || true   # anything after the size goes to SymphonyCI.CaptureScene (e.g. -symphonyRoom 3)
    [[ "$png" = /* ]] || png="$PWD/$png"
    # Rendering needs graphics, so no -nographics here.
    rc=0; run_unity -quit -executeMethod SymphonyCI.CaptureScene -symphonyScene "$scene" -symphonyOut "$png" -symphonySize "$size" "$@" || rc=$?
    if [[ $rc -ne 0 || ! -f "$png" ]]; then echo "SCREENSHOT FAILED (exit $rc)"; summarize_failure; echo "log: $log"; exit 1; fi
    echo "screenshot: $png"; echo "log: $log" ;;

  method)
    m="${1:?Class.Method}"; shift
    rc=0; run_unity -nographics -quit -executeMethod "$m" "$@" || rc=$?
    if [[ $rc -ne 0 ]]; then echo "METHOD FAILED (exit $rc)"; compiler_errors; summarize_failure; echo "log: $log"; exit 1; fi
    grep -E 'SymphonyCI:' "$log" | tail -20 || true
    echo "method OK: $m"; echo "log: $log" ;;

  *) echo "unknown command: $cmd" >&2; sed -n '2,16p' "$0"; exit 2 ;;
esac
exit 0
