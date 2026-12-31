#!/usr/bin/env bash
set -uo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
mode=${1:-full}
if [[ $mode != quick && $mode != full ]]; then
  echo 'usage: receipt-check.sh [full|quick]' >&2
  exit 2
fi

tmp=$(mktemp -d) || { echo 'receipt check: cannot create a temporary directory' >&2; exit 1; }
trap 'rm -rf "$tmp"' EXIT

run() {
  local name=$1
  shift
  (cd "$root" && "$@") >"$tmp/$name.out" 2>&1
  local rc=$?
  printf '%s\n' "$rc" >"$tmp/$name.rc"
}

run hooks bash scripts/hooks-test.sh &
hooks_pid=$!
run lint bash scripts/lint.sh
if [[ $mode == full ]]; then
  run test bash scripts/test.sh
  run coverage bash .claude/skills/coverage-gate/scripts/coverage-gate.sh
fi
wait "$hooks_pid"

failed=0
names=(lint hooks)
if [[ $mode == full ]]; then names=(lint test coverage hooks); fi
for name in "${names[@]}"; do
  # A check without a recorded result did not run to its end.
  rc=$(cat "$tmp/$name.rc" 2>/dev/null)
  [[ $rc != 0 ]] || continue
  failed=1
  printf 'FAILED %s (exit %s)\n' "$name" "${rc:-unknown}"
  [[ -f $tmp/$name.out ]] || continue
  python3 -I - "$tmp/$name.out" <<'PY'
import pathlib
import re
import sys

lines = pathlib.Path(sys.argv[1]).read_text(errors="replace").splitlines()
patterns = re.compile(r"^(?:.*\berror [A-Z]+[0-9]+|  X |FAIL|coverage-gate:|test\.sh:)")
diagnostic = next((line for line in lines if patterns.search(line)), None)
if diagnostic is None and lines:
    diagnostic = lines[-1]
if diagnostic is not None:
    print(diagnostic)
PY
done

if ((failed)); then
  exit 1
fi
echo 'receipt check: ok'
