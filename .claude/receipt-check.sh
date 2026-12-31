#!/usr/bin/env bash
set -uo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
mode=${1:-full}
if [[ $mode != quick && $mode != full ]]; then
  echo 'usage: receipt-check.sh [full|quick]' >&2
  exit 2
fi

tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

run() {
  local name=$1
  shift
  (cd "$root" && "$@") >"$tmp/$name.out" 2>&1
  local rc=$?
  if ((rc)); then
    printf '%s\n' "$rc" >"$tmp/$name.rc"
  fi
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
for name in lint test coverage hooks; do
  [[ -f $tmp/$name.rc ]] || continue
  failed=1
  printf 'FAILED %s (exit %s)\n' "$name" "$(cat "$tmp/$name.rc")"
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
